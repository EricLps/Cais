using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Cais.Models;
using Cais.Native;
using Cais.Services;
using Cais.Widgets;

namespace Cais;

public partial class DockWindow : Window
{
    private readonly ConfigService _configService = ConfigService.Carregar();
    private readonly EntradasService _entradasService = new();
    private readonly Dictionary<string, SlotApp> _slots = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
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

    private ClimaService? _clima;
    private VolumeService? _volume;
    private WidgetClima? _widgetClima;
    private WidgetRelogio? _widgetRelogio;
    private WidgetVolume? _widgetVolume;
    private readonly AmpliacaoController _ampliacao;

    private CaisConfig Config => _configService.Config;

    public DockWindow()
    {
        InitializeComponent();

        _ampliacao = new AmpliacaoController(PainelApps);
        PainelApps.MouseMove += (_, e) => _ampliacao.MouseMoveu(e.GetPosition(PainelApps).X);
        PainelApps.MouseLeave += (_, _) => _ampliacao.MouseSaiu();
        IniciarArrastar();
        IniciarMenus();

        SourceInitialized += AoInicializarFonte;
        Loaded += AoCarregar;
        SizeChanged += (_, _) => Reposicionar();
        DpiChanged += (_, _) => Reposicionar();
        Closed += AoFechar;
        SystemParameters.StaticPropertyChanged += AoMudarParametroDoSistema;
        _timer.Tick += (_, _) => Atualizar();
    }

    // ---------- janela: não pode roubar foco nem aparecer no Alt+Tab ----------

    private void AoInicializarFonte(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        var estilo = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        estilo |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(estilo));

