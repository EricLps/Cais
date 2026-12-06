using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;
using Cais.Widgets;

namespace Cais.Opcoes;

/// <summary>
/// Janela de configurações: menu lateral com as páginas (Aparência, Zoom, Widgets, Geral, Ilha, Sobre)
/// e a página escolhida ao lado. Cada mudança é aplicada na hora e salva ao soltar o controle.
/// </summary>
internal sealed class JanelaConfiguracoes : Window
{
    private static JanelaConfiguracoes? _aberta;

    private sealed record Pagina(string Glifo, string Nome, Action<Construtor> Montar);

    private static readonly Pagina[] Todas =
    {
        new("", "Aparência", Paginas.Aparencia),
        new("", "Zoom", Paginas.Zoom),
        new("", "Exibição", Paginas.Exibicao),
        new("", "Widgets", Paginas.Widgets),
        new("", "Subícones", Paginas.Subicones),
        new("", "Geral", Paginas.Geral),
        new("", "Ilha", Paginas.Ilha),
        new("", "Sobre", Paginas.Sobre),
    };

    private readonly ContextoConfiguracoes _contexto;
    private readonly StackPanel _menu = new();
    private readonly ScrollViewer _rolagem = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly List<Border> _itensDoMenu = new();
    private int _atual;

    private JanelaConfiguracoes(ContextoConfiguracoes contexto, string? paginaInicial)
    {
        _contexto = contexto;

        Title = "Cais — Configurações";
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Cais.ico"));
        Width = 820;
        Height = 620;
        MinWidth = 660;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1D, 0x22));
        FontFamily = Capsula.Fonte;
        Foreground = Capsula.TextoPrincipal;

        var grade = new Grid();
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lateral = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x15, 0x17, 0x1B)),
            Padding = new Thickness(12, 18, 12, 12),
            Child = _menu
        };
        grade.Children.Add(lateral);
        Grid.SetColumn(_rolagem, 1);
        grade.Children.Add(_rolagem);
        Content = grade;

        _menu.Children.Add(new TextBlock
        {
            Text = "Cais",
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(10, 0, 0, 16)
        });
        for (int i = 0; i < Todas.Length; i++)
        {
            var item = CriarItemDoMenu(Todas[i], i);
            _itensDoMenu.Add(item);
            _menu.Children.Add(item);
        }

        int inicial = Array.FindIndex(Todas, p => p.Nome.Equals(paginaInicial, StringComparison.OrdinalIgnoreCase));
        Ir(inicial < 0 ? 0 : inicial);

        Closed += (_, _) =>
        {
            _contexto.Salvar();
            _aberta = null;
        };
    }

    public static void Abrir(ContextoConfiguracoes contexto, string? pagina = null)
    {
        if (_aberta != null)
        {
            if (_aberta.WindowState == WindowState.Minimized) _aberta.WindowState = WindowState.Normal;
            _aberta.Activate();
            return;
        }
        _aberta = new JanelaConfiguracoes(contexto, pagina);
        _aberta.Show();
        // A dock não é ativável, então o Windows não deixa a janela nova tomar o foco sozinho
        // (ela ficaria só piscando na barra de tarefas): força a ativação.
        AtivadorJanelas.Ativar(new System.Windows.Interop.WindowInteropHelper(_aberta).Handle);
    }

    private Border CriarItemDoMenu(Pagina pagina, int indice)
    {
        var glifo = new TextBlock
        {
            Text = pagina.Glifo,
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 16,
            Width = 26,
            VerticalAlignment = VerticalAlignment.Center
        };
        var nome = new TextBlock { Text = pagina.Nome, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };

        var linha = new StackPanel { Orientation = Orientation.Horizontal };
        linha.Children.Add(glifo);
        linha.Children.Add(nome);

        var item = new Border
        {
            Child = linha,
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 0, 0, 2),
            CornerRadius = new CornerRadius(10),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent
        };
        item.MouseEnter += (_, _) => { if (_atual != indice) item.Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)); };
        item.MouseLeave += (_, _) => { if (_atual != indice) item.Background = Brushes.Transparent; };
        item.MouseLeftButtonUp += (_, _) => Ir(indice);
        return item;
    }

    /// <summary>Mostra a página escolhida e marca o item correspondente no menu.</summary>
    private void Ir(int indice)
    {
        _atual = indice;
        for (int i = 0; i < _itensDoMenu.Count; i++)
        {
            _itensDoMenu[i].Background = i == indice
                ? new SolidColorBrush(Color.FromArgb(40, 255, 255, 255))
                : Brushes.Transparent;
        }
        MontarPagina();
    }

    private void MontarPagina()
    {
        double rolado = _rolagem.VerticalOffset;
        var painel = new StackPanel();
        var construtor = new Construtor(_contexto, painel, MontarPagina);
        Todas[_atual].Montar(construtor);
        construtor.Concluir();

        _rolagem.Content = new Border { Padding = new Thickness(32, 26, 32, 28), Child = painel };
        _rolagem.ScrollToVerticalOffset(rolado);
    }
}
