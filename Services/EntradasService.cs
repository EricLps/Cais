using Cais.Models;

namespace Cais.Services;

/// <summary>Monta a lista de entradas exibidas na dock: fixados + abertos não fixados.</summary>
internal sealed class EntradasService
{
    private readonly JanelasService _janelas = new();

    // Ordem estável dos apps abertos não fixados (o primeiro a abrir fica mais à esquerda).
    private readonly List<string> _ordemAbertos = new();

    public JanelasService Janelas => _janelas;

    /// <summary>Resultado: entradas fixadas, entradas abertas não fixadas e o exe em primeiro plano.</summary>
    public (List<EntradaDock> Fixados, List<EntradaDock> Abertos) Construir(CaisConfig config)
    {
        var janelas = _janelas.Enumerar();
        var primeiroPlano = Native.NativeMethods.GetForegroundWindow();
        var exePrimeiroPlano = _janelas.ExeDaJanela(primeiroPlano);

        // Agrupa por caminho do .exe, mantendo a ordem de z.
        var porExe = new Dictionary<string, List<JanelaInfo>>(StringComparer.OrdinalIgnoreCase);
        foreach (var j in janelas)
        {
            if (!porExe.TryGetValue(j.ExePath, out var lista))
                porExe[j.ExePath] = lista = new List<JanelaInfo>();
            lista.Add(j);
        }

        var fixados = new List<EntradaDock>();
        var exesFixados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in config.Fixados)
        {
            var resolvido = ResolvedorFixados.Resolver(item.Caminho);
            if (resolvido == null) continue;

            var entrada = new EntradaDock
            {
                Chave = "fix:" + item.Caminho.ToLowerInvariant(),
                Nome = resolvido.Nome,
                ArquivoFixado = resolvido.Caminho,
                Exe = resolvido.Exe,
                CaminhoIcone = resolvido.CaminhoIcone,
                EhPasta = resolvido.EhPasta
            };

            if (resolvido.Exe != null)
            {
                exesFixados.Add(resolvido.Exe);
                if (porExe.TryGetValue(resolvido.Exe, out var abertas))
                {
                    entrada.Janelas.AddRange(abertas.Select(a => a.Hwnd));
                    entrada.EmPrimeiroPlano = exePrimeiroPlano != null &&
                        exePrimeiroPlano.Equals(resolvido.Exe, StringComparison.OrdinalIgnoreCase);
                }
            }
            fixados.Add(entrada);
        }

        // Abertos não fixados
        var chavesAbertos = porExe.Keys.Where(e => !exesFixados.Contains(e)).ToList();
        _ordemAbertos.RemoveAll(e => !chavesAbertos.Contains(e, StringComparer.OrdinalIgnoreCase));
        foreach (var exe in chavesAbertos)
        {
            if (!_ordemAbertos.Contains(exe, StringComparer.OrdinalIgnoreCase))
                _ordemAbertos.Add(exe);
        }

        var abertos = new List<EntradaDock>();
        foreach (var exe in _ordemAbertos)
        {
            var lista = porExe[chavesAbertos.First(c => c.Equals(exe, StringComparison.OrdinalIgnoreCase))];
            var entrada = new EntradaDock
            {
                Chave = "exe:" + exe.ToLowerInvariant(),
                Nome = NomeCache.Obter(exe),
                Exe = exe,
                CaminhoIcone = CaminhoDoIcone(exe, lista),
                EmPrimeiroPlano = exePrimeiroPlano != null && exePrimeiroPlano.Equals(exe, StringComparison.OrdinalIgnoreCase)
            };
            entrada.Janelas.AddRange(lista.Select(a => a.Hwnd));
            abertos.Add(entrada);
        }

        return (fixados, abertos);
    }

    /// <summary>Apps da Store usam o ícone do manifesto (shell:AppsFolder); os demais, o do .exe.</summary>
    private static string CaminhoDoIcone(string exe, List<JanelaInfo> janelas)
    {
        var appId = janelas.Select(j => j.AppId).FirstOrDefault(id => !string.IsNullOrEmpty(id));
        return appId != null ? "shell:AppsFolder\\" + appId : exe;
    }

    /// <summary>Cache de nomes amigáveis (ler a versão do arquivo é lento).</summary>
    private static class NomeCache
    {
        private static readonly Dictionary<string, string> Nomes = new(StringComparer.OrdinalIgnoreCase);

        public static string Obter(string exe)
        {
            if (!Nomes.TryGetValue(exe, out var nome))
                Nomes[exe] = nome = ResolvedorFixados.NomeDoExe(exe);
            return nome;
        }
    }
}
