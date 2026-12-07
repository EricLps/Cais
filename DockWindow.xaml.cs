using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Cais.Models;
using Cais.Native;
using Cais.Opcoes;
using Cais.Services;
using Cais.Widgets;
using Cais.Widgets.Subicones;

namespace Cais;

public partial class DockWindow : Window
{
    private readonly GerenciadorDocks _gerenciador;
    private readonly Dictionary<string, SlotApp> _slots = new();
    private readonly Border _separador = new()
    {
        Width = 1,
        VerticalAlignment = VerticalAlignment.Top,
        Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255))
    };

    private List<EntradaDock> _fixados = new();
    private List<EntradaDock> _abertos = new();
    private string _assinaturaEstrutura = "";
    private IntPtr _hwnd;
    private bool _emTelaCheia;
    private bool _primeiraMontagemFeita;
    private readonly AreaReservadaService _areaReservada = new();
    private readonly HashSet<SlotApp> _saindo = new();

    private ConfigService _configService => _gerenciador.ConfigService;
    private ClimaService _clima => _gerenciador.Clima;
    private VolumeService _volume => _gerenciador.Volume;
    private WidgetClima? _widgetClima;
    private WidgetRelogio? _widgetRelogio;
    private WidgetVolume? _widgetVolume;
    private WidgetMidia? _widgetMidia;
    private WidgetDesempenho? _widgetDesempenho;
    private WidgetVelocidadeRede? _widgetVelocidadeRede;
    private WidgetTemporizador? _widgetTemporizador;
    private WidgetSistema? _widgetSistema;
    private WidgetClaude? _widgetClaude;
    private WidgetSubicones? _widgetSubicones;
    private readonly AmpliacaoController _ampliacao;

    private CaisConfig Config => _configService.Config;

    /// <summary>Monitor em que esta barra aparece.</summary>
    internal MonitorCais Monitor { get; private set; }

    internal DockWindow(GerenciadorDocks gerenciador, MonitorCais monitor)
    {
        _gerenciador = gerenciador;
        Monitor = monitor;
        InitializeComponent();

        _ampliacao = new AmpliacaoController(PainelApps);
        PainelApps.MouseMove += (_, e) => _ampliacao.MouseMoveu(e.GetPosition(PainelApps).X);
        PainelApps.MouseLeave += (_, _) => _ampliacao.MouseSaiu();
        // A barra acompanha o zoom: o conteúdo fica preso embaixo, o topo sobe e a barra se alarga.
        _ampliacao.ExpansaoMudou += (acima, lados) =>
        {
            Barra.Padding = new Thickness(10, 8 + acima, 10, 8);
            PainelApps.Margin = new Thickness(0, 0, lados, 0);
        };
        IniciarVisibilidade();
        IniciarArrastar();
        IniciarMenus();
        IniciarReordenar();

        SourceInitialized += AoInicializarFonte;
        Loaded += AoCarregar;
        SizeChanged += (_, _) => Reposicionar();
        DpiChanged += (_, _) => Reposicionar();
        Closed += AoFechar;
        SystemParameters.StaticPropertyChanged += AoMudarParametroDoSistema;
    }

    // ---------- janela: não pode roubar foco nem aparecer no Alt+Tab ----------

    private void AoInicializarFonte(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        var estilo = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        estilo |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(estilo));

        HwndSource.FromHwnd(_hwnd)?.AddHook(ProcessarMensagem);

        // A janela já nasce no monitor certo (o WPF ajusta o DPI ao chegar lá).
        NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, Monitor.Limites.Left + 40, Monitor.Limites.Top + 40, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    /// <summary>O monitor mudou de posição ou resolução.</summary>
    internal void AtualizarMonitor(MonitorCais monitor)
    {
        Monitor = monitor;
        Reposicionar();
    }

    /// <summary>Faz a próxima atualização refazer todos os slots (ex.: depois de mudar o tamanho).</summary>
    internal void ForcarRecriar() => _assinaturaEstrutura = "";

    private static IntPtr ProcessarMensagem(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool tratado)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            tratado = true;
            return new IntPtr(3); // MA_NOACTIVATE: clicar na dock não ativa a janela
        }
        return IntPtr.Zero;
    }

    private void AoCarregar(object sender, RoutedEventArgs e)
    {
        AplicarAparencia();
        CriarWidgets();
        var (fixados, abertos) = _gerenciador.EntradasAtuais();
        Atualizar(fixados, abertos);
        Reposicionar();
    }

    private void AoFechar(object? sender, EventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= AoMudarParametroDoSistema;
        _areaReservada.Liberar();
    }

    // ---------- widgets ----------

    private void CriarWidgets()
    {
        _widgetClima = new WidgetClima(_clima);
        _widgetRelogio = new WidgetRelogio();
        _widgetMidia = new WidgetMidia(_gerenciador.Midia);
        _widgetSistema = new WidgetSistema(_gerenciador.Sistema);
        _widgetClaude = new WidgetClaude(_gerenciador.ClaudeLimites);
        _widgetDesempenho = new WidgetDesempenho(_gerenciador.Desempenho);
        _widgetTemporizador = new WidgetTemporizador(_gerenciador.Temporizador);
        _widgetVelocidadeRede = new WidgetVelocidadeRede(_gerenciador.VelocidadeRede);
        _widgetVolume = new WidgetVolume(_volume);
        _widgetVolume.AbrirMixerSolicitado += () => MixerWindow.Alternar(_volume, AncoraDoVolume());
        _widgetVolume.ConfiguracoesSolicitadas += () => AbrirOpcoes();
        _widgetVolume.SairSolicitado += _gerenciador.Sair;

        _widgetClima.Chave = "clima";
        _widgetRelogio.Chave = "relogio";
        _widgetMidia.Chave = "midia";
        _widgetClaude.Chave = "claude";
        _widgetTemporizador.Chave = "temporizador";
        _widgetDesempenho.Chave = "desempenho";
        _widgetVelocidadeRede.Chave = "rede";
        _widgetSistema.Chave = "sistema";
        _widgetVolume.Chave = "volume";

        PainelWidgets.Margin = new Thickness(6, 0, 0, 0);
        PainelWidgets.Children.Add(_widgetClima);
        PainelWidgets.Children.Add(_widgetRelogio);
        PainelWidgets.Children.Add(_widgetMidia);
        PainelWidgets.Children.Add(_widgetClaude);
        PainelWidgets.Children.Add(_widgetTemporizador);
        PainelWidgets.Children.Add(_widgetDesempenho);
        PainelWidgets.Children.Add(_widgetVelocidadeRede);
        PainelWidgets.Children.Add(_widgetSistema);
        PainelWidgets.Children.Add(_widgetVolume);

        _widgetSubicones = new WidgetSubicones(() => _gerenciador.Subicones.Escolhidos(Config.Subicones));
        PainelWidgets.Children.Add(_widgetSubicones);

        AplicarAparencia();
    }

    private void AplicarTamanhoAosWidgets()
    {
        int tamanho = Tamanho;
        _widgetClima?.AplicarTamanho(tamanho);
        _widgetRelogio?.AplicarTamanho(tamanho);
        _widgetMidia?.AplicarTamanho(tamanho);
        _widgetSistema?.AplicarTamanho(tamanho);
        _widgetClaude?.AplicarTamanho(tamanho);
        _widgetDesempenho?.AplicarTamanho(tamanho);
        _widgetVelocidadeRede?.AplicarTamanho(tamanho);
        _widgetTemporizador?.AplicarTamanho(tamanho);
        _widgetVolume?.AplicarTamanho(tamanho);
        _widgetSubicones?.AplicarTamanho(tamanho);
    }

    /// <summary>Retângulo do widget de volume em pixels de tela (o mixer abre acima dele).</summary>
    private RECT? AncoraDoVolume()
    {
        if (_widgetVolume == null || !_widgetVolume.IsVisible) return null;
        var dpi = VisualTreeHelper.GetDpi(this);
        var topoEsquerdo = _widgetVolume.PointToScreen(new Point(0, 0));
        return new RECT
        {
            Left = (int)topoEsquerdo.X,
            Top = (int)topoEsquerdo.Y,
            Right = (int)(topoEsquerdo.X + _widgetVolume.ActualWidth * dpi.DpiScaleX),
            Bottom = (int)(topoEsquerdo.Y + _widgetVolume.ActualHeight * dpi.DpiScaleY)
        };
    }

    /// <summary>Aplica as opções de aparência da configuração (também chamada ao vivo pela janela de opções).</summary>
    public void AplicarAparencia()
    {
        AplicarOrdem();
        _ampliacao.EscalaMaxima = Config.EscalaAmpliacao;
        _ampliacao.AlcanceEmSlots = Config.AlcanceAmpliacao;
        _ampliacao.Amortecimento = Config.AmortecimentoAmpliacao;
        AplicarVisibilidade();
        _ampliacao.ExpansaoVertical = Config.ExpansaoVerticalBarra;
        _ampliacao.ExpansaoLateral = Config.ExpansaoLateralBarra;
        _ampliacao.Ativa = Config.Ampliacao;

        var estilo = EstilosDaBarra.Criar(Config.EstiloBarra, Config.OpacidadeBarra);
        Barra.Background = estilo.Fundo;
        Barra.BorderBrush = estilo.Borda;
        foreach (var capsula in PainelWidgets.Children.OfType<Capsula>())
        {
            capsula.Background = estilo.Capsula;
            capsula.BorderBrush = estilo.BordaCapsula;
        }
        Barra.CornerRadius = new CornerRadius(Config.RaioBarra);
        if (_widgetClima != null) _widgetClima.Visibility = Config.MostrarClima ? Visibility.Visible : Visibility.Collapsed;
        if (_widgetRelogio != null) _widgetRelogio.Visibility = Config.MostrarRelogio ? Visibility.Visible : Visibility.Collapsed;
        if (_widgetVolume != null) _widgetVolume.Visibility = Config.MostrarVolume ? Visibility.Visible : Visibility.Collapsed;
        foreach (var capsula in PainelWidgets.Children.OfType<Capsula>())
            capsula.EscalaUsuario = Math.Clamp(Config.EscalaWidgets, 0.8, 1.2);
        _widgetRelogio?.Configurar(Config.RelogioSegundos, Config.RelogioData, Config.Relogio24Horas);
        _widgetClima?.MostrarPrevisao(Config.ClimaPrevisao);
        _gerenciador.Midia.Definir(Config.MidiaSpotify, Config.MidiaNavegadores, Config.MidiaOutrosApps);
        _widgetMidia?.Mostrar(Config.MostrarMidia);
        _widgetSistema?.Mostrar(Config.MostrarSistema);
        _widgetClaude?.Mostrar(Config.MostrarClaude);
        _widgetDesempenho?.Mostrar(Config.MostrarDesempenho);
        _widgetVelocidadeRede?.Mostrar(Config.MostrarVelocidadeRede);
        _widgetTemporizador?.Mostrar(Config.MostrarTemporizador);
        _widgetSubicones?.Atualizar(Config.ModoSubicones, Config.MostrarSubicones);
        // O zoom reaplica a expansão no próximo quadro; aqui só volta ao repouso.
        Barra.Padding = new Thickness(10, 8, 10, 8);
        PainelApps.Margin = new Thickness(0);

        ReservarAlturaDaAmpliacao();
        AplicarAreaReservada();
    }

    /// <summary>Abre a janela de configurações (opcionalmente já em uma página).</summary>
    private void AbrirOpcoes(string? pagina = null) => _gerenciador.AbrirConfiguracoes(pagina);

    /// <summary>
    /// Com a ampliação ligada, reserva na janela o espaço em que a barra vai crescer, para a janela
    /// não mudar de tamanho a cada quadro da animação.
    /// </summary>
    private void ReservarAlturaDaAmpliacao()
    {
        if (!Config.Ampliacao)
        {
            Raiz.MinHeight = 0;
            Raiz.MinWidth = 0;
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            double alturaSlot = Tamanho + 22;
            double larguraSlot = SlotApp.LarguraSlot(Tamanho);
            double crescimento = _ampliacao.EscalaMaxima - 1;
            double extraVertical = crescimento * (alturaSlot - 6) * Math.Max(Config.ExpansaoVerticalBarra, 0);
            // Soma aproximada do que os ícones ao alcance do mouse ocupam a mais (curva de cosseno).
            double extraLateral = crescimento * larguraSlot * Math.Min(_ampliacao.AlcanceEmSlots, _slots.Count)
                                  * Math.Max(Config.ExpansaoLateralBarra, 0);

            double naturalAltura = Barra.Child is FrameworkElement conteudo ? conteudo.DesiredSize.Height : 0;
            double naturalLargura = Barra.Child is FrameworkElement c2 ? c2.DesiredSize.Width - PainelApps.Margin.Right : 0;
            // conteúdo + padding (8+8 / 10+10) + borda (2) + margem de baixo (8)
            Raiz.MinHeight = naturalAltura + 18 + 8 + extraVertical;
            Raiz.MinWidth = naturalLargura + 22 + extraLateral;
        });
    }

    /// <summary>
    /// Com "Substituir a barra de tarefas" e a Cais sempre visível, reserva a faixa da barra no rodapé do
    /// monitor para as janelas maximizadas pararem acima dela; nos outros casos devolve o espaço ao Windows.
    /// </summary>
    private void AplicarAreaReservada()
    {
        if (_hwnd == IntPtr.Zero) return;

        if (!(Config.ReservarEspaco && !Config.TemRegrasDeOcultar))
        {
            _areaReservada.Liberar();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Reposicionar);
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            double natural = Barra.Child is FrameworkElement conteudo ? conteudo.DesiredSize.Height : 0;
            // conteúdo + padding (8+8) + borda (2) + margem de baixo (8) + respiro (4)
            int alturaPx = (int)Math.Ceiling((natural + 18 + 8 + 4) * VisualTreeHelper.GetDpi(this).DpiScaleY);
            _areaReservada.Reservar(_hwnd, Monitor.Limites, alturaPx);
            Reposicionar();
        });
    }

    // ---------- posicionamento ----------

    private void AoMudarParametroDoSistema(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "WorkArea" or "PrimaryScreenHeight" or "PrimaryScreenWidth")
            Dispatcher.BeginInvoke(Reposicionar);
    }

    private double _escalaLargura = 1;
    private int _tamanho;

    /// <summary>Tamanho do ícone em uso nesta barra: o configurado, limitado pelo que cabe neste monitor.</summary>
    private int Tamanho => _tamanho > 0 ? _tamanho : Config.TamanhoIcone;

    /// <summary>
    /// O maior ícone aceitável neste monitor: cerca de 7% da altura útil (em pixels independentes de DPI),
    /// então um monitor 1080p vai até 76 e um 1440p ou 4K até o máximo de 96.
    /// </summary>
    private int TetoDoMonitor(double escalaDpi)
    {
        double alturaDip = Monitor.Altura / escalaDpi;
        return Math.Clamp((int)Math.Round(alturaDip * 0.07 / 4) * 4, 40, 96);
    }

    /// <summary>
    /// Escolhe o tamanho do ícone: o configurado, sem passar do teto do monitor e reduzindo de 4 em 4 até os
    /// ícones e os widgets caberem na largura. Devolve true se mudou (os slots precisam ser refeitos).
    /// </summary>
    private bool AjustarTamanhoAoMonitor(int larguraDoMonitorPx, double escalaDpi)
    {
        int alvo = Math.Min(Config.TamanhoIcone, TetoDoMonitor(escalaDpi));

        // Largura que sobra para os ícones: o monitor menos a folga da janela, os widgets e o enchimento da barra.
        double disponivel = larguraDoMonitorPx / escalaDpi - 2 * Raiz.Margin.Left - 16
                            - PainelWidgets.DesiredSize.Width - Barra.Padding.Left - Barra.Padding.Right - 2;
        int slots = Math.Max(_slots.Count, 1);
        while (alvo > 40 && slots * SlotApp.LarguraSlot(alvo) + 24 > disponivel)
            alvo -= 4;

        if (alvo == Tamanho) return false;
        _tamanho = alvo;
        _assinaturaEstrutura = "";
        AplicarTamanhoAosWidgets();
        return true;
    }

    /// <summary>Os widgets mudam de largura sozinhos (música aparece, relógio...): reconfere a escala de tempos em tempos.</summary>
    private void ConferirEscala()
    {
        if (!IsLoaded || _hwnd == IntPtr.Zero) return;
        var area = Config.OcultarBarraTarefas || Config.ReservarEspaco ? Monitor.Limites : Monitor.AreaDeTrabalho;
        var dpi = VisualTreeHelper.GetDpi(this);
        int largura = area.Right - area.Left;
        if (AjustarTamanhoAoMonitor(largura, dpi.DpiScaleX)) return; // os slots são refeitos no próximo ciclo
        if (AjustarEscalaAoMonitor(largura, dpi.DpiScaleX))
            Reposicionar();
    }

    /// <summary>
    /// Se a barra ficaria mais larga que o monitor (ícones demais ou tamanho grande), encolhe tudo para caber
    /// em vez de vazar para o monitor do lado. Devolve true se a escala mudou.
    /// </summary>
    private bool AjustarEscalaAoMonitor(int larguraDoMonitorPx, double escalaDpi)
    {
        // Largura natural, sem escala e sem a folga do zoom (o zoom só empurra a margem do painel de apps).
        double natural = PainelApps.DesiredSize.Width - PainelApps.Margin.Right + PainelWidgets.DesiredSize.Width
                         + Barra.Padding.Left + Barra.Padding.Right + Barra.BorderThickness.Left + Barra.BorderThickness.Right;
        if (natural <= 0) return false;

        // A janela tem 56 de folga de cada lado (área do zoom) e a barra um respiro de 8.
        double disponivel = larguraDoMonitorPx / escalaDpi - 2 * Raiz.Margin.Left - 16;
        double escala = Math.Clamp(disponivel / natural, 0.3, 1);
        if (Math.Abs(escala - _escalaLargura) < 0.002) return false;

        _escalaLargura = escala;
        Barra.LayoutTransform = escala >= 0.999 ? Transform.Identity : new ScaleTransform(escala, escala);
        // O Window não encolhe sozinho depois de crescer: reinicia o ajuste ao conteúdo.
        SizeToContent = SizeToContent.Manual;
        SizeToContent = SizeToContent.WidthAndHeight;
        return true;
    }

    /// <summary>Centraliza embaixo no monitor desta barra, colada na parte de baixo da área disponível.</summary>
    private void Reposicionar()
    {
        if (!IsLoaded || ActualWidth <= 0 || _hwnd == IntPtr.Zero)
            return;

        // Pega os números atuais do monitor (a resolução e a área de trabalho podem ter mudado).
        var atual = MonitoresService.Listar().FirstOrDefault(m => m.Nome.Equals(Monitor.Nome, StringComparison.OrdinalIgnoreCase));
        if (atual != null) Monitor = atual;

        // Sem a barra do Windows (ou com o espaço reservado por nós), a referência é o monitor inteiro.
        var area = Config.OcultarBarraTarefas || Config.ReservarEspaco ? Monitor.Limites : Monitor.AreaDeTrabalho;

        var dpi = VisualTreeHelper.GetDpi(this);
        if (AjustarEscalaAoMonitor(area.Right - area.Left, dpi.DpiScaleX))
        {
            UpdateLayout(); // aplica o novo tamanho já, para posicionar com a largura final
            Dispatcher.BeginInvoke(Reposicionar, DispatcherPriority.Loaded);
        }
        int largura = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        int altura = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
        NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, (area.Left + area.Right) / 2 - largura / 2, area.Bottom - altura, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    // ---------- ciclo de atualização (a cada ~500 ms) ----------

    private static Color CorDeDestaque()
    {
        var c = SystemParameters.WindowGlassColor;
        return Color.FromRgb(c.R, c.G, c.B);
    }

    /// <summary>Recebe a lista de apps montada pelo gerenciador e atualiza esta barra.</summary>
    internal void Atualizar(List<EntradaDock> fixados, List<EntradaDock> abertos)
    {
        try
        {
            AtualizarTelaCheia();
            ConferirEscala();
            if (_emTelaCheia)
                return; // escondida: não gasta tempo reconstruindo

            _fixados = fixados;
            _abertos = abertos;
            AvaliarVisibilidade();

            var assinatura = string.Join('|', _fixados.Concat(_abertos).Select(e => e.Chave)) + "#" + Tamanho;
            if (assinatura != _assinaturaEstrutura)
            {
                _assinaturaEstrutura = assinatura;
                SincronizarSlots();
            }
            else
            {
                // Mesma estrutura: só atualiza referências e indicadores.
                foreach (var entrada in _fixados.Concat(_abertos))
                {
                    if (_slots.TryGetValue(entrada.Chave, out var slot))
                        slot.AtribuirEntrada(entrada);
                }
            }

            // Só reafirma o Topmost se ele foi perdido (a barra de tarefas às vezes toma a frente).
            // Chamar SetWindowPos a cada ciclo forçaria repintura da janela em camadas.
            var exEstilo = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            if ((exEstilo & NativeMethods.WS_EX_TOPMOST) == 0)
            {
                NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha no ciclo de atualização", ex);
        }
    }

    private void AtualizarTelaCheia()
    {
        bool cheia = Config.OcultarEmTelaCheia && TelaCheiaService.EmTelaCheia(NativeMethods.GetForegroundWindow(), _hwnd,
            NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST));
        if (cheia == _emTelaCheia) return;

        _emTelaCheia = cheia;
        Visibility = cheia ? Visibility.Hidden : Visibility.Visible;
    }

    // ---------- construção da UI ----------

    /// <summary>
    /// Atualiza os filhos do painel quando a lista de apps (ou o tamanho) muda. Quem chega cresce no lugar
    /// e quem sai encolhe antes de ser removido; os demais deslizam para fechar ou abrir o espaço.
    /// </summary>
    private void SincronizarSlots()
    {
        var destaque = CorDeDestaque();
        int tamanho = Tamanho;
        var desejados = new List<UIElement>();
        var chavesVivas = new HashSet<string>();
        var novos = new List<SlotApp>();

        void Adicionar(EntradaDock entrada)
        {
            chavesVivas.Add(entrada.Chave);
            if (!_slots.TryGetValue(entrada.Chave, out var slot))
            {
                slot = new SlotApp(entrada);
                slot.MouseLeftButtonUp += AoClicarSlot;
                slot.MouseUp += AoSoltarBotaoSlot;
                slot.PreviewMouseLeftButtonDown += AoPressionarSlot;
                slot.PreviewMouseMove += AoMoverSlot;
                PrepararMenuDoSlot(slot);
                _slots[entrada.Chave] = slot;
                novos.Add(slot);
            }

            var caminhoIcone = entrada.CaminhoIcone ?? entrada.AlvoParaAbrir;
            var icone = caminhoIcone != null ? IconeService.Obter(caminhoIcone) : null;
            // O ícone do manifesto pode falhar: cai para o do .exe.
            if (icone == null && entrada.Exe != null && entrada.Exe != caminhoIcone)
                icone = IconeService.Obter(entrada.Exe);
            slot.Atualizar(entrada, tamanho, icone, destaque);
            desejados.Add(slot);
        }

        AplicarTamanhoAosWidgets();

        foreach (var entrada in _fixados)
            Adicionar(entrada);

        // Separador fino entre fixados e abertos não fixados.
        if (_fixados.Count > 0 && _abertos.Count > 0)
        {
            double altura = tamanho * 0.8;
            _separador.Height = altura;
            _separador.Margin = new Thickness(6, 6 + (tamanho + 12 - altura) / 2, 6, 0);
            desejados.Add(_separador);
        }

        foreach (var entrada in _abertos)
            Adicionar(entrada);

        // Quem saiu continua no painel só até terminar de encolher, na posição onde estava.
        var saindo = _slots.Where(par => !chavesVivas.Contains(par.Key)).ToList();
        foreach (var (chave, slot) in saindo)
        {
            _slots.Remove(chave);
            if (!Config.AnimarEntradaSaida)
            {
                PainelApps.Children.Remove(slot);
                continue;
            }
            int indiceAntigo = PainelApps.Children.IndexOf(slot);
            int posicao = 0;
            for (int i = indiceAntigo - 1; i >= 0; i--)
            {
                int existente = desejados.IndexOf(PainelApps.Children[i]);
                if (existente >= 0) { posicao = existente + 1; break; }
            }
            // Vários saindo juntos mantêm a ordem relativa.
            while (posicao < desejados.Count && desejados[posicao] is SlotApp s2 && _saindo.Contains(s2)) posicao++;
            desejados.Insert(Math.Min(posicao, desejados.Count), slot);
            _saindo.Add(slot);
            var alvo = slot;
            slot.AnimarSaida(() =>
            {
                _saindo.Remove(alvo);
                PainelApps.Children.Remove(alvo);
            });
        }

        // Quem ainda está encolhendo de uma sincronização anterior continua no lugar.
        foreach (var slot in _saindo.Where(x => !desejados.Contains(x)))
        {
            int indiceAntigo = PainelApps.Children.IndexOf(slot);
            desejados.Insert(Math.Min(Math.Max(indiceAntigo, 0), desejados.Count), slot);
        }

        // Só mexe nos filhos se a sequência mudou.
        bool igual = PainelApps.Children.Count == desejados.Count;
        for (int i = 0; igual && i < desejados.Count; i++)
            igual = ReferenceEquals(PainelApps.Children[i], desejados[i]);
        if (!igual)
        {
            PainelApps.Children.Clear();
            foreach (var elemento in desejados)
                PainelApps.Children.Add(elemento);
        }

        // A primeira montagem (ao abrir a Cais) aparece de uma vez; depois, cada novo item anima.
        if (_primeiraMontagemFeita && Config.AnimarEntradaSaida)
        {
            foreach (var slot in novos)
                slot.AnimarEntrada();
        }
        _primeiraMontagemFeita = true;
        ReservarAlturaDaAmpliacao();
        AplicarAreaReservada();
    }

    // ---------- cliques ----------

    private void AoClicarSlot(object sender, MouseButtonEventArgs e)
    {
        if (sender is not SlotApp slot) return;
        _slotPressionado = null;
        bool novaInstancia = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        Acionar(slot, novaInstancia);
        e.Handled = true;
    }

    private void AoSoltarBotaoSlot(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && sender is SlotApp slot)
        {
            Acionar(slot, novaInstancia: true);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Clique em um item: abre se não estiver aberto (ou se pediu nova instância);
    /// senão traz pra frente, minimiza ou alterna entre as janelas.
    /// </summary>
    private void Acionar(SlotApp slot, bool novaInstancia)
    {
        var entrada = slot.Entrada;
        if (novaInstancia || !entrada.Aberto)
        {
            Abrir(slot);
            return;
        }

        AtivadorJanelas.AlternarOuMinimizar(entrada.Janelas);
    }

    private void Abrir(SlotApp slot)
    {
        var alvo = slot.Entrada.AlvoParaAbrir;
        if (alvo == null) return;

        try
        {
            Process.Start(new ProcessStartInfo(alvo) { UseShellExecute = true });
            slot.Pular();
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao abrir '{alvo}'", ex);
        }
    }
}

