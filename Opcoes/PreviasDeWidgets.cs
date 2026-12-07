using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Cais.Widgets;
using Cais.Widgets.Subicones;

namespace Cais.Opcoes;

/// <summary>Miniaturas estáticas dos widgets (com dados de exemplo) para a página de widgets.</summary>
internal static class PreviasDeWidgets
{
    private static TextBlock Texto(string texto, double tamanho, bool semiNegrito = false, bool apagado = false) => new()
    {
        Text = texto,
        FontSize = tamanho,
        FontFamily = Capsula.Fonte,
        FontWeight = semiNegrito ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = apagado ? Capsula.TextoApagado : Capsula.TextoPrincipal
    };

    private static Capsula Capsulinha(UIElement conteudo)
    {
        var capsula = new Capsula { Margin = new Thickness(0), Child = conteudo };
        return capsula;
    }

    private static StackPanel Coluna(params UIElement[] itens)
    {
        var coluna = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in itens) coluna.Children.Add(item);
        return coluna;
    }

    private static StackPanel Fileira(params UIElement[] itens)
    {
        var fileira = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in itens)
        {
            if (item is FrameworkElement e && fileira.Children.Count > 0) e.Margin = new Thickness(10, 0, 0, 0);
            fileira.Children.Add(item);
        }
        return fileira;
    }

    private static TextBlock Glifo(string glifo, double tamanho) => new()
    {
        Text = glifo,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontSize = tamanho,
        Foreground = Capsula.TextoPrincipal,
        VerticalAlignment = VerticalAlignment.Center
    };

    public static FrameworkElement Clima() => Capsulinha(Fileira(
        Glifo("\uE706", 20),
        Coluna(Texto("24°", 16, true), Texto("São Paulo", 11, apagado: true))));

    public static FrameworkElement Relogio() => Capsulinha(
        Coluna(Texto("14:32:08", 18, true), Texto("sáb, 5 dez", 11, apagado: true)));

    public static FrameworkElement Musica()
    {
        var capa = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(8),
            Background = new LinearGradientBrush(Color.FromRgb(120, 90, 220), Color.FromRgb(60, 140, 230), 45),
            Child = Glifo("\uE8D6", 16)
        };
        ((TextBlock)capa.Child).HorizontalAlignment = HorizontalAlignment.Center;
        return Capsulinha(Fileira(capa, Coluna(Texto("Nome da música", 13, true), Texto("Artista", 11, apagado: true))));
    }

    public static FrameworkElement Claude() => Capsulinha(
        Coluna(Texto("42%", 18, true), Texto("5 h · reinicia em 2 h 09 min", 11, apagado: true)));

    public static FrameworkElement Sistema() => Capsulinha(Fileira(
        IconesSubicones.Rede(24),
        IconesSubicones.Bateria(80, false, 26),
        Texto("80%", 14, true)));

    public static FrameworkElement Temporizador() => Capsulinha(
        Coluna(Texto("24:31", 18, true), Texto("Temporizador", 11, apagado: true)));

    private static UIElement Barrinha(string nome, double percentual)
    {
        var trilho = new Grid { Width = 54, Height = 4, VerticalAlignment = VerticalAlignment.Center };
        trilho.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) });
        trilho.Children.Add(new Border { CornerRadius = new CornerRadius(2), Width = 54 * percentual / 100, HorizontalAlignment = HorizontalAlignment.Left, Background = new SolidColorBrush(Color.FromRgb(120, 170, 255)) });
        var rotulo = Texto(nome, 10.5, true, true);
        rotulo.Width = 28;
        var valor = Texto($"{percentual:0}%", 11.5, true);
        valor.Width = 34;
        valor.TextAlignment = TextAlignment.Right;
        valor.Margin = new Thickness(8, 0, 0, 0);
        var linha = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
        linha.Children.Add(rotulo);
        linha.Children.Add(trilho);
        linha.Children.Add(valor);
        return linha;
    }

    public static FrameworkElement VelocidadeRede() => Capsulinha(
        Coluna(Texto("↓ 12,4 MB/s", 12, true), Texto("↑ 850 KB/s", 12, true)));

    public static FrameworkElement Desempenho() => Capsulinha(Coluna(Barrinha("CPU", 23), Barrinha("RAM", 48)));

    public static FrameworkElement Volume() => Capsulinha(Fileira(Glifo("\uE767", 18), Texto("65%", 14, true)));
}
