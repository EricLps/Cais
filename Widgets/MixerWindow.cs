using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Cais.Native;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>
/// Mixer de volume da Cais: aparece acima do widget de volume, no estilo da barra, com a saída atual,
/// o volume master e um slider por app. Fecha ao clicar fora, ao apertar Esc ou ao clicar no widget de novo.
/// </summary>
internal sealed class MixerWindow : Window
{
    private static MixerWindow? _aberta;
    /// <summary>O mixer está aberto (a barra não deve se esconder por baixo dele).</summary>
    public static bool Aberto => _aberta != null;

    /// <summary>O mixer está aberto neste monitor (cada barra só reage ao mixer que abriu).</summary>
    public static bool AbertoNoMonitor(IntPtr monitor)
    {
        if (_aberta == null) return false;
        var alca = new System.Windows.Interop.WindowInteropHelper(_aberta).Handle;
        return alca != IntPtr.Zero && NativeMethods.MonitorFromWindow(alca, NativeMethods.MONITOR_DEFAULTTONEAREST) == monitor;
    }

    private static DateTime _fechadaEm = DateTime.MinValue;

    private readonly VolumeService _volume;
    private readonly RECT _ancora;
    private readonly TextBlock _nomeDispositivo = new();
    private readonly Slider _mestre = new();
    private readonly TextBlock _valorMestre = Texto(16, FontWeights.SemiBold);
    private readonly ContentControl _iconeMestre = new();
    private readonly StackPanel _listaApps = new();
    private readonly Border _raiz = new();
    private readonly TranslateTransform _entrada = new(0, 10);
    private bool _atualizando;
    private bool _menuAberto;
    private string _dispositivoExibido = "";

