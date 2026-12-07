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

    /// <summary>Identifica o widget na ordem da barra (vazio = não reordenável).</summary>
    public string Chave { get; set; } = "";

    private double _escalaDoConteudo = 1;
    private double _escalaDoUsuario = 1;

    /// <summary>Tamanho do conteúdo escolhido nas configurações (o conteúdo ainda encolhe se não couber).</summary>
    public double EscalaUsuario
    {
        get => _escalaDoUsuario;
        set
        {
            if (Math.Abs(value - _escalaDoUsuario) < 0.001) return;
            _escalaDoUsuario = value;
            InvalidateMeasure();
        }
    }
    private UIElement? _filhoMedido;

    /// <summary>Se o conteúdo for mais alto que a cápsula (ícones pequenos), encolhe tudo junto em vez de cortar.</summary>
    protected override Size MeasureOverride(Size restricao)
    {
        var tamanho = base.MeasureOverride(restricao);
        if (Child is not FrameworkElement filho || double.IsNaN(Height)) return tamanho;

        if (!ReferenceEquals(filho, _filhoMedido))
        {
            _filhoMedido = filho;
            _escalaDoConteudo = 1;
        }
        double util = Height - Padding.Top - Padding.Bottom - BorderThickness.Top - BorderThickness.Bottom;
        double natural = filho.DesiredSize.Height / _escalaDoConteudo;
        double escala = Math.Round(Math.Min(_escalaDoUsuario, util > 0 && natural > 0 ? util / natural : 1), 2);
        if (Math.Abs(escala - _escalaDoConteudo) < 0.005) return tamanho;

        _escalaDoConteudo = escala;
        filho.LayoutTransform = escala >= 1 ? Transform.Identity : new ScaleTransform(escala, escala);
        return base.MeasureOverride(restricao);
    }

    protected static TextBlock Texto(double tamanho, FontWeight? peso = null, Brush? cor = null) => new()
    {
        FontSize = tamanho,
        FontWeight = peso ?? FontWeights.Normal,
        Foreground = cor ?? TextoPrincipal,
        FontFamily = Fonte
    };
}

