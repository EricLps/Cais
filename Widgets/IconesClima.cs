using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace Cais.Widgets;

/// <summary>Ícones de clima desenhados em vetor (códigos WMO da Open-Meteo), nítidos em qualquer DPI.</summary>
internal static class IconesClima
{
    private static readonly Brush Sol = Pincel(255, 200, 61);
    private static readonly Brush Lua = Pincel(221, 227, 240);
    private static readonly Brush NuvemClara = Pincel(232, 237, 245);
    private static readonly Brush NuvemCinza = Pincel(176, 186, 202);
    private static readonly Brush Chuva = Pincel(92, 184, 255);
    private static readonly Brush Raio = Pincel(255, 214, 64);

    private const string DadosNuvem = "M7,19 A4.5,4.5 0 0 1 6.6,10.05 A6,6 0 0 1 18.2,10.5 A4.3,4.3 0 0 1 17.5,19 Z";
    private const string DadosRaios = "M12,1.5 V4.5 M12,19.5 V22.5 M1.5,12 H4.5 M19.5,12 H22.5 M4.6,4.6 L6.7,6.7 M17.3,17.3 L19.4,19.4 M4.6,19.4 L6.7,17.3 M17.3,6.7 L19.4,4.6";

    public static FrameworkElement Criar(int codigo, bool dia, double tamanho)
    {
        var tela = new Canvas { Width = 24, Height = 24 };

        switch (codigo)
        {
            case 0 or 1:
                if (dia) AdicionarSol(tela, 1, 0, 0); else AdicionarLua(tela);
                break;
            case 2:
                if (dia) AdicionarSol(tela, 0.62, -3.5, -3.5); else AdicionarLua(tela, 0.7, -3, -3);
                AdicionarNuvem(tela, NuvemClara, 0.82, 3, 4);
                break;
            case 45 or 48:
                AdicionarNuvem(tela, NuvemCinza, 1, 0, -3);
                tela.Children.Add(Linhas("M5,18.5 H19 M7.5,21.5 H16.5", NuvemCinza, 1.6));
                break;
            case >= 51 and <= 57:
            case >= 61 and <= 67:
            case >= 80 and <= 82:
                AdicionarNuvem(tela, NuvemCinza, 1, 0, -3);
                tela.Children.Add(Linhas("M8.5,19 L7.5,22.5 M12.5,19 L11.5,22.5 M16.5,19 L15.5,22.5", Chuva, 1.7));
                break;
            case >= 71 and <= 77:
            case 85 or 86:
                AdicionarNuvem(tela, NuvemCinza, 1, 0, -3);
                foreach (var (x, y) in new[] { (8.0, 20.0), (12.5, 22.0), (17.0, 20.0) })
                    tela.Children.Add(Ponto(x, y, 1.3, Brushes.White));
                break;
            case >= 95:
                AdicionarNuvem(tela, Pincel(140, 150, 170), 1, 0, -3);
                tela.Children.Add(new Path
                {
                    Data = Geometry.Parse("M13,15.5 L9,21 H12 L10.8,25 L16,18.8 H13 Z"),
                    Fill = Raio
                });
                break;
            default: // 3 (encoberto) e demais
                AdicionarNuvem(tela, NuvemClara, 1, 0, 0);
                break;
        }

        return new Viewbox { Width = tamanho, Height = tamanho, Child = tela, Stretch = Stretch.Uniform };
    }

    private static void AdicionarSol(Canvas tela, double escala, double dx, double dy)
    {
        var grupo = new Canvas { Width = 24, Height = 24 };
        grupo.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = Sol });
        Canvas.SetLeft(grupo.Children[0], 7);
        Canvas.SetTop(grupo.Children[0], 7);
        grupo.Children.Add(Linhas(DadosRaios, Sol, 1.8));
        grupo.RenderTransform = Transformar(escala, dx, dy);
        tela.Children.Add(grupo);
    }

    private static void AdicionarLua(Canvas tela, double escala = 1, double dx = 0, double dy = 0)
    {
        tela.Children.Add(new Path
        {
            Data = Geometry.Parse("M16,3.5 A9,9 0 1 0 20.5,16 A7.5,7.5 0 0 1 16,3.5 Z"),
            Fill = Lua,
            RenderTransform = Transformar(escala, dx, dy)
        });
    }

    private static void AdicionarNuvem(Canvas tela, Brush cor, double escala, double dx, double dy)
    {
        tela.Children.Add(new Path
        {
            Data = Geometry.Parse(DadosNuvem),
            Fill = cor,
            RenderTransform = Transformar(escala, dx, dy)
        });
    }

    private static Transform Transformar(double escala, double dx, double dy)
    {
        var grupo = new TransformGroup();
        grupo.Children.Add(new ScaleTransform(escala, escala, 12, 12));
        grupo.Children.Add(new TranslateTransform(dx, dy));
        return grupo;
    }

    private static Path Linhas(string dados, Brush cor, double espessura) => new()
    {
        Data = Geometry.Parse(dados),
        Stroke = cor,
        StrokeThickness = espessura,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round
    };

    private static Ellipse Ponto(double x, double y, double raio, Brush cor)
    {
        var e = new Ellipse { Width = raio * 2, Height = raio * 2, Fill = cor };
        Canvas.SetLeft(e, x - raio);
        Canvas.SetTop(e, y - raio);
        return e;
    }

    private static SolidColorBrush Pincel(byte r, byte g, byte b)
    {
        var p = new SolidColorBrush(Color.FromRgb(r, g, b));
        p.Freeze();
        return p;
    }
}
