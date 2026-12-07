using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;
using Cais.Widgets;

namespace Cais.Opcoes;

/// <summary>
/// Janela de configurações: menu lateral com as páginas (Barra, Conteúdo e Sistema)
/// e a página escolhida ao lado. Cada mudança é aplicada na hora e salva ao soltar o controle.
/// </summary>
internal sealed class JanelaConfiguracoes : Window
{
    private static JanelaConfiguracoes? _aberta;

    private sealed record Pagina(string Grupo, string Glifo, Color Cor, string Nome, Action<Construtor> Montar);

    private static Color Cor(byte r, byte gg, byte b) => Color.FromRgb(r, gg, b);

    private static readonly Pagina[] Todas =
    {
        new("Barra", "\uE790", Cor(0x0A, 0x84, 0xFF), "Aparência", Paginas.Aparencia),
        new("Barra", "\uE7F4", Cor(0x5E, 0x5C, 0xE6), "Exibição", Paginas.Exibicao),
        new("Conteúdo", "\uE8A1", Cor(0xFF, 0x9F, 0x0A), "Widgets", Paginas.Widgets),
        new("Conteúdo", "\uE8FD", Cor(0x30, 0xB0, 0xC7), "Subícones", Paginas.Subicones),
        new("Conteúdo", "\uE734", Cor(0xBF, 0x5A, 0xF2), "Ilha", Paginas.Ilha),
        new("Sistema", "\uE713", Cor(0x8E, 0x8E, 0x93), "Geral", Paginas.Geral),
        new("Sistema", "\uE946", Cor(0x63, 0x63, 0x66), "Sobre", Paginas.Sobre),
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
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lateral = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x15, 0x17, 0x1B)),
            Padding = new Thickness(14, 22, 14, 14),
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
            Margin = new Thickness(12, 0, 0, 14)
        });
        string? grupo = null;
        for (int i = 0; i < Todas.Length; i++)
        {
            if (Todas[i].Grupo != grupo)
            {
                grupo = Todas[i].Grupo;
                _menu.Children.Add(new TextBlock
                {
                    Text = grupo,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Capsula.TextoApagado,
                    Margin = new Thickness(12, i == 0 ? 0 : 16, 0, 6)
                });
            }
            var item = CriarItemDoMenu(Todas[i], i);
            _itensDoMenu.Add(item);
            _menu.Children.Add(item);
        }

        int inicial = Array.FindIndex(Todas, p => p.Nome.Equals(paginaInicial, StringComparison.OrdinalIgnoreCase));
        Ir(inicial < 0 ? 0 : inicial);

        Closed += (_, _) =>
        {
            ModoEdicaoWidgets.Ativo = false;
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

    private static readonly Brush Selecao = new SolidColorBrush(Color.FromRgb(0x0A, 0x84, 0xFF));

    private Border CriarItemDoMenu(Pagina pagina, int indice)
    {
        var glifo = new TextBlock
        {
            Text = pagina.Glifo,
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 14,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        // Quadradinho colorido com o ícone, como nos Ajustes do macOS.
        var selo = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(pagina.Cor),
            Child = glifo,
            Margin = new Thickness(0, 0, 10, 0)
        };
        var nome = new TextBlock { Text = pagina.Nome, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };

        var linha = new StackPanel { Orientation = Orientation.Horizontal };
        linha.Children.Add(selo);
        linha.Children.Add(nome);

        var item = new Border
        {
            Child = linha,
            Padding = new Thickness(8, 6, 10, 6),
            Margin = new Thickness(0, 0, 0, 2),
            CornerRadius = new CornerRadius(9),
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
            _itensDoMenu[i].Background = i == indice ? Selecao : Brushes.Transparent;
        }
        ModoEdicaoWidgets.Ativo = Todas[indice].Nome == "Widgets";
        MontarPagina();
    }

    private void MontarPagina()
    {
        double rolado = _rolagem.VerticalOffset;
        var painel = new StackPanel();
        var construtor = new Construtor(_contexto, painel, MontarPagina);
        Todas[_atual].Montar(construtor);
        construtor.Concluir();

        _rolagem.Content = new Border { Padding = new Thickness(36, 28, 36, 32), Child = painel };
        _rolagem.ScrollToVerticalOffset(rolado);
    }
}

