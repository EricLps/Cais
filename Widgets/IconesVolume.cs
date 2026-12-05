using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace Cais.Widgets;

/// <summary>Ícone de alto-falante em vetor: ondas conforme o nível e um X quando está mudo.</summary>
internal static class IconesVolume
{
    private static readonly Brush Alerta = Congelar(new SolidColorBrush(Color.FromRgb(255, 105, 97)));

    public static FrameworkElement Criar(float nivel, bool mudo, double tamanho, bool apagado = false)
    {
        var cor = apagado ? Capsula.TextoApagado : Capsula.TextoPrincipal;
        var tela = new Canvas { Width = 24, Height = 24 };
        tela.Children.Add(new Path { Data = Geometry.Parse("M3,9 H7 L12,5 V19 L7,15 H3 Z"), Fill = cor });

        if (mudo || nivel <= 0.001f)
        {
            tela.Children.Add(Linha("M16,9 L21,15 M21,9 L16,15", mudo ? Alerta : cor));
        }
        else
        {
            tela.Children.Add(Linha("M15,9 Q17.5,12 15,15", cor));
            if (nivel > 0.4f)
                tela.Children.Add(Linha("M17.5,6.5 Q22,12 17.5,17.5", cor));
        }

        return new Viewbox { Width = tamanho, Height = tamanho, Child = tela };
    }

    private static Path Linha(string dados, Brush cor) => new()
    {
        Data = Geometry.Parse(dados),
        Stroke = cor,
        StrokeThickness = 1.8,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round
    };

    private static Brush Congelar(Brush pincel)
    {
        pincel.Freeze();
        return pincel;
    }
}
