using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Cais.Native;

namespace Cais.Services;

/// <summary>Uma sessão de áudio (um app tocando som) com controle de volume próprio.</summary>
internal sealed class SessaoAudio
{
    public required string Nome { get; init; }
    public required uint Pid { get; init; }
    public required float Nivel { get; init; }
    internal required ISimpleAudioVolume Controle { get; init; }

    public void DefinirNivel(float nivel)
    {
        var contexto = Guid.Empty;
        Controle.SetMasterVolume(Math.Clamp(nivel, 0f, 1f), ref contexto);
    }
}

/// <summary>
/// Volume master do dispositivo de saída padrão via Core Audio (IAudioEndpointVolume).
/// Recebe notificações em tempo real (volume/mudo) e troca de dispositivo padrão.
/// </summary>
internal sealed class VolumeService : IDisposable
{
    private readonly Dispatcher _ui;
    private IMMDeviceEnumerator? _enumerador;
    private IMMDevice? _dispositivo;
    private IAudioEndpointVolume? _volume;
    private readonly CallbackVolume _callbackVolume;
    private readonly NotificacaoDispositivo _notificacaoDispositivo;
    private bool _descartado;

    public float Nivel { get; private set; }
    public bool Mudo { get; private set; }
    public bool Disponivel => _volume != null;

    /// <summary>Disparado na thread de UI sempre que o volume ou o mudo mudam.</summary>
    public event Action? Mudou;

    public VolumeService(Dispatcher ui)
    {
        _ui = ui;
        _callbackVolume = new CallbackVolume(this);
        _notificacaoDispositivo = new NotificacaoDispositivo(this);

        try
        {
            var tipo = Type.GetTypeFromCLSID(CoreAudioIds.MMDeviceEnumeratorClsid)!;
            _enumerador = (IMMDeviceEnumerator)Activator.CreateInstance(tipo)!;
            _enumerador.RegisterEndpointNotificationCallback(_notificacaoDispositivo);
            Conectar();
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao iniciar Core Audio", ex);
        }
    }

    // ---------- conexão com o dispositivo padrão ----------

    private void Conectar()
    {
        if (_descartado || _enumerador == null) return;

        Desconectar();
        try
        {
            if (_enumerador.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out var dispositivo) != 0)
                return;

            var iid = CoreAudioIds.IidAudioEndpointVolume;
            if (dispositivo.Activate(ref iid, CoreAudioIds.CLSCTX_ALL, IntPtr.Zero, out var objeto) != 0)
                return;

            _dispositivo = dispositivo;
            _volume = (IAudioEndpointVolume)objeto;
            _volume.RegisterControlChangeNotify(_callbackVolume);
            LerEstado();
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao conectar ao dispositivo de áudio", ex);
        }
        Mudou?.Invoke();
    }

    private void Desconectar()
    {
        try
        {
            _volume?.UnregisterControlChangeNotify(_callbackVolume);
        }
        catch
        {
            // dispositivo pode ter sumido
        }

        if (_volume != null) Marshal.ReleaseComObject(_volume);
        if (_dispositivo != null) Marshal.ReleaseComObject(_dispositivo);
        _volume = null;
        _dispositivo = null;
    }

    private void LerEstado()
    {
        if (_volume == null) return;
        if (_volume.GetMasterVolumeLevelScalar(out float nivel) == 0) Nivel = nivel;
        if (_volume.GetMute(out bool mudo) == 0) Mudo = mudo;
    }

    // ---------- controle ----------

    public void DefinirNivel(float nivel)
    {
        if (_volume == null) return;
        var contexto = Guid.Empty;
        _volume.SetMasterVolumeLevelScalar(Math.Clamp(nivel, 0f, 1f), ref contexto);
    }

    public void DefinirMudo(bool mudo)
    {
        if (_volume == null) return;
        var contexto = Guid.Empty;
        _volume.SetMute(mudo, ref contexto);
    }

    public void AlternarMudo() => DefinirMudo(!Mudo);

    /// <summary>Apps que estão tocando áudio agora (sessões ativas), com volume individual.</summary>
    public List<SessaoAudio> ListarSessoesAtivas()
    {
        var lista = new List<SessaoAudio>();
        if (_dispositivo == null) return lista;

        try
        {
            var iid = CoreAudioIds.IidAudioSessionManager2;
            if (_dispositivo.Activate(ref iid, CoreAudioIds.CLSCTX_ALL, IntPtr.Zero, out var objeto) != 0)
                return lista;

            var gerenciador = (IAudioSessionManager2)objeto;
            if (gerenciador.GetSessionEnumerator(out var sessoes) != 0)
                return lista;

            sessoes.GetCount(out int total);
            for (int i = 0; i < total; i++)
            {
                if (sessoes.GetSession(i, out var sessao) != 0) continue;
                if (sessao.GetState(out int estado) != 0 || estado != 1) continue; // 1 = ativa
                if (sessao.IsSystemSoundsSession() == 0) continue; // S_OK = sons do sistema
                sessao.GetProcessId(out uint pid);

                var controle = (ISimpleAudioVolume)sessao;
                if (controle.GetMasterVolume(out float nivel) != 0) continue;

                lista.Add(new SessaoAudio { Nome = NomeDoProcesso(pid), Pid = pid, Nivel = nivel, Controle = controle });
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao listar sessões de áudio", ex);
        }
        return lista;
    }

    private static string NomeDoProcesso(uint pid)
    {
        try
        {
            using var processo = Process.GetProcessById((int)pid);
            return processo.ProcessName;
        }
        catch
        {
            return $"Processo {pid}";
        }
    }

    // ---------- callbacks COM (chegam em threads do COM) ----------

    private void AoNotificarVolume(float nivel, bool mudo)
    {
        _ui.BeginInvoke(() =>
        {
            Nivel = nivel;
            Mudo = mudo;
            Mudou?.Invoke();
        });
    }

    private void AoMudarDispositivoPadrao()
    {
        _ui.BeginInvoke(Conectar);
    }

    private sealed class CallbackVolume(VolumeService dono) : IAudioEndpointVolumeCallback
    {
        public int OnNotify(IntPtr dados)
        {
            // AUDIO_VOLUME_NOTIFICATION_DATA: GUID(16) | BOOL bMuted(4) | float fMasterVolume(4) | ...
            try
            {
                bool mudo = Marshal.ReadInt32(dados, 16) != 0;
                float nivel = BitConverter.Int32BitsToSingle(Marshal.ReadInt32(dados, 20));
                dono.AoNotificarVolume(nivel, mudo);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha em OnNotify", ex);
            }
            return 0;
        }
    }

    private sealed class NotificacaoDispositivo(VolumeService dono) : IMMNotificationClient
    {
        public int OnDeviceStateChanged(string deviceId, uint newState) => 0;
        public int OnDeviceAdded(string deviceId) => 0;
        public int OnDeviceRemoved(string deviceId) => 0;
        public int OnPropertyValueChanged(string deviceId, PROPERTYKEY key) => 0;

        public int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string defaultDeviceId)
        {
            if (flow == EDataFlow.eRender && role == ERole.eMultimedia)
                dono.AoMudarDispositivoPadrao();
            return 0;
        }
    }

    public void Dispose()
    {
        _descartado = true;
        try
        {
            _enumerador?.UnregisterEndpointNotificationCallback(_notificacaoDispositivo);
        }
        catch
        {
            // ignora
        }
        Desconectar();
        if (_enumerador != null) Marshal.ReleaseComObject(_enumerador);
        _enumerador = null;
    }
}