    private MixerWindow(VolumeService volume, RECT ancora)
    {
        _volume = volume;
        _ancora = ancora;

        Title = "Cais — Mixer de volume";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Opacity = 0; // fica invisível até ser posicionada: sem "salto"
        TextElement.SetFontFamily(this, Capsula.Fonte);
        TextElement.SetForeground(this, Capsula.TextoPrincipal);

        ConstruirInterface();

        SourceInitialized += AoInicializarFonte;
        Loaded += AoCarregar;
        Deactivated += (_, _) =>
        {
            if (!_menuAberto) Dispatcher.BeginInvoke(Close);
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Closed += AoFechar;
        _cliqueFora = new CliqueForaService(() => { if (!_menuAberto) Close(); });
        Closed += (_, _) => _cliqueFora.Dispose();
        _volume.Mudou += AoMudarVolume;
    }

    /// <summary>Abre o mixer acima do widget, ou fecha se já estiver aberto.</summary>
    private readonly CliqueForaService _cliqueFora;

    public static void Alternar(VolumeService volume, RECT? ancora)
    {
        if (_aberta != null)
        {
            _aberta.Close();
            return;
        }
        // O clique no widget tira o foco do mixer (que já fecha sozinho): não reabrir no mesmo clique.
        if ((DateTime.UtcNow - _fechadaEm).TotalMilliseconds < 250) return;
        if (ancora is not RECT posicao || !volume.Disponivel) return;

        _aberta = new MixerWindow(volume, posicao);
        _aberta.Show();
    }

    // ---------- interface ----------

    private static TextBlock Texto(double tamanho, FontWeight? peso = null, Brush? cor = null) => new()
    {
        FontSize = tamanho,
        FontWeight = peso ?? FontWeights.Normal,
        Foreground = cor ?? Capsula.TextoPrincipal,
        FontFamily = Capsula.Fonte
    };

    private static Style EstiloSlider => (Style)Application.Current.FindResource("SliderCais");

    private void ConstruirInterface()
    {
        _raiz.Width = 360;
        _raiz.CornerRadius = new CornerRadius(20);
        _raiz.Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x18, 0x1A, 0x1F));
        _raiz.BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255));
        _raiz.BorderThickness = new Thickness(1);
        _raiz.Padding = new Thickness(18, 14, 18, 16);
        _raiz.RenderTransform = _entrada;

        var coluna = new StackPanel();

        // ---- saída de áudio atual (clique para trocar) ----
        _nomeDispositivo.FontSize = 13;
        _nomeDispositivo.Foreground = Capsula.TextoApagado;
        _nomeDispositivo.TextTrimming = TextTrimming.CharacterEllipsis;
        var seta = Texto(12, cor: Capsula.TextoApagado);
        seta.Text = "⌄";
        seta.Margin = new Thickness(8, 0, 0, 2);
        DockPanel.SetDock(seta, Dock.Right);
        var cabecalho = new DockPanel { LastChildFill = true, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        cabecalho.Children.Add(seta);
        cabecalho.Children.Add(_nomeDispositivo);
        cabecalho.ToolTip = "Trocar a saída de áudio";
        cabecalho.MouseLeftButtonUp += (_, _) => AbrirMenuDeSaidas(cabecalho);
        coluna.Children.Add(cabecalho);

        // ---- volume master ----
        _mestre.Style = EstiloSlider;
        _mestre.ValueChanged += AoMudarMestre;
        _mestre.MouseWheel += (_, e) => { _mestre.Value += e.Delta / 120.0 * 2; e.Handled = true; };
        _valorMestre.TextAlignment = TextAlignment.Right;
        _valorMestre.VerticalAlignment = VerticalAlignment.Center;
        _iconeMestre.Cursor = Cursors.Hand;
        _iconeMestre.Background = Brushes.Transparent;
        _iconeMestre.MouseLeftButtonUp += (_, _) => _volume.AlternarMudo();
        _iconeMestre.ToolTip = "Silenciar / reativar";

        coluna.Children.Add(Linha(_iconeMestre, _mestre, _valorMestre, new Thickness(0, 10, 0, 0)));

        coluna.Children.Add(new Border
        {
            Height = 1, Margin = new Thickness(0, 14, 0, 6), Background = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255))
        });

        // ---- um slider por app ----
        coluna.Children.Add(new ScrollViewer
        {
            MaxHeight = 360,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = _listaApps
        });

        _raiz.Child = coluna;
        Content = _raiz;
    }

    /// <summary>Linha padrão: ícone (36) | conteúdo (*) | valor (44).</summary>
    private static Grid Linha(FrameworkElement icone, FrameworkElement centro, FrameworkElement valor, Thickness margem)
    {
        var grade = new Grid { Margin = margem };
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        icone.VerticalAlignment = VerticalAlignment.Center;
        centro.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(centro, 1);
        Grid.SetColumn(valor, 2);
        grade.Children.Add(icone);
        grade.Children.Add(centro);
        grade.Children.Add(valor);
        return grade;
    }

    private void ConstruirApps()
    {
        _listaApps.Children.Clear();
        var apps = _volume.ListarApps();

        if (apps.Count == 0)
        {
            var vazio = Texto(13, cor: Capsula.TextoApagado);
            vazio.Text = "Nenhum app usando áudio";
            vazio.Margin = new Thickness(0, 10, 0, 4);
            _listaApps.Children.Add(vazio);
            return;
        }

        foreach (var app in apps)
            _listaApps.Children.Add(CriarLinhaDoApp(app));
    }

    private static FrameworkElement CriarLinhaDoApp(AppAudio app)
    {
        bool mudo = app.Mudo;

        var imagem = new Image { Width = 26, Height = 26, HorizontalAlignment = HorizontalAlignment.Left };
        RenderOptions.SetBitmapScalingMode(imagem, BitmapScalingMode.HighQuality);
        if (app.Exe != null) imagem.Source = IconeService.Obter(app.Exe);
        var botaoIcone = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = imagem, ToolTip = app.Nome };

        var nome = Texto(11.5, cor: Capsula.TextoApagado);
        nome.Text = app.Nome;
        nome.TextTrimming = TextTrimming.CharacterEllipsis;
        var slider = new Slider { Style = EstiloSlider, Value = Math.Round(app.Nivel * 100) };
        var centro = new StackPanel();
        centro.Children.Add(nome);
        centro.Children.Add(slider);

        var valor = Texto(15);
        valor.TextAlignment = TextAlignment.Right;
        valor.VerticalAlignment = VerticalAlignment.Center;
        valor.Text = ((int)Math.Round(app.Nivel * 100)).ToString();

        void Aplicar() => centro.Opacity = valor.Opacity = imagem.Opacity = mudo ? 0.4 : 1;
        Aplicar();

        slider.ValueChanged += (_, e) =>
        {
            valor.Text = ((int)Math.Round(e.NewValue)).ToString();
            app.DefinirNivel((float)(e.NewValue / 100.0));
            if (mudo)
            {
                mudo = false;
                app.DefinirMudo(false);
                Aplicar();
            }
        };
        slider.MouseWheel += (_, e) => { slider.Value += e.Delta / 120.0 * 2; e.Handled = true; };
        botaoIcone.MouseLeftButtonUp += (_, _) =>
        {
            mudo = !mudo;
            app.DefinirMudo(mudo);
            Aplicar();
        };

        return Linha(botaoIcone, centro, valor, new Thickness(0, 8, 0, 0));
    }

    // ---------- estado ----------

    private void AtualizarMestre()
    {
        _atualizando = true;
        _mestre.Value = Math.Round(_volume.Nivel * 100);
        _valorMestre.Text = _volume.Mudo ? "Mudo" : ((int)Math.Round(_volume.Nivel * 100)).ToString();
        _valorMestre.FontSize = _volume.Mudo ? 13 : 16;
        _iconeMestre.Content = IconesVolume.Criar(_volume.Nivel, _volume.Mudo, 24);
        _atualizando = false;
    }

    private void AoMudarVolume()
    {
        AtualizarMestre();

        // Trocou a saída de áudio: os apps listados pertencem ao dispositivo anterior.
        if (_volume.NomeDispositivo != _dispositivoExibido)
        {
            _dispositivoExibido = _volume.NomeDispositivo;
            _nomeDispositivo.Text = _dispositivoExibido;
            ConstruirApps();
        }
    }

    private void AoMudarMestre(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_atualizando) return;
        if (_volume.Mudo && e.NewValue > 0) _volume.DefinirMudo(false);
        _volume.DefinirNivel((float)(e.NewValue / 100.0));
        _valorMestre.Text = ((int)Math.Round(e.NewValue)).ToString();
    }

    private void AbrirMenuDeSaidas(FrameworkElement alvo)
    {
        var menu = new ContextMenu { PlacementTarget = alvo, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        MenuVolume.PreencherDispositivos(menu.Items, _volume);
        menu.Opened += (_, _) => _menuAberto = true;
        menu.Closed += (_, _) =>
        {
            _menuAberto = false;
            if (!IsActive) AtivadorJanelas.Ativar(new WindowInteropHelper(this).Handle);
        };
        menu.IsOpen = true;
    }

    // ---------- janela ----------

    private void AoInicializarFonte(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var estilo = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(estilo | NativeMethods.WS_EX_TOOLWINDOW));
    }

    private void AoCarregar(object sender, RoutedEventArgs e)
    {
        _dispositivoExibido = _volume.NomeDispositivo;
        _nomeDispositivo.Text = _dispositivoExibido;
        AtualizarMestre();
        ConstruirApps();
        UpdateLayout();

        PosicionarAcimaDoWidget();
        AtivadorJanelas.Ativar(new WindowInteropHelper(this).Handle);

        // Só depois de posicionada ela aparece, com um fade e uma subida curta.
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        _entrada.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    private void PosicionarAcimaDoWidget()
    {
        // A área de trabalho é a do monitor onde o widget está (a barra pode estar em outro monitor).
        var monitor = MonitoresService.DoPonto((_ancora.Left + _ancora.Right) / 2, _ancora.Top);
        if (monitor == null) return;
        var area = monitor.AreaDeTrabalho;

        var dpi = VisualTreeHelper.GetDpi(this);
        int largura = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        int altura = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
        const int folga = 12;

        int x = (_ancora.Left + _ancora.Right) / 2 - largura / 2;
        x = Math.Clamp(x, area.Left + folga, Math.Max(area.Left + folga, area.Right - largura - folga));
        int y = Math.Max(area.Top + folga, _ancora.Top - altura - folga);

        NativeMethods.SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, x, y, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    private void AoFechar(object? sender, EventArgs e)
    {
        _volume.Mudou -= AoMudarVolume;
        _aberta = null;
        _fechadaEm = DateTime.UtcNow;
        MemoriaService.Agendar();
    }
}
