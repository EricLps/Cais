using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Cais.Widgets;

namespace Cais;

/// <summary>
/// Reorganizar os widgets da barra: enquanto a página Widgets está aberta, a cápsula segurada acompanha o mouse
/// e os vizinhos deslizam para o lugar que ela deixa.
/// </summary>
public partial class DockWindow
{
    private Capsula? _arrastado;
    private double _pegada; // onde, dentro da cápsula, o mouse a segurou

    private void IniciarReordenar()
    {
        PainelWidgets.PreviewMouseLeftButtonDown += AoPressionarWidget;
        PainelWidgets.PreviewMouseMove += AoMoverWidget;
        PainelWidgets.PreviewMouseLeftButtonUp += AoSoltarWidget;
        PainelWidgets.LostMouseCapture += (_, _) => SoltarAgarrado();
        ModoEdicaoWidgets.Mudou += AplicarModoEdicao;
        Closed += (_, _) => ModoEdicaoWidgets.Mudou -= AplicarModoEdicao;
    }

    private IEnumerable<Capsula> Reordenaveis() =>
        PainelWidgets.Children.OfType<Capsula>().Where(c => c.Chave.Length > 0);

    /// <summary>Põe as cápsulas na ordem salva (as que não estão na lista ficam no fim, na ordem de fábrica).</summary>
    private void AplicarOrdem()
    {
        var todas = Reordenaveis().ToList();
        var ordenadas = todas
            .OrderBy(c => { int i = Config.OrdemWidgets.IndexOf(c.Chave); return i < 0 ? int.MaxValue : i; })
            .ToList();
        if (ordenadas.SequenceEqual(todas)) return;
        foreach (var c in todas) PainelWidgets.Children.Remove(c);
        for (int i = 0; i < ordenadas.Count; i++) PainelWidgets.Children.Insert(i, ordenadas[i]);
    }

    // ---------- transformações de cada cápsula: [0] tamanho, [1] giro do balanço, [2] deslocamento ----------

    private static RotateTransform Giro(Capsula c) => (RotateTransform)((TransformGroup)c.RenderTransform).Children[1];
    private static ScaleTransform Escala(Capsula c) => (ScaleTransform)((TransformGroup)c.RenderTransform).Children[0];
    private static TranslateTransform Desloc(Capsula c) => (TranslateTransform)((TransformGroup)c.RenderTransform).Children[2];

