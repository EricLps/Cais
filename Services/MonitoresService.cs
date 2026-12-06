using System.Runtime.InteropServices;
using Cais.Native;

namespace Cais.Services;

/// <summary>Um monitor ligado ao computador (em pixels de tela).</summary>
internal sealed record MonitorCais(string Nome, string Descricao, RECT Limites, RECT AreaDeTrabalho, bool Principal)
{
    public int Largura => Limites.Right - Limites.Left;
    public int Altura => Limites.Bottom - Limites.Top;
}

/// <summary>Lista os monitores e escolhe, pela configuração, em quais a barra deve aparecer.</summary>
internal static class MonitoresService
{
    /// <summary>Todos os monitores, com o principal primeiro e os demais da esquerda para a direita.</summary>
    public static List<MonitorCais> Listar()
    {
        var brutos = new List<(string Nome, RECT Limites, RECT Trabalho, bool Principal)>();

        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, ref _, _) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>(), szDevice = "" };
            if (NativeMethods.GetMonitorInfoEx(monitor, ref info))
                brutos.Add((info.szDevice, info.rcMonitor, info.rcWork, (info.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0));
            return true;
        }, IntPtr.Zero);

        var ordenados = brutos.OrderByDescending(m => m.Principal).ThenBy(m => m.Limites.Left).ToList();
        var resultado = new List<MonitorCais>();
        for (int i = 0; i < ordenados.Count; i++)
        {
            var m = ordenados[i];
            int largura = m.Limites.Right - m.Limites.Left, altura = m.Limites.Bottom - m.Limites.Top;
            string descricao = $"Monitor {i + 1} · {largura}×{altura}" + (m.Principal ? " (principal)" : "");
            resultado.Add(new MonitorCais(m.Nome, descricao, m.Limites, m.Trabalho, m.Principal));
        }
        return resultado;
    }

    /// <summary>
    /// Monitores em que a barra deve aparecer: os escolhidos que ainda existem; se nenhum, só o principal.
    /// </summary>
    public static List<MonitorCais> Escolhidos(IEnumerable<string> nomesEscolhidos)
    {
        var todos = Listar();
        var nomes = new HashSet<string>(nomesEscolhidos, StringComparer.OrdinalIgnoreCase);
        var escolhidos = todos.Where(m => nomes.Contains(m.Nome)).ToList();
        if (escolhidos.Count == 0)
            escolhidos = todos.Where(m => m.Principal).Take(1).ToList();
        return escolhidos;
    }

    /// <summary>Monitor que contém o ponto (px de tela), ou o principal.</summary>
    public static MonitorCais? DoPonto(int x, int y)
    {
        var todos = Listar();
        return todos.FirstOrDefault(m => x >= m.Limites.Left && x < m.Limites.Right && y >= m.Limites.Top && y < m.Limites.Bottom)
               ?? todos.FirstOrDefault(m => m.Principal);
    }
}
