using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Cais.Models;
using Cais.Opcoes;
using Cais.Services;
using Cais.Widgets;
using Cais.Widgets.Subicones;

namespace Cais;

/// <summary>
/// Dono do que é compartilhado entre as barras (configuração, clima, volume, lista de apps) e do ciclo de
/// vida das janelas: uma <see cref="DockWindow"/> por monitor escolhido.
/// </summary>
internal sealed class GerenciadorDocks
{
    private readonly Dispatcher _ui;
    private readonly List<DockWindow> _docks = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public ConfigService ConfigService { get; } = ConfigService.Carregar();
    public EntradasService Entradas { get; } = new();
    public ClimaService Clima { get; }
    public VolumeService Volume { get; }
    public MicrofoneService Microfone { get; }
    public MidiaService Midia { get; }
    public SistemaService Sistema { get; }
    public LimitesClaudeService ClaudeLimites { get; }
    public DesempenhoService Desempenho { get; }
    public VelocidadeRedeService VelocidadeRede { get; }
    public TemporizadorService Temporizador { get; }
    public CatalogoSubicones Subicones { get; }
    private readonly FixadosDoWindowsService _fixadosDoWindows;

    public CaisConfig Config => ConfigService.Config;

    public GerenciadorDocks(Dispatcher ui)
    {
        _ui = ui;
        Clima = new ClimaService(Config.Cidade);
        Volume = new VolumeService(ui);
        Microfone = new MicrofoneService(ui);
        Midia = new MidiaService(ui);
        Sistema = new SistemaService();
        Desempenho = new DesempenhoService();
        VelocidadeRede = new VelocidadeRedeService();
        Temporizador = new TemporizadorService();
        ClaudeLimites = new LimitesClaudeService();
        Subicones = new CatalogoSubicones(Volume, Microfone);
        _fixadosDoWindows = new FixadosDoWindowsService(ui, () => Config, ConfigService.Salvar, () =>
        {
            ResolvedorFixados.LimparCache();
            RecriarIcones();
        });
    }

    public void Iniciar()
    {
        if (Config.OcultarBarraTarefas)
            BarraTarefaService.Substituir(true);

        _fixadosDoWindows.Iniciar();
        SincronizarMonitores();
        Clima.Iniciar();

        _timer.Tick += (_, _) => Atualizar();
        _timer.Start();
        SystemEvents.DisplaySettingsChanged += AoMudarMonitores;
    }

    public void Encerrar()
    {
        _timer.Stop();
        SystemEvents.DisplaySettingsChanged -= AoMudarMonitores;
        foreach (var dock in _docks.ToList())
            dock.Close();
        _docks.Clear();
        BarraTarefaService.Restaurar();
        Clima.Dispose();
        Volume.Dispose();
        Microfone.Dispose();
        Midia.Dispose();
        Sistema.Dispose();
        ClaudeLimites.Dispose();
        Desempenho.Dispose();
        VelocidadeRede.Dispose();
        Temporizador.Dispose();
        _fixadosDoWindows.Dispose();
    }

    private void AoMudarMonitores(object? sender, EventArgs e) => _ui.BeginInvoke(SincronizarMonitores);

    // ---------- monitores ----------

    /// <summary>Cria, move ou fecha as barras para casar com os monitores escolhidos que existem agora.</summary>
    public void SincronizarMonitores()
    {
        var escolhidos = MonitoresService.Escolhidos(Config.Monitores);
        var nomes = escolhidos.Select(m => m.Nome).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var dock in _docks.Where(d => !nomes.Contains(d.Monitor.Nome)).ToList())
        {
            _docks.Remove(dock);
            dock.Close();
        }

        foreach (var monitor in escolhidos)
        {
            var existente = _docks.FirstOrDefault(d => d.Monitor.Nome.Equals(monitor.Nome, StringComparison.OrdinalIgnoreCase));
            if (existente != null)
            {
                existente.AtualizarMonitor(monitor);
                continue;
            }

            var novo = new DockWindow(this, monitor);
            _docks.Add(novo);
            novo.Show();
        }
    }

    // ---------- atualização ----------

    /// <summary>Monta a lista de apps uma vez e entrega a todas as barras.</summary>
    public void Atualizar()
    {
        BarraTarefaService.Manter();
        var (fixados, abertos) = Entradas.Construir(Config);
        foreach (var dock in _docks.ToList())
            dock.Atualizar(fixados, abertos);
    }

    /// <summary>Reaplica aparência, visibilidade e monitores em todas as barras.</summary>
    public void AplicarTodas()
    {
        SincronizarMonitores();
        foreach (var dock in _docks)
            dock.AplicarAparencia();
    }

    /// <summary>Refaz os ícones (ex.: depois de mudar o tamanho).</summary>
    public void RecriarIcones()
    {
        foreach (var dock in _docks)
            dock.ForcarRecriar();
        Atualizar();
    }

    /// <summary>Entradas atuais, para uma barra recém-criada já nascer preenchida.</summary>
    public (List<EntradaDock> Fixados, List<EntradaDock> Abertos) EntradasAtuais() => Entradas.Construir(Config);

    // ---------- ações compartilhadas ----------

    public void AbrirConfiguracoes(string? pagina = null) =>
        JanelaConfiguracoes.Abrir(new ContextoConfiguracoes
        {
            Config = Config,
            Subicones = Subicones.Todos,
            Aplicar = AplicarTodas,
            Salvar = ConfigService.Salvar,
            RecriarIcones = RecriarIcones,
            AlterarCidade = ConfigurarCidadeAsync,
            AbrirPastaDeConfiguracoes = AbrirPastaDeConfiguracoes,
            ImportarFixadosAgora = () =>
            {
                Config.FixadosDoWindowsVistos.Clear();
                if (_fixadosDoWindows.Importar()) { ResolvedorFixados.LimparCache(); RecriarIcones(); }
            },
            EntrarNoClaude = ClaudeLimites.Entrar,
            SubstituirBarraDeTarefas = substituir =>
            {
                Config.OcultarBarraTarefas = substituir;
                Config.ReservarEspaco = substituir;
                BarraTarefaService.Substituir(substituir);
                ConfigService.Salvar();
                AplicarTodas();
            }
        }, pagina);

    public async Task ConfigurarCidadeAsync()
    {
        var cidade = DialogoTexto.Pedir("Cidade do clima", "Digite o nome da cidade (ex.: São Paulo):", Config.Cidade);
        if (string.IsNullOrWhiteSpace(cidade)) return;

        if (await Clima.TrocarCidadeAsync(cidade))
        {
            Config.Cidade = cidade;
            ConfigService.Salvar();
        }
        else
        {
            MessageBox.Show($"Não foi possível encontrar \"{cidade}\" (ou está sem internet).",
                "Cais — Clima", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void AbrirPastaDeConfiguracoes()
    {
        Directory.CreateDirectory(ConfigService.Pasta);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{ConfigService.Pasta}\"") { UseShellExecute = true });
    }

    public void Sair()
    {
        BarraTarefaService.Restaurar();
        Application.Current.Shutdown();
    }
}
