using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Cais.Models;

namespace Cais.Widgets;

/// <summary>
/// Um ícone da dock: fundo de destaque (app em primeiro plano), ícone em alta resolução
/// e indicador embaixo (pontinho = aberto, barrinha colorida = em primeiro plano).
/// </summary>
internal sealed class SlotApp : Grid
{
    private readonly Border _destaque = new() { CornerRadius = new CornerRadius(14), Visibility = Visibility.Hidden };
    private readonly Image _imagem = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _letra = new()
    {
        Foreground = Brushes.White,
        FontWeight = FontWeights.SemiBold,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed
    };
    private readonly Border _placeholder = new() { Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), Visibility = Visibility.Collapsed };
    private readonly Grid _areaIcone = new();
    private readonly Ellipse _ponto = new() { Width = 4, Height = 4, Fill = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)), Visibility = Visibility.Hidden };
    private readonly Border _barra = new() { Width = 18, Height = 3, CornerRadius = new CornerRadius(1.5), Visibility = Visibility.Hidden };

    /// <summary>Animação de pulo (só o ícone sobe e desce).</summary>
    public TranslateTransform Pulo { get; } = new();

    /// <summary>Escala e deslocamento usados pela ampliação estilo macOS.</summary>
    public ScaleTransform Escala { get; } = new(1, 1);
    public TranslateTransform Deslocamento { get; } = new();

    public EntradaDock Entrada { get; private set; }
    public int Tamanho { get; private set; }

    public SlotApp(EntradaDock entrada)
    {
        Entrada = entrada;
        Background = Brushes.Transparent; // para receber o mouse
        Cursor = System.Windows.Input.Cursors.Hand;

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });

        RenderOptions.SetBitmapScalingMode(_imagem, BitmapScalingMode.HighQuality);
        _imagem.SnapsToDevicePixels = false;
        _imagem.UseLayoutRounding = false;

        _areaIcone.Children.Add(_destaque);
        _areaIcone.Children.Add(_placeholder);
        _areaIcone.Children.Add(_letra);
        _areaIcone.Children.Add(_imagem);
        _areaIcone.RenderTransform = Pulo;
        SetRow(_areaIcone, 0);
        Children.Add(_areaIcone);

        var linhaIndicador = new Grid();
        linhaIndicador.Children.Add(_ponto);
        linhaIndicador.Children.Add(_barra);
        _ponto.HorizontalAlignment = HorizontalAlignment.Center;
        _ponto.VerticalAlignment = VerticalAlignment.Center;
        _barra.HorizontalAlignment = HorizontalAlignment.Center;
        _barra.VerticalAlignment = VerticalAlignment.Center;
        SetRow(linhaIndicador, 1);
        Children.Add(linhaIndicador);

        var grupo = new TransformGroup();
        grupo.Children.Add(Escala);
        grupo.Children.Add(Deslocamento);
        RenderTransform = grupo;
        RenderTransformOrigin = new Point(0.5, 1.0);

        ToolTipService.SetPlacement(this, System.Windows.Controls.Primitives.PlacementMode.Top);
        ToolTipService.SetVerticalOffset(this, -6);
        ToolTipService.SetInitialShowDelay(this, 250);
        ToolTipService.SetShowOnDisabled(this, true);
    }

    /// <summary>Largura total do slot (para a lógica de arrastar e ampliar).</summary>
    public static double LarguraSlot(int tamanho) => tamanho + 16;

    public void Atualizar(EntradaDock entrada, int tamanho, ImageSource? icone, Color destaque)
    {
        Entrada = entrada;
        Tamanho = tamanho;

        Width = LarguraSlot(tamanho);
        double lado = tamanho + 12;
        _areaIcone.Width = lado;
        _areaIcone.Height = lado;

        _destaque.Width = lado;
        _destaque.Height = lado;
        _destaque.Background = new SolidColorBrush(Color.FromArgb(235, destaque.R, destaque.G, destaque.B));
        _barra.Background = new SolidColorBrush(destaque);

        _imagem.Width = tamanho;
        _imagem.Height = tamanho;
        _imagem.Source = icone;
        _imagem.Visibility = icone != null ? Visibility.Visible : Visibility.Collapsed;

        // Sem ícone: quadradinho com a inicial do nome.
        _placeholder.Width = tamanho;
        _placeholder.Height = tamanho;
        _placeholder.CornerRadius = new CornerRadius(tamanho * 0.22);
        _placeholder.Visibility = icone == null ? Visibility.Visible : Visibility.Collapsed;
        _letra.Text = string.IsNullOrEmpty(entrada.Nome) ? "?" : entrada.Nome[..1].ToUpperInvariant();
        _letra.FontSize = tamanho * 0.45;
        _letra.Visibility = icone == null ? Visibility.Visible : Visibility.Collapsed;

        ToolTip = entrada.Nome;

        AtualizarEstado();
    }

    /// <summary>Troca a entrada (janelas abertas mudam a cada ciclo) sem refazer o visual.</summary>
    public void AtribuirEntrada(EntradaDock entrada)
    {
        Entrada = entrada;
        AtualizarEstado();
    }

    /// <summary>Atualiza o destaque e o indicador conforme o estado atual da entrada.</summary>
    public void AtualizarEstado()
    {
        bool primeiroPlano = Entrada.EmPrimeiroPlano;
        bool aberto = Entrada.Aberto;

        _destaque.Visibility = primeiroPlano ? Visibility.Visible : Visibility.Hidden;
        _barra.Visibility = primeiroPlano ? Visibility.Visible : Visibility.Hidden;
        _ponto.Visibility = aberto && !primeiroPlano ? Visibility.Visible : Visibility.Hidden;
    }

    /// <summary>Animação de "pulo" (usada ao abrir um app).</summary>
    public void Pular()
    {
        double altura = -Math.Max(14, Tamanho * 0.4);
        var animacao = new DoubleAnimationUsingKeyFrames { RepeatBehavior = new RepeatBehavior(3) };
        animacao.KeyFrames.Add(new EasingDoubleKeyFrame(altura, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220)),
            new CubicEase { EasingMode = EasingMode.EaseOut }));
        animacao.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(440)),
            new BounceEase { EasingMode = EasingMode.EaseOut, Bounces = 1, Bounciness = 3 }));
        Pulo.BeginAnimation(TranslateTransform.YProperty, animacao);
    }
}
