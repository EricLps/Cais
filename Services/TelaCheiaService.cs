using System.Text;
using Cais.Native;

namespace Cais.Services;

/// <summary>Detecta se o app em primeiro plano está em tela cheia (jogo, vídeo).</summary>
internal static class TelaCheiaService
{
    /// <param name="meuMonitor">Só conta se a janela em tela cheia estiver neste monitor (várias barras, uma por monitor).</param>
    public static bool EmTelaCheia(IntPtr primeiroPlano, IntPtr minhaJanela, IntPtr meuMonitor)
    {
        if (primeiroPlano == IntPtr.Zero || primeiroPlano == minhaJanela)
            return false;

        // Área de trabalho e barra de tarefas cobrem o monitor, mas não contam.
        var classe = new StringBuilder(256);
        NativeMethods.GetClassName(primeiroPlano, classe, classe.Capacity);
        var nome = classe.ToString();
        if (nome is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
            return false;

        // Janela maximizada não é tela cheia.
        if (NativeMethods.IsZoomed(primeiroPlano))
            return false;

        if (!NativeMethods.IsWindowVisible(primeiroPlano) || NativeMethods.IsIconic(primeiroPlano))
            return false;

        if (!NativeMethods.GetWindowRect(primeiroPlano, out var janela))
            return false;

        var monitor = NativeMethods.MonitorFromWindow(primeiroPlano, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (monitor != meuMonitor)
            return false;

        var info = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
            return false;

        var m = info.rcMonitor;
        return janela.Left <= m.Left && janela.Top <= m.Top && janela.Right >= m.Right && janela.Bottom >= m.Bottom;
    }
}
