using Cais.Models;

namespace Cais.Services;

/// <summary>Apps comuns que entram fixados na primeira execução, se existirem na máquina.</summary>
internal static class PadroesIniciais
{
    public static List<ItemFixado> Gerar()
    {
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        var candidatos = new List<string?>
        {
            // Explorer
            Primeiro(Path.Combine(windows, "explorer.exe")),
            // Edge
            Primeiro(Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                     Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe")),
            // Chrome
            Primeiro(Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"),
                     Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"),
                     Path.Combine(local, @"Google\Chrome\Application\chrome.exe")),
            // VS Code
            Primeiro(Path.Combine(local, @"Programs\Microsoft VS Code\Code.exe"),
                     Path.Combine(pf, @"Microsoft VS Code\Code.exe")),
            // IntelliJ IDEA
            Glob(Path.Combine(pf, "JetBrains"), "IntelliJ IDEA*", @"bin\idea64.exe")
                ?? Glob(Path.Combine(local, @"Programs"), "IntelliJ IDEA*", @"bin\idea64.exe"),
            // Spotify
            Primeiro(Path.Combine(roaming, @"Spotify\Spotify.exe")),
            // Discord (a pasta app-x.y.z muda a cada atualização; pega a mais recente)
            Glob(Path.Combine(local, "Discord"), "app-*", "Discord.exe")
        };

        return candidatos
            .Where(c => c != null)
            .Select(c => new ItemFixado { Caminho = c! })
            .ToList();
    }

    private static string? Primeiro(params string[] caminhos) =>
        caminhos.FirstOrDefault(File.Exists);

    /// <summary>Procura pastaBase\padraoPasta\subCaminho e devolve a mais recente (ordem alfabética).</summary>
    private static string? Glob(string pastaBase, string padraoPasta, string subCaminho)
    {
        try
        {
            if (!Directory.Exists(pastaBase)) return null;
            return Directory.GetDirectories(pastaBase, padraoPasta)
                .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                .Select(d => Path.Combine(d, subCaminho))
                .FirstOrDefault(File.Exists);
        }
        catch
        {
            return null;
        }
    }
}
