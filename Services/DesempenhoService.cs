using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Cais.Services;

/// <summary>Uso de processador e de memória do computador, lidos a cada 2 segundos enquanto o widget está ligado.</summary>
internal sealed class DesempenhoService : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Tempo { public uint Baixo, Alto; public ulong Valor => ((ulong)Alto << 32) | Baixo; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoriaGlobal
    {
        public uint Tamanho;
        public uint EmUso;
        public ulong TotalFisico, DisponivelFisico, TotalPaginacao, DisponivelPaginacao, TotalVirtual, DisponivelVirtual, Estendida;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out Tempo ocioso, out Tempo kernel, out Tempo usuario);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoriaGlobal memoria);

    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(2) };
    private ulong _ociosoAntes, _totalAntes;

    public double Processador { get; private set; }
    public double Memoria { get; private set; }
    public double MemoriaUsadaGb { get; private set; }
    public double MemoriaTotalGb { get; private set; }

    public event Action? Mudou;

    public DesempenhoService()
    {
        _relogio.Tick += (_, _) => Ler();
    }

    public void Ativar(bool ligar)
    {
        if (ligar == _relogio.IsEnabled) return;
        if (!ligar)
        {
            _relogio.Stop();
            return;
        }
        _ociosoAntes = _totalAntes = 0;
        Ler();
        _relogio.Start();
    }

    private void Ler()
    {
        if (GetSystemTimes(out var ocioso, out var kernel, out var usuario))
        {
            // "kernel" já inclui o tempo ocioso.
            ulong total = kernel.Valor + usuario.Valor;
            if (_totalAntes != 0 && total > _totalAntes)
            {
                double ociosoDelta = ocioso.Valor - _ociosoAntes;
                double totalDelta = total - _totalAntes;
                Processador = Math.Clamp((1 - ociosoDelta / totalDelta) * 100, 0, 100);
            }
            _ociosoAntes = ocioso.Valor;
            _totalAntes = total;
        }

        var memoria = new MemoriaGlobal { Tamanho = (uint)Marshal.SizeOf<MemoriaGlobal>() };
        if (GlobalMemoryStatusEx(ref memoria))
        {
            Memoria = memoria.EmUso;
            MemoriaTotalGb = memoria.TotalFisico / 1073741824.0;
            MemoriaUsadaGb = (memoria.TotalFisico - memoria.DisponivelFisico) / 1073741824.0;
        }
        Mudou?.Invoke();
    }

    public void Dispose() => _relogio.Stop();
}
