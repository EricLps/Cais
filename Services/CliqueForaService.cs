using System.Windows.Threading;
using Cais.Native;

namespace Cais.Services;

/// <summary>
/// Avisa quando a pessoa clica numa janela de outro programa. Os painéis da Cais (mixer, música, bandeja...)
/// não recebem foco, então o Windows não avisa quando perdem o foco: sem isto eles ficariam abertos
/// ao clicar em qualquer outra janela.
/// </summary>
internal sealed class CliqueForaService : IDisposable
{
    private const int VK_LBUTTON = 0x01, VK_RBUTTON = 0x02, VK_MBUTTON = 0x04;

    private static readonly uint MeuProcesso = (uint)Environment.ProcessId;

    private readonly DispatcherTimer _relogio;
    private readonly Action _aoClicarFora;
    private bool _botaoApertado = true; // o clique que abriu o painel ainda pode estar apertado

    public CliqueForaService(Action aoClicarFora)
    {
        _aoClicarFora = aoClicarFora;
        _relogio = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(60) };
        _relogio.Tick += (_, _) => Verificar();
        _relogio.Start();
    }

    private void Verificar()
    {
        bool apertado = BotaoApertado();
        bool novoClique = apertado && !_botaoApertado;
        _botaoApertado = apertado;
        if (!novoClique || !NativeMethods.GetCursorPos(out var ponto)) return;

        var janela = NativeMethods.WindowFromPoint(ponto);
        if (janela != IntPtr.Zero)
        {
            NativeMethods.GetWindowThreadProcessId(janela, out uint processo);
            if (processo == MeuProcesso) return; // clique na própria Cais: o WPF cuida
        }

        Dispose();
        _aoClicarFora();
    }

    private static bool BotaoApertado() =>
        (NativeMethods.GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 ||
        (NativeMethods.GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0 ||
        (NativeMethods.GetAsyncKeyState(VK_MBUTTON) & 0x8000) != 0;

    public void Dispose() => _relogio.Stop();
}
