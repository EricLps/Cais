using System.Windows.Threading;
using Cais.Models;

namespace Cais.Services;

/// <summary>
/// Traz para a dock os apps fixados na barra de tarefas do Windows (os atalhos de
/// %APPDATA%\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar). Cada atalho é importado uma vez só:
/// quem já foi visto não volta se você tirar o ícone da dock.
/// </summary>
internal sealed class FixadosDoWindowsService : IDisposable
{
    private static readonly string Pasta = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

    private readonly Func<CaisConfig> _config;
    private readonly Action _aoImportar;
    private readonly Action _salvar;
    private readonly Dispatcher _ui;
    private readonly DispatcherTimer _espera = new() { Interval = TimeSpan.FromSeconds(2) };
    private FileSystemWatcher? _vigia;

    public FixadosDoWindowsService(Dispatcher ui, Func<CaisConfig> config, Action salvar, Action aoImportar)
    {
        _ui = ui;
        _config = config;
        _salvar = salvar;
        _aoImportar = aoImportar;
        _espera.Tick += (_, _) =>
        {
            _espera.Stop();
            if (Importar()) _aoImportar();
        };
    }

    /// <summary>Importa agora e passa a vigiar a pasta para pegar o que você fixar depois.</summary>
    public void Iniciar()
    {
        Importar();
        try
        {
            if (!Directory.Exists(Pasta)) return;
            _vigia = new FileSystemWatcher(Pasta, "*.lnk") { EnableRaisingEvents = true };
            _vigia.Created += (_, _) => _ui.BeginInvoke(Reagendar);
            _vigia.Renamed += (_, _) => _ui.BeginInvoke(Reagendar);
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao vigiar os fixados do Windows", ex);
        }
    }

    // A fixação grava o arquivo em etapas: espera um pouco antes de ler.
    private void Reagendar()
    {
        _espera.Stop();
        _espera.Start();
    }

    /// <summary>Acrescenta à lista de fixados os atalhos novos da barra do Windows. Devolve se algo entrou.</summary>
    public bool Importar()
    {
        var config = _config();
        if (!config.ImportarFixadosDoWindows || !Directory.Exists(Pasta)) return false;

        bool mudou = false;
        try
        {
            var atalhos = new DirectoryInfo(Pasta).GetFiles("*.lnk").OrderBy(a => a.CreationTimeUtc);
            foreach (var atalho in atalhos)
            {
                if (config.FixadosDoWindowsVistos.Contains(atalho.Name, StringComparer.OrdinalIgnoreCase)) continue;
                config.FixadosDoWindowsVistos.Add(atalho.Name);
                mudou = true;

                var novo = ResolvedorFixados.Resolver(atalho.FullName);
                if (novo == null || JaFixado(config, novo)) continue;
                config.Fixados.Add(new ItemFixado { Caminho = atalho.FullName });
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao importar os fixados do Windows", ex);
        }

        if (mudou) _salvar();
        return mudou;
    }

    /// <summary>Já existe na dock um item que abre o mesmo programa.</summary>
    private static bool JaFixado(CaisConfig config, ItemResolvido novo) =>
        config.Fixados.Any(f =>
        {
            var existente = ResolvedorFixados.Resolver(f.Caminho);
            if (existente == null) return false;
            if (novo.Exe != null && existente.Exe != null)
                return string.Equals(novo.Exe, existente.Exe, StringComparison.OrdinalIgnoreCase);
            return string.Equals(novo.Nome, existente.Nome, StringComparison.OrdinalIgnoreCase);
        });

    public void Dispose()
    {
        _espera.Stop();
        _vigia?.Dispose();
    }
}
