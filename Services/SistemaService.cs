using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Cais.Services;

internal enum TipoDeRede { Desconectada, Wifi, Cabo, Outra }

/// <summary>Bateria (quando o computador tem) e tipo de conexão de rede. Confere a cada poucos segundos.</summary>
internal sealed class SistemaService : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct EstadoDeEnergia
    {
        public byte LinhaCA;
        public byte Bateria;
        public byte Porcentagem;
        public byte Reservado;
        public int SegundosRestantes;
        public int SegundosTotais;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out EstadoDeEnergia estado);

    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(10) };

    public bool TemBateria { get; private set; }
    public int Porcentagem { get; private set; }
    public bool Carregando { get; private set; }
    public TipoDeRede Rede { get; private set; }
    public string NomeDaRede { get; private set; } = "";

    public event Action? Mudou;

    public SistemaService()
    {
        Atualizar(false);
        _relogio.Tick += (_, _) => Atualizar(true);
        _relogio.Start();
    }

    private void Atualizar(bool avisar)
    {
        bool tinha = TemBateria;
        int pct = Porcentagem;
        bool carregando = Carregando;
        var rede = Rede;
        string nome = NomeDaRede;

        if (GetSystemPowerStatus(out var e) && (e.Bateria & 128) == 0 && e.Porcentagem <= 100)
        {
            TemBateria = true;
            Porcentagem = e.Porcentagem;
            Carregando = e.LinhaCA == 1;
        }
        else
        {
            TemBateria = false;
        }

        LerRede();

        if (avisar && (tinha != TemBateria || pct != Porcentagem || carregando != Carregando || rede != Rede || nome != NomeDaRede))
            Mudou?.Invoke();
    }

    private void LerRede()
    {
        Rede = TipoDeRede.Desconectada;
        NomeDaRede = "";
        try
        {
            foreach (var placa in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (placa.OperationalStatus != OperationalStatus.Up) continue;
                if (placa.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                if (placa.GetIPProperties().GatewayAddresses.Count == 0) continue; // sem rota para fora: não conta

                Rede = placa.NetworkInterfaceType switch
                {
                    NetworkInterfaceType.Wireless80211 => TipoDeRede.Wifi,
                    NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => TipoDeRede.Cabo,
                    _ => TipoDeRede.Outra
                };
                NomeDaRede = placa.Name;
                // Prefere Wi-Fi/cabo a adaptadores virtuais: só para ao achar um deles.
                if (Rede is TipoDeRede.Wifi or TipoDeRede.Cabo) return;
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao ler a rede", ex);
        }
    }

    public void Dispose() => _relogio.Stop();
}
