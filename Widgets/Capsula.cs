using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Cais.Widgets;

/// <summary>Base visual dos widgets: cápsula arredondada dentro da barra.</summary>
internal class Capsula : Border
{
    public static readonly FontFamily Fonte = new("Segoe UI Variable Display, Segoe UI");
    public static readonly Brush TextoPrincipal = new SolidColorBrush(Color.FromRgb(245, 245, 247));
    public static readonly Brush TextoApagado = new SolidColorBrush(Color.FromArgb(150, 245, 245, 247));

    public Capsula()
    {
        CornerRadius = new CornerRadius(16);
        Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
        BorderBrush = new SolidColorBrush(Color.FromArgb(22, 255, 255, 255));
        BorderThickness = new Thickness(1);
        Padding = new Thickness(14, 6, 14, 6);
        Margin = new Thickness(8, 0, 0, 0);
        VerticalAlignment = VerticalAlignment.Center;
        TextElement.SetFontFamily(this, Fonte);
        TextElement.SetForeground(this, TextoPrincipal);
        SnapsToDevicePixels = true;
        ClipToBounds = true; // nada do conteúdo pode vazar para fora da cápsula
    }

    /// <summary>Mantém a cápsula na mesma altura da área dos ícones.</summary>
    public void AplicarTamanho(int tamanhoIcone) => Height = tamanhoIcone + 14;

    protected static TextBlock Texto(double tamanho, FontWeight? peso = null, Brush? cor = null) => new()
    {
        FontSize = tamanho,
        FontWeight = peso ?? FontWeights.Normal,
        Foreground = cor ?? TextoPrincipal,
        FontFamily = Fonte
    };
}
