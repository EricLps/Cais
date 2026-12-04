using System.Runtime.InteropServices;
using Cais.Native;

namespace Cais.Services;

/// <summary>Liga/desliga o ocultar automático da barra de tarefas do Windows (ABM_SETSTATE).</summary>
internal static class BarraTarefaService
{
    private static int? _estadoOriginal;

    public static void OcultarAutomaticamente(bool ocultar)
    {
        var barra = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (barra == IntPtr.Zero) return;

        var dados = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = barra };

        // Guarda o estado em que a barra estava antes da Cais mexer, para restaurar ao sair.
        _estadoOriginal ??= (int)NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETSTATE, ref dados).ToUInt32();

        dados.lParam = new IntPtr(ocultar ? NativeMethods.ABS_AUTOHIDE : _estadoOriginal.Value);
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETSTATE, ref dados);
    }

    /// <summary>Devolve a barra ao estado original (evita deixá-la escondida se a Cais for fechada).</summary>
    public static void Restaurar()
    {
        if (_estadoOriginal != null)
            OcultarAutomaticamente(false);
    }
}
