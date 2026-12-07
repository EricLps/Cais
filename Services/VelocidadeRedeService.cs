using System.Net.NetworkInformation;
using System.Windows.Threading;

namespace Cais.Services;

/// <summary>Velocidade de download e upload somando as placas de rede ativas, medida a cada 2 segundos.</summary>
internal sealed class VelocidadeRedeService : IDisposable
{
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(2) };
    private long _recebidosAntes = -1, _enviadosAntes;
    private DateTime _instanteAntes;

    public double Baixando { get; private set; }
    public double Enviando { get; private set; }

    public event Action? Mudou;

    public VelocidadeRedeService()
    {
        _relogio.Tick += (_, _) => Medir();
    }

    public void Ativar(bool ligar)
    {
        if (ligar == _relogio.IsEnabled) return;
        if (!ligar)
        {
            _relogio.Stop();
            return;
        }
        _recebidosAntes = -1;
        Medir();
        _relogio.Start();
    }

    private void Medir()
    {
        long recebidos = 0, enviados = 0;
        try
        {
            foreach (var placa in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (placa.OperationalStatus != OperationalStatus.Up
                    || placa.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    continue;
                var estatisticas = placa.GetIPv4Statistics();
                recebidos += estatisticas.BytesReceived;
                enviados += estatisticas.BytesSent;
            }
        }
        catch (NetworkInformationException)
        {
            return;
        }

        var agora = DateTime.UtcNow;
        if (_recebidosAntes >= 0)
        {
            double segundos = Math.Max(0.1, (agora - _instanteAntes).TotalSeconds);
            Baixando = Math.Max(0, (recebidos - _recebidosAntes) / segundos);
            Enviando = Math.Max(0, (enviados - _enviadosAntes) / segundos);
        }
        _recebidosAntes = recebidos;
        _enviadosAntes = enviados;
        _instanteAntes = agora;
        Mudou?.Invoke();
    }

    public void Dispose() => _relogio.Stop();
}
