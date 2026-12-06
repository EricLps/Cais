using System.Runtime.InteropServices;
using Cais.Native;

namespace Cais.Services;

/// <summary>
/// Substitui a barra de tarefas do Windows: liga o "ocultar automaticamente" (a área de trabalho volta a
/// ocupar a tela toda) e esconde de fato as janelas da barra, para ela não reaparecer ao encostar o mouse.
/// </summary>
internal static class BarraTarefaService
{
    private static readonly string[] Classes = { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

    private static int? _estadoOriginal;
    private static bool _substituindo;

    public static bool Substituindo => _substituindo;

    /// <summary>Liga ou desliga a substituição da barra do Windows.</summary>
    public static void Substituir(bool ativar)
    {
        _substituindo = ativar;
        DefinirOcultarAutomaticamente(ativar);
        MostrarBarras(!ativar);
    }

    /// <summary>
    /// Chamada periodicamente: o Explorer às vezes mostra a barra de novo (ao abrir o menu Iniciar,
    /// mudar de monitor...), então ela é escondida outra vez.
    /// </summary>
    public static void Manter()
    {
        if (!_substituindo) return;

        foreach (var barra in Enumerar())
        {
            if (NativeMethods.IsWindowVisible(barra))
                NativeMethods.ShowWindow(barra, NativeMethods.SW_HIDE);
        }
    }

    /// <summary>Devolve a barra ao estado em que estava antes da Cais mexer.</summary>
    public static void Restaurar()
    {
        if (!_substituindo && _estadoOriginal == null) return;
        _substituindo = false;
        MostrarBarras(true);
        DefinirOcultarAutomaticamente(false);
    }

    /// <summary>
    /// Socorro: mostra a barra e tira o ocultar automático mesmo sem saber o estado anterior.
    /// Usado por "Cais.exe --restaurar-barra" quando a Cais foi encerrada à força.
    /// </summary>
    public static void RestaurarForcado()
    {
        _substituindo = false;
        MostrarBarras(true);
        var barra = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (barra == IntPtr.Zero) return;
        var dados = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = barra, lParam = new IntPtr(NativeMethods.ABS_ALWAYSONTOP) };
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETSTATE, ref dados);
    }

    private static void DefinirOcultarAutomaticamente(bool ocultar)
    {
        var barra = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (barra == IntPtr.Zero) return;

        var dados = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = barra };

        // Guarda o estado em que a barra estava antes da Cais mexer, para restaurar ao sair.
        _estadoOriginal ??= (int)NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETSTATE, ref dados).ToUInt32();

        dados.lParam = new IntPtr(ocultar ? NativeMethods.ABS_AUTOHIDE : _estadoOriginal.Value);
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETSTATE, ref dados);
    }

    private static void MostrarBarras(bool mostrar)
    {
        foreach (var barra in Enumerar())
            NativeMethods.ShowWindow(barra, mostrar ? NativeMethods.SW_SHOW : NativeMethods.SW_HIDE);
    }

    /// <summary>A barra principal e as dos outros monitores.</summary>
    private static List<IntPtr> Enumerar()
    {
        var lista = new List<IntPtr>();
        foreach (var classe in Classes)
        {
            var atual = IntPtr.Zero;
            while ((atual = NativeMethods.FindWindowEx(IntPtr.Zero, atual, classe, null)) != IntPtr.Zero)
                lista.Add(atual);
        }
        return lista;
    }
}
