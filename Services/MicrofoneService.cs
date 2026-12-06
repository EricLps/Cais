using System.Runtime.InteropServices;
using System.Windows.Threading;
using Cais.Native;

namespace Cais.Services;

/// <summary>
/// Estado do microfone padrão (Core Audio, entrada): lê e altera o mudo e avisa quando algo
/// (outro app, o próprio Windows) o muda. Troca de microfone padrão reconecta sozinho.
/// </summary>
internal sealed class MicrofoneService : IDisposable
{
    private readonly Dispatcher _ui;
    private IMMDeviceEnumerator? _enumerador;
    private IMMDevice? _dispositivo;
    private IAudioEndpointVolume? _volume;
    private readonly CallbackMicrofone _callback;
    private readonly NotificacaoMicrofone _notificacao;
    private bool _descartado;

    public bool Disponivel => _volume != null;
    public bool Mudo { get; private set; }

    /// <summary>Disparado na thread de UI quando o mudo ou o microfone padrão mudam.</summary>
    public event Action? Mudou;

    public MicrofoneService(Dispatcher ui)
    {
        _ui = ui;
        _callback = new CallbackMicrofone(this);
        _notificacao = new NotificacaoMicrofone(this);

        try
        {
            var tipo = Type.GetTypeFromCLSID(CoreAudioIds.MMDeviceEnumeratorClsid)!;
            _enumerador = (IMMDeviceEnumerator)Activator.CreateInstance(tipo)!;
            _enumerador.RegisterEndpointNotificationCallback(_notificacao);
            Conectar();
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao iniciar o microfone", ex);
        }
    }

    public void AlternarMudo() => DefinirMudo(!Mudo);

    public void DefinirMudo(bool mudo)
    {
        if (_volume == null) return;
        var contexto = Guid.Empty;
        if (_volume.SetMute(mudo, ref contexto) == 0)
        {
            Mudo = mudo;
            Mudou?.Invoke();
        }
    }

    private void Conectar()
    {
        if (_descartado || _enumerador == null) return;

        Desconectar();
        try
        {
            if (_enumerador.GetDefaultAudioEndpoint(EDataFlow.eCapture, ERole.eConsole, out var dispositivo) == 0)
            {
                var iid = CoreAudioIds.IidAudioEndpointVolume;
                if (dispositivo.Activate(ref iid, CoreAudioIds.CLSCTX_ALL, IntPtr.Zero, out var objeto) == 0)
                {
                    _dispositivo = dispositivo;
                    _volume = (IAudioEndpointVolume)objeto;
                    _volume.RegisterControlChangeNotify(_callback);
                    if (_volume.GetMute(out bool mudo) == 0) Mudo = mudo;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao conectar ao microfone", ex);
        }
        Mudou?.Invoke();
    }

    private void Desconectar()
    {
        try
        {
            _volume?.UnregisterControlChangeNotify(_callback);
        }
        catch
        {
            // dispositivo pode ter sumido
        }
        if (_volume != null) Marshal.ReleaseComObject(_volume);
        if (_dispositivo != null) Marshal.ReleaseComObject(_dispositivo);
        _volume = null;
        _dispositivo = null;
        Mudo = false;
    }

    // ---------- callbacks COM (chegam em threads do COM) ----------

    private void AoNotificarMudo(bool mudo) => _ui.BeginInvoke(() =>
    {
        Mudo = mudo;
        Mudou?.Invoke();
    });

    private void AoMudarMicrofonePadrao() => _ui.BeginInvoke(Conectar);

    private sealed class CallbackMicrofone(MicrofoneService dono) : IAudioEndpointVolumeCallback
    {
        public int OnNotify(IntPtr dados)
        {
            // AUDIO_VOLUME_NOTIFICATION_DATA: GUID(16) | BOOL bMuted(4) | ...
            try
            {
                dono.AoNotificarMudo(Marshal.ReadInt32(dados, 16) != 0);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha em OnNotify (microfone)", ex);
            }
            return 0;
        }
    }

    private sealed class NotificacaoMicrofone(MicrofoneService dono) : IMMNotificationClient
    {
        public int OnDeviceStateChanged(string deviceId, uint newState) => 0;
        public int OnDeviceAdded(string deviceId) => 0;
        public int OnDeviceRemoved(string deviceId) => 0;
        public int OnPropertyValueChanged(string deviceId, PROPERTYKEY key) => 0;

        public int OnDefaultDeviceChanged(EDataFlow flow, ERole role, string defaultDeviceId)
        {
            if (flow == EDataFlow.eCapture && role == ERole.eConsole)
                dono.AoMudarMicrofonePadrao();
            return 0;
        }
    }

    public void Dispose()
    {
        _descartado = true;
        try
        {
            _enumerador?.UnregisterEndpointNotificationCallback(_notificacao);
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
