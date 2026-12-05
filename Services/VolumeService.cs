using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Cais.Native;

namespace Cais.Services;

/// <summary>Um dispositivo de saída de áudio ativo.</summary>
internal sealed record DispositivoSaida(string Id, string Nome, bool Padrao);

/// <summary>Um app com áudio: agrupa todas as sessões do mesmo executável e controla volume e mudo juntas.</summary>
internal sealed class AppAudio
{
    public required string Nome { get; init; }
    public required string? Exe { get; init; }
    public required bool Tocando { get; init; }
    public required float Nivel { get; init; }
    public required bool Mudo { get; init; }
    internal required List<ISimpleAudioVolume> Controles { get; init; }

    public void DefinirNivel(float nivel)
    {
        var contexto = Guid.Empty;
        foreach (var controle in Controles)
            controle.SetMasterVolume(Math.Clamp(nivel, 0f, 1f), ref contexto);
    }

    public void DefinirMudo(bool mudo)
    {
        var contexto = Guid.Empty;
        foreach (var controle in Controles)
            controle.SetMute(mudo, ref contexto);
    }
}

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

    /// <summary>Nome amigável do dispositivo de saída padrão (ex.: "Alto-falantes (Realtek)").</summary>
    public string NomeDispositivo { get; private set; } = "";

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
            NomeDispositivo = LerNomeDispositivo(dispositivo);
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

    /// <summary>Dispositivos de saída ativos (alto-falantes, fones, HDMI...), com o padrão marcado.</summary>
    public List<DispositivoSaida> ListarDispositivosSaida()
    {
        var lista = new List<DispositivoSaida>();
        if (_enumerador == null) return lista;

        try
        {
            string? idPadrao = null;
            if (_dispositivo != null && _dispositivo.GetId(out var id) == 0) idPadrao = id;

            if (_enumerador.EnumAudioEndpoints(EDataFlow.eRender, CoreAudioIds.DEVICE_STATE_ACTIVE, out var colecao) != 0)
                return lista;

            colecao.GetCount(out uint total);
            for (uint i = 0; i < total; i++)
            {
                if (colecao.Item(i, out var dispositivo) != 0) continue;
                try
                {
                    if (dispositivo.GetId(out var idDispositivo) != 0) continue;
                    var nome = LerNomeDispositivo(dispositivo);
                    lista.Add(new DispositivoSaida(idDispositivo, string.IsNullOrEmpty(nome) ? idDispositivo : nome,
                        idDispositivo == idPadrao));
                }
                finally
                {
                    Marshal.ReleaseComObject(dispositivo);
                }
            }
            Marshal.ReleaseComObject(colecao);
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao listar os dispositivos de saída", ex);
        }
        return lista;
    }

    /// <summary>Define o dispositivo de saída padrão do Windows (console, multimídia e comunicações).</summary>
    public bool DefinirDispositivoPadrao(string idDispositivo)
    {
        try
        {
            var politica = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                int hr = 0;
                foreach (var funcao in new[] { ERole.eConsole, ERole.eMultimedia, ERole.eCommunications })
                    hr |= politica.SetDefaultEndpoint(idDispositivo, funcao);
                return hr == 0;
            }
            finally
            {
                Marshal.ReleaseComObject(politica);
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao trocar o dispositivo de saída padrão", ex);
            return false;
        }
    }

    private static string LerNomeDispositivo(IMMDevice dispositivo)
    {
        try
        {
            if (dispositivo.OpenPropertyStore(0, out var loja) != 0) return "";
            try
            {
                var chave = new PROPERTYKEY { fmtid = CoreAudioIds.FormatoNomeAmigavel, pid = CoreAudioIds.PidNomeAmigavel };
                if (loja.GetValue(ref chave, out var valor) != 0) return "";
                try
                {
                    return valor.vt == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(valor.ponteiro) ?? "" : "";
                }
                finally
                {
                    NativeMethods.PropVariantClear(ref valor);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(loja);
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao ler o nome do dispositivo de áudio", ex);
            return "";
        }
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

    /// <summary>
    /// Apps com sessão de áudio (tocando ou não), agrupados por executável, com os que estão tocando primeiro.
    /// </summary>
    public List<AppAudio> ListarApps()
    {
        var porExe = new Dictionary<string, (string Nome, string? Exe, bool Tocando, List<ISimpleAudioVolume> Controles)>(StringComparer.OrdinalIgnoreCase);
        if (_dispositivo == null) return new List<AppAudio>();

        try
        {
            var iid = CoreAudioIds.IidAudioSessionManager2;
            if (_dispositivo.Activate(ref iid, CoreAudioIds.CLSCTX_ALL, IntPtr.Zero, out var objeto) != 0)
                return new List<AppAudio>();

            var gerenciador = (IAudioSessionManager2)objeto;
            if (gerenciador.GetSessionEnumerator(out var sessoes) != 0)
                return new List<AppAudio>();

            sessoes.GetCount(out int total);
            for (int i = 0; i < total; i++)
            {
                if (sessoes.GetSession(i, out var sessao) != 0) continue;
                if (sessao.GetState(out int estado) != 0 || estado == 2) continue; // 2 = expirada
                if (sessao.IsSystemSoundsSession() == 0) continue;
                sessao.GetProcessId(out uint pid);
                if (pid == 0) continue;

                var exe = JanelasService.ConsultarExe(pid);
                var chave = exe ?? $"pid:{pid}";
                if (!porExe.TryGetValue(chave, out var grupo))
                {
                    var nome = exe != null ? ResolvedorFixados.NomeDoExe(exe) : NomeDoProcesso(pid);
                    grupo = (nome, exe, false, new List<ISimpleAudioVolume>());
                }
                grupo.Controles.Add((ISimpleAudioVolume)sessao);
                porExe[chave] = (grupo.Nome, grupo.Exe, grupo.Tocando || estado == 1, grupo.Controles);
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao listar os apps com áudio", ex);
        }

        var apps = new List<AppAudio>();
        foreach (var (nome, exe, tocando, controles) in porExe.Values)
        {
            controles[0].GetMasterVolume(out float nivel);
            controles[0].GetMute(out bool mudo);
            apps.Add(new AppAudio { Nome = nome, Exe = exe, Tocando = tocando, Nivel = nivel, Mudo = mudo, Controles = controles });
        }
        return apps.OrderByDescending(a => a.Tocando).ThenBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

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