        HwndSource.FromHwnd(_hwnd)?.AddHook(ProcessarMensagem);
    }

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
        _ampliacao.Ativa = Config.Ampliacao;
        if (Config.OcultarBarraTarefas)
            BarraTarefaService.OcultarAutomaticamente(true);
        CriarWidgets();
        Atualizar();
        Reposicionar();
        _timer.Start();
    }

    private void AoFechar(object? sender, EventArgs e)
    {
        _timer.Stop();
        SystemParameters.StaticPropertyChanged -= AoMudarParametroDoSistema;
        BarraTarefaService.Restaurar();
        _clima?.Dispose();
        _volume?.Dispose();
    }

    // ---------- widgets ----------

    private void CriarWidgets()
    {
        _clima = new ClimaService(Config.Cidade);
        _volume = new VolumeService(Dispatcher);

        _widgetClima = new WidgetClima(_clima);
        _widgetRelogio = new WidgetRelogio();
        _widgetVolume = new WidgetVolume(_volume);
        _widgetVolume.AbrirMixerSolicitado += async () => await AbrirEarTrumpetAsync();
        _widgetVolume.ConfigurarAtalhoSolicitado += ConfigurarAtalhoEarTrumpet;

        PainelWidgets.Margin = new Thickness(6, 0, 0, 0);
        PainelWidgets.Children.Add(_widgetClima);
        PainelWidgets.Children.Add(_widgetRelogio);
        PainelWidgets.Children.Add(_widgetVolume);

        _clima.Iniciar();
    }

    private void AplicarTamanhoAosWidgets()
    {
        int tamanho = Config.TamanhoIcone;
        _widgetClima?.AplicarTamanho(tamanho);
        _widgetRelogio?.AplicarTamanho(tamanho);
        _widgetVolume?.AplicarTamanho(tamanho);
    }

    /// <summary>Retângulo do widget de volume em pixels de tela (o flyout abre acima dele).</summary>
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

    private async Task AbrirEarTrumpetAsync()
    {
        try
        {
            var resultado = await EarTrumpetService.AbrirAsync(Config, AncoraDoVolume());
            switch (resultado)
            {
                case ResultadoEarTrumpet.RodandoSemAtalho:
                    MessageBox.Show(
                        "O EarTrumpet está rodando, mas a Cais não encontrou o ícone dele na bandeja do Windows.\n\n" +
                        "Verifique se o ícone está habilitado em Configurações > Personalização > Barra de tarefas > " +
                        "Outros ícones da bandeja do sistema. Como alternativa, defina um atalho em " +
                        "EarTrumpet > Configurações > \"Atalho do flyout\" e informe o mesmo atalho em clique direito no " +
                        "volume > \"Configurar atalho do EarTrumpet…\".",
                        "Cais — EarTrumpet", MessageBoxButton.OK, MessageBoxImage.Information);
                    break;

                case ResultadoEarTrumpet.NaoInstalado:
                    var resposta = MessageBox.Show(
                        "O EarTrumpet não foi encontrado neste computador.\n\n" +
                        $"Instalar agora com o winget?\n(winget install -e --id {EarTrumpetService.IdWinget})\n\n" +
                        "Enquanto isso, o mixer de volume do Windows será aberto.",
                        "Cais — EarTrumpet", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (resposta == MessageBoxResult.Yes)
                        EarTrumpetService.InstalarComWinget();
                    EarTrumpetService.AbrirMixerDoWindows();
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao abrir o EarTrumpet", ex);
        }
    }

    private void ConfigurarAtalhoEarTrumpet()
    {
        var atual = Config.AtalhoEarTrumpet;
        var novo = DialogoTexto.Pedir("Atalho do EarTrumpet",
            "Informe o atalho que você configurou no EarTrumpet para abrir o flyout (ex.: Ctrl+Alt+E). " +
            "Deixe vazio para desativar.", atual);
        if (novo == null) return;

        if (novo.Length > 0 && !AtalhoTeclado.TentarAnalisar(novo, out _, out _))
        {
            MessageBox.Show("Atalho inválido. Use o formato Ctrl+Alt+E (modificadores: Ctrl, Alt, Shift, Win).",
                "Cais", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Config.AtalhoEarTrumpet = novo;
        _configService.Salvar();
    }

    // ---------- posicionamento ----------

    private void AoMudarParametroDoSistema(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "WorkArea" or "PrimaryScreenHeight" or "PrimaryScreenWidth")
            Dispatcher.BeginInvoke(Reposicionar);
    }

    /// <summary>Centraliza embaixo, colada na parte de baixo da área de trabalho.</summary>
    private void Reposicionar()
    {
        if (!IsLoaded || ActualWidth <= 0)
            return;

        if (!NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETWORKAREA, 0, out var area, 0))
            return;

        var dpi = VisualTreeHelper.GetDpi(this);
        Left = ((area.Left + area.Right) / 2.0) / dpi.DpiScaleX - ActualWidth / 2;
        Top = area.Bottom / dpi.DpiScaleY - ActualHeight;
    }

    // ---------- ciclo de atualização (a cada ~500 ms) ----------

    private static Color CorDeDestaque()
    {
        var c = SystemParameters.WindowGlassColor;
        return Color.FromRgb(c.R, c.G, c.B);
    }

    private void Atualizar()
    {
        try
        {
            AtualizarTelaCheia();
            if (_emTelaCheia)
                return; // escondida: não gasta tempo reconstruindo

            (_fixados, _abertos) = _entradasService.Construir(Config);

            var assinatura = string.Join('|', _fixados.Concat(_abertos).Select(e => e.Chave)) + "#" + Config.TamanhoIcone;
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
        bool cheia = TelaCheiaService.EmTelaCheia(NativeMethods.GetForegroundWindow(), _hwnd);
        if (cheia == _emTelaCheia) return;

        _emTelaCheia = cheia;
        Visibility = cheia ? Visibility.Hidden : Visibility.Visible;
    }

    // ---------- construção da UI ----------

    /// <summary>Refaz os filhos do painel quando a lista de apps (ou o tamanho) muda.</summary>
    private void SincronizarSlots()
    {
        var destaque = CorDeDestaque();
        int tamanho = Config.TamanhoIcone;
        var chavesVivas = new HashSet<string>();

        PainelApps.Children.Clear();
        AplicarTamanhoAosWidgets();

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
            }

            var caminhoIcone = entrada.CaminhoIcone ?? entrada.AlvoParaAbrir;
            var icone = caminhoIcone != null ? IconeService.Obter(caminhoIcone) : null;
            slot.Atualizar(entrada, tamanho, icone, destaque);
            PainelApps.Children.Add(slot);
        }

        foreach (var entrada in _fixados)
            Adicionar(entrada);

        // Separador fino entre fixados e abertos não fixados.
        if (_fixados.Count > 0 && _abertos.Count > 0)
        {
            double altura = tamanho * 0.8;
            _separador.Height = altura;
            _separador.Margin = new Thickness(6, 6 + (tamanho + 12 - altura) / 2, 6, 0);
            PainelApps.Children.Add(_separador);
        }

        foreach (var entrada in _abertos)
            Adicionar(entrada);

        foreach (var chave in _slots.Keys.Where(k => !chavesVivas.Contains(k)).ToList())
            _slots.Remove(chave);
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
