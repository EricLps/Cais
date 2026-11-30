using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Cais.Native;

namespace Cais.Services;

internal sealed record ItemResolvido(string Caminho, string? Exe, string Nome, string CaminhoIcone, bool EhPasta);

/// <summary>Resolve um item fixado (.exe, .lnk ou pasta) até o .exe real, nome e origem do ícone.</summary>
internal static class ResolvedorFixados
{
    private const uint SLR_NO_UI = 0x1;
    private const uint SLR_NOUPDATE = 0x8;
    private const uint SLR_NOSEARCH = 0x10;
    private const uint SLR_NOTRACK = 0x20;

    private static readonly Dictionary<string, ItemResolvido> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Esquece o que foi resolvido (usar quando a lista de fixados muda).</summary>
    public static void LimparCache() => Cache.Clear();

    public static ItemResolvido? Resolver(string caminho)
    {
        if (Cache.TryGetValue(caminho, out var emCache))
            return emCache;

        var resolvido = ResolverSemCache(caminho);
        if (resolvido != null)
            Cache[caminho] = resolvido;
        return resolvido;
    }

    private static ItemResolvido? ResolverSemCache(string caminho)
    {
        try
        {
            caminho = Environment.ExpandEnvironmentVariables(caminho);

            if (Directory.Exists(caminho))
            {
                var limpo = caminho.TrimEnd('\\', '/');
                var nome = Path.GetFileName(limpo);
                return new ItemResolvido(caminho, null, string.IsNullOrEmpty(nome) ? caminho : nome, caminho, true);
            }

            if (!File.Exists(caminho))
                return null;

            if (caminho.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var nomeLnk = Path.GetFileNameWithoutExtension(caminho);
                var (alvo, iconePersonalizado) = LerAtalho(caminho);

                string? exe = null;
                bool alvoEhPasta = false;
                if (!string.IsNullOrEmpty(alvo))
                {
                    if (File.Exists(alvo) && alvo.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        exe = alvo;
                    else if (Directory.Exists(alvo))
                        alvoEhPasta = true;
                }

                // Ícone do .lnk quando ele tem ícone próprio; senão o do .exe (sem seta de atalho).
                var caminhoIcone = !string.IsNullOrEmpty(iconePersonalizado) ? caminho : (exe ?? caminho);
                return new ItemResolvido(caminho, exe, nomeLnk, caminhoIcone, alvoEhPasta);
            }

            if (caminho.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return new ItemResolvido(caminho, caminho, NomeDoExe(caminho), caminho, false);

            // Outros arquivos: abre pelo shell mesmo assim.
            return new ItemResolvido(caminho, null, Path.GetFileNameWithoutExtension(caminho), caminho, false);
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao resolver '{caminho}'", ex);
            return null;
        }
    }

    /// <summary>Nome amigável de um .exe (descrição do arquivo ou nome sem extensão).</summary>
    public static string NomeDoExe(string exe)
    {
        try
        {
            var descricao = FileVersionInfo.GetVersionInfo(exe).FileDescription;
            if (!string.IsNullOrWhiteSpace(descricao))
                return descricao.Trim();
        }
        catch
        {
            // ignora e usa o nome do arquivo
        }
        return Path.GetFileNameWithoutExtension(exe);
    }

    /// <summary>Lê o destino de um .lnk via IShellLinkW + IPersistFile.</summary>
    private static (string? Alvo, string? Icone) LerAtalho(string lnk)
    {
        IShellLinkW? link = null;
        try
        {
            link = (IShellLinkW)new ShellLinkClasse();
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Load(lnk, 0);
            try
            {
                link.Resolve(IntPtr.Zero, SLR_NO_UI | SLR_NOUPDATE | SLR_NOSEARCH | SLR_NOTRACK);
            }
            catch
            {
                // se não resolver, ainda tentamos ler o caminho gravado
            }

            var sbAlvo = new StringBuilder(1024);
            link.GetPath(sbAlvo, sbAlvo.Capacity, IntPtr.Zero, 0);

            var sbIcone = new StringBuilder(1024);
            link.GetIconLocation(sbIcone, sbIcone.Capacity, out _);

            var alvo = Environment.ExpandEnvironmentVariables(sbAlvo.ToString());
            return (alvo, sbIcone.ToString());
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao ler atalho '{lnk}'", ex);
            return (null, null);
        }
        finally
        {
            if (link != null)
                Marshal.ReleaseComObject(link);
        }
    }
}