    /// <summary>Balanço do modo de edição: um tremidinho leve, cada cápsula num ritmo um pouco diferente.</summary>
    private static void Balancar(Capsula c)
    {
        Giro(c).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-0.8, 0.8, TimeSpan.FromMilliseconds(140))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            BeginTime = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 120))
        });
    }

    private void AplicarModoEdicao()
    {
        foreach (var capsula in Reordenaveis())
        {
            if (ModoEdicaoWidgets.Ativo)
            {
                capsula.RenderTransformOrigin = new Point(0.5, 0.5);
                capsula.RenderTransform = new TransformGroup
                {
                    Children = { new ScaleTransform(1, 1), new RotateTransform(), new TranslateTransform() }
                };
                Balancar(capsula);
            }
            else
            {
                capsula.RenderTransform = Transform.Identity;
                capsula.Effect = null;
                Panel.SetZIndex(capsula, 0);
            }
        }
        if (!ModoEdicaoWidgets.Ativo) PainelWidgets.ReleaseMouseCapture();
    }

    // ---------- posição das cápsulas na fila ----------

    /// <summary>Onde a cápsula fica na fila (sem contar deslocamentos de animação).</summary>
    private double EsquerdaNaFila(Capsula alvo)
    {
        double x = 0;
        foreach (FrameworkElement filho in PainelWidgets.Children)
        {
            if (filho.Visibility == Visibility.Collapsed) continue;
            if (ReferenceEquals(filho, alvo)) return x + filho.Margin.Left;
            x += filho.ActualWidth + filho.Margin.Left + filho.Margin.Right;
        }
        return x;
    }

    private List<Capsula> Visiveis() => Reordenaveis().Where(c => c.Visibility == Visibility.Visible).ToList();

    // ---------- agarrar, arrastar, soltar ----------

    private Capsula? CapsulaSobMouse(object? origem)
    {
        var d = origem as DependencyObject;
        while (d != null && !ReferenceEquals(LogicalOuVisual(d), PainelWidgets)) d = LogicalOuVisual(d);
        return d as Capsula is { Chave.Length: > 0 } c ? c : null;
    }

    private static DependencyObject? LogicalOuVisual(DependencyObject d) =>
        d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);

    private void AoPressionarWidget(object sender, MouseButtonEventArgs e)
    {
        if (!ModoEdicaoWidgets.Ativo) return;
        e.Handled = true; // em modo de edição o widget não abre o painel dele
        var capsula = CapsulaSobMouse(e.OriginalSource);
        if (capsula == null) return;

        _arrastado = capsula;
        _pegada = e.GetPosition(PainelWidgets).X - EsquerdaNaFila(capsula);
        PainelWidgets.CaptureMouse();

        // a cápsula "levanta": para de tremer, cresce um pouco, ganha sombra e passa por cima das outras
        Panel.SetZIndex(capsula, 10);
        Giro(capsula).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(100)));
        var cresce = new DoubleAnimation(1.06, TimeSpan.FromMilliseconds(130)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        Escala(capsula).BeginAnimation(ScaleTransform.ScaleXProperty, cresce);
        Escala(capsula).BeginAnimation(ScaleTransform.ScaleYProperty, cresce);
        capsula.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Opacity = 0.5, Color = Colors.Black };
    }

    private void AoMoverWidget(object sender, MouseEventArgs e)
    {
        if (!ModoEdicaoWidgets.Ativo) return;
        e.Handled = true;
        if (_arrastado == null || e.LeftButton != MouseButtonState.Pressed) return;

        var capsula = _arrastado;
        double esquerda = e.GetPosition(PainelWidgets).X - _pegada; // onde a cápsula quer estar
        // não deixa sair da fileira de widgets
        var fila = Visiveis();
        if (fila.Count > 0)
        {
            double minimo = EsquerdaNaFila(fila[0]);
            double maximo = EsquerdaNaFila(fila[^1]) + fila[^1].ActualWidth - capsula.ActualWidth;
            esquerda = Math.Clamp(esquerda, minimo, Math.Max(minimo, maximo));
        }

        // troca de lugar com o vizinho quando o centro da cápsula passa do centro dele
        for (int guarda = 0; guarda < 4; guarda++)
        {
            fila = Visiveis();
            int i = fila.IndexOf(capsula);
            double centro = esquerda + capsula.ActualWidth / 2;
            Capsula? vizinho = null;
            if (i + 1 < fila.Count && centro > EsquerdaNaFila(fila[i + 1]) + fila[i + 1].ActualWidth / 2) vizinho = fila[i + 1];
            else if (i > 0 && centro < EsquerdaNaFila(fila[i - 1]) + fila[i - 1].ActualWidth / 2) vizinho = fila[i - 1];
            if (vizinho == null) break;
            Trocar(capsula, vizinho);
        }

        Desloc(capsula).X = esquerda - EsquerdaNaFila(capsula);
    }

    /// <summary>Passa a cápsula para o lugar do vizinho; ele desliza suavemente para o espaço que ficou.</summary>
    private void Trocar(Capsula arrastada, Capsula vizinho)
    {
        var antes = Visiveis().ToDictionary(c => c, EsquerdaNaFila);

        int para = PainelWidgets.Children.IndexOf(vizinho);
        PainelWidgets.Children.Remove(arrastada);
        PainelWidgets.Children.Insert(para, arrastada);
        PainelWidgets.UpdateLayout();

        foreach (var (capsula, esquerdaAntes) in antes)
        {
            if (ReferenceEquals(capsula, arrastada)) continue;
            double diferenca = esquerdaAntes - EsquerdaNaFila(capsula);
            if (Math.Abs(diferenca) < 0.5) continue;
            Desloc(capsula).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(diferenca, 0, TimeSpan.FromMilliseconds(190))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }
    }

    /// <summary>Quando o mouse é solto: a cápsula assenta no lugar com um quiquezinho e volta a balançar.</summary>
    private void SoltarAgarrado()
    {
        if (_arrastado == null) return;
        var capsula = _arrastado;
        _arrastado = null;
        if (!ModoEdicaoWidgets.Ativo || capsula.RenderTransform is not TransformGroup) return;

        var volta = new DoubleAnimation(1, TimeSpan.FromMilliseconds(320)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.9 } };
        Escala(capsula).BeginAnimation(ScaleTransform.ScaleXProperty, volta);
        Escala(capsula).BeginAnimation(ScaleTransform.ScaleYProperty, volta);
        double x = Desloc(capsula).X;
        Desloc(capsula).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        capsula.Effect = null;
        Panel.SetZIndex(capsula, 0);
        Balancar(capsula);
    }

    private void AoSoltarWidget(object sender, MouseButtonEventArgs e)
    {
        if (!ModoEdicaoWidgets.Ativo) return;
        e.Handled = true;
        if (_arrastado == null) return;
        PainelWidgets.ReleaseMouseCapture(); // dispara SoltarAgarrado

        Config.OrdemWidgets = Reordenaveis().Select(c => c.Chave).ToList();
        _configService.Salvar();
        _gerenciador.AplicarTodas(); // as outras barras (outros monitores) seguem a mesma ordem
    }
}
