using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace Cais.Widgets.Subicones;

/// <summary>Ícones vetoriais dos subícones (24x24), no mesmo traço do resto da barra.</summary>
internal static class IconesSubicones
{
    private static readonly Brush Alerta = Congelar(new SolidColorBrush(Color.FromRgb(255, 105, 97)));

    public static FrameworkElement Microfone(bool mudo, double tamanho)
    {
        var tela = Tela();
        tela.Children.Add(Traco("M12,3 A3,3 0 0 1 15,6 V12 A3,3 0 0 1 9,12 V6 A3,3 0 0 1 12,3 Z"));
        tela.Children.Add(Traco("M6,11 A6,6 0 0 0 18,11 M12,17 V21"));
        if (mudo) tela.Children.Add(Traco("M4,4 L20,20", Alerta));
        return Encaixar(tela, tamanho, mudo ? 0.85 : 1);
    }

    public static FrameworkElement Rede(double tamanho)
    {
        var tela = Tela();
        tela.Children.Add(Traco("M2.5,9 A14,14 0 0 1 21.5,9"));
        tela.Children.Add(Traco("M5.5,12.5 A9.5,9.5 0 0 1 18.5,12.5"));
        tela.Children.Add(Traco("M8.7,16 A5,5 0 0 1 15.3,16"));
        tela.Children.Add(new Path { Data = Geometry.Parse("M12,19 m-1.3,0 a1.3,1.3 0 1 0 2.6,0 a1.3,1.3 0 1 0 -2.6,0"), Fill = Capsula.TextoPrincipal });
        return Encaixar(tela, tamanho);
    }

    /// <summary>Cabo de rede (conector RJ45 simplificado).</summary>
    public static FrameworkElement Cabo(double tamanho)
    {
        var tela = Tela();
        tela.Children.Add(Traco("M6,4 H18 V13 H15 V17 H9 V13 H6 Z"));
        tela.Children.Add(Traco("M10,7 V10 M12,7 V10 M14,7 V10"));
        tela.Children.Add(Traco("M12,17 V21"));
        return Encaixar(tela, tamanho);
    }

    /// <summary>Bateria com o nível preenchido; vermelha quando baixa e fora da tomada; raio quando carregando.</summary>
    public static FrameworkElement Bateria(int porcentagem, bool carregando, double tamanho)
    {
        bool baixa = porcentagem <= 20 && !carregando;
        var cor = baixa ? Alerta : Capsula.TextoPrincipal;
        var tela = Tela();
        tela.Children.Add(Traco("M4,7.5 H17.5 A1.5,1.5 0 0 1 19,9 V15 A1.5,1.5 0 0 1 17.5,16.5 H4 A1.5,1.5 0 0 1 2.5,15 V9 A1.5,1.5 0 0 1 4,7.5 Z", cor));
        tela.Children.Add(Traco("M21,10.5 V13.5", cor));
        double largura = 12.5 * Math.Clamp(porcentagem, 0, 100) / 100.0;
        if (largura > 0.5)
            tela.Children.Add(new Path { Data = Geometry.Parse($"M4.2,9.2 h{largura.ToString(System.Globalization.CultureInfo.InvariantCulture)} v5.6 h-{largura.ToString(System.Globalization.CultureInfo.InvariantCulture)} Z"), Fill = cor });
        if (carregando)
            tela.Children.Add(new Path { Data = Geometry.Parse("M11.5,6 L8,12.5 H11 L10,18 L14.5,11 H11.5 Z"), Fill = Congelar(new SolidColorBrush(Color.FromRgb(24, 26, 31))), Stroke = Capsula.TextoPrincipal, StrokeThickness = 0.8 });
        return Encaixar(tela, tamanho);
    }

    public static FrameworkElement Bluetooth(double tamanho)
    {
        var tela = Tela();
        tela.Children.Add(Traco("M7,7.5 L16.5,16 L12,20 V4 L16.5,8 L7,16.5"));
        return Encaixar(tela, tamanho);
    }

    public static FrameworkElement Foco(double tamanho)
    {
        var tela = Tela();
        tela.Children.Add(Traco("M19.5,14.5 A8,8 0 1 1 9.5,4.5 A6.5,6.5 0 0 0 19.5,14.5 Z"));
        return Encaixar(tela, tamanho);
    }

    /// <summary>Quatro quadradinhos: o botão que abre o painel de subícones.</summary>
    public static FrameworkElement Bandeja(double tamanho)
    {
        var tela = Tela();
        tela.Children.Add(Traco("M6,13 L12,7 L18,13"));
        tela.Children.Add(Traco("M6,18 L18,18"));
        return Encaixar(tela, tamanho);
    }

    public static FrameworkElement Grade(double tamanho)
    {
        var tela = Tela();
        foreach (var (x, y) in new[] { (4, 4), (14, 4), (4, 14), (14, 14) })
        {
            tela.Children.Add(new Path
            {
                Data = Geometry.Parse($"M{x},{y} h6 v6 h-6 Z"),
                Fill = Capsula.TextoPrincipal
            });
        }
        return Encaixar(tela, tamanho);
    }

    private static Canvas Tela() => new() { Width = 24, Height = 24 };

    private static Path Traco(string dados, Brush? cor = null) => new()
    {
        Data = Geometry.Parse(dados),
        Stroke = cor ?? Capsula.TextoPrincipal,
        StrokeThickness = 1.8,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round
    };

    private static FrameworkElement Encaixar(Canvas tela, double tamanho, double opacidade = 1) =>
        new Viewbox { Width = tamanho, Height = tamanho, Child = tela, Opacity = opacidade };

    private static Brush Congelar(Brush pincel)
    {
        pincel.Freeze();
        return pincel;
    }
}
