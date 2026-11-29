using Cais.Native;

namespace Cais.Services;

/// <summary>Traz janelas pra frente, minimiza e alterna entre janelas de um mesmo app.</summary>
internal static class AtivadorJanelas
{
    /// <summary>
    /// Comportamento do clique em um app já aberto:
    /// - fora de foco: traz a janela mais acima pra frente;
    /// - em foco com uma janela: minimiza;
    /// - em foco com várias janelas: alterna para a próxima.
    /// </summary>
    public static void AlternarOuMinimizar(IReadOnlyList<IntPtr> janelas)
    {
        if (janelas.Count == 0) return;

        var primeiroPlano = NativeMethods.GetForegroundWindow();
        int indiceAtual = -1;
        for (int i = 0; i < janelas.Count; i++)
        {
            if (janelas[i] == primeiroPlano) { indiceAtual = i; break; }
        }

        if (indiceAtual < 0)
        {
            // Usa a janela mais acima na ordem de z (já vem assim da enumeração).
            Ativar(janelas[0]);
            return;
        }

        if (janelas.Count == 1)
        {
            NativeMethods.ShowWindow(janelas[0], NativeMethods.SW_MINIMIZE);
            return;
        }

        // Ordem estável (por handle) para o rodízio não ficar alternando só entre as 2 do topo.
        var ordenadas = janelas.OrderBy(h => h.ToInt64()).ToList();
        int pos = ordenadas.IndexOf(primeiroPlano);
        Ativar(ordenadas[(pos + 1) % ordenadas.Count]);
    }

    /// <summary>Restaura (se minimizada) e traz a janela pra frente.</summary>
    public static void Ativar(IntPtr hwnd)
    {
        if (!NativeMethods.IsWindow(hwnd)) return;

        if (NativeMethods.IsIconic(hwnd))
            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);

        if (NativeMethods.SetForegroundWindow(hwnd))
            return;

        // Plano B: anexa a thread de entrada à da janela em primeiro plano.
        var frente = NativeMethods.GetForegroundWindow();
        uint threadFrente = NativeMethods.GetWindowThreadProcessId(frente, out _);
        uint minhaThread = NativeMethods.GetCurrentThreadId();

        bool anexou = false;
        if (threadFrente != 0 && threadFrente != minhaThread)
            anexou = NativeMethods.AttachThreadInput(minhaThread, threadFrente, true);
        try
        {
            NativeMethods.BringWindowToTop(hwnd);
            NativeMethods.SetForegroundWindow(hwnd);
        }
        finally
        {
            if (anexou)
                NativeMethods.AttachThreadInput(minhaThread, threadFrente, false);
        }
    }

    /// <summary>Pede o fechamento (WM_CLOSE) de todas as janelas informadas.</summary>
    public static void Fechar(IEnumerable<IntPtr> janelas)
    {
        foreach (var hwnd in janelas)
            NativeMethods.PostMessage(hwnd, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }
}
