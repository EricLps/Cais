using Cais.Models;

namespace Cais.Services;

/// <summary>Monta a lista de entradas exibidas na dock.</summary>
internal static class EntradasService
{
    /// <summary>Entradas dos apps fixados, na ordem da configuração.</summary>
    public static List<EntradaDock> ConstruirFixados(CaisConfig config)
    {
        var lista = new List<EntradaDock>();
        foreach (var item in config.Fixados)
        {
            var resolvido = ResolvedorFixados.Resolver(item.Caminho);
            if (resolvido == null)
                continue; // arquivo sumiu: não exibe, mas mantém na configuração

            lista.Add(new EntradaDock
            {
                Chave = "fix:" + item.Caminho.ToLowerInvariant(),
                Nome = resolvido.Nome,
                ArquivoFixado = resolvido.Caminho,
                Exe = resolvido.Exe,
                CaminhoIcone = resolvido.CaminhoIcone,
                EhPasta = resolvido.EhPasta
            });
        }
        return lista;
    }
}
