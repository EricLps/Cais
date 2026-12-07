using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Cais.Widgets;

namespace Cais;

/// <summary>Reorganizar os widgets da barra: arrastar uma cápsula enquanto a página Widgets está aberta.</summary>
public partial class DockWindow
{
    private Capsula? _arrastado;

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

    private static RotateTransform Giro(Capsula c) => (RotateTransform)((TransformGroup)c.RenderTransform).Children[1];
    private static ScaleTransform Escala(Capsula c) => (ScaleTransform)((TransformGroup)c.RenderTransform).Children[0];

    /// <summary>Balanço de "modo de edição": um tremidinho leve, cada cápsula num ritmo ligeiramente diferente.</summary>
    private static void Balancar(Capsula c)
    {
        Giro(c).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-1.1, 1.1, TimeSpan.FromMilliseconds(130))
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
                capsula.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), new RotateTransform() } };
                Balancar(capsula);
            }
            else
            {
                capsula.RenderTransform = Transform.Identity;
                capsula.Effect = null;
                capsula.BeginAnimation(OpacityProperty, null);
                capsula.Opacity = 1;
                Panel.SetZIndex(capsula, 0);
            }
        }
        if (!ModoEdicaoWidgets.Ativo) PainelWidgets.ReleaseMouseCapture();
    }

    /// <summary>Animação de "agarrar": a cápsula cresce, ganha sombra, para de tremer e as outras ficam mais apagadas.</summary>
    private void AnimarAgarrar(Capsula c)
    {
        Panel.SetZIndex(c, 10);
        Giro(c).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120)));
        var cresce = new DoubleAnimation(1.07, TimeSpan.FromMilliseconds(140)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        Escala(c).BeginAnimation(ScaleTransform.ScaleXProperty, cresce);
        Escala(c).BeginAnimation(ScaleTransform.ScaleYProperty, cresce);
        c.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 5, Opacity = 0.55, Color = Colors.Black };
        foreach (var outra in Reordenaveis().Where(o => !ReferenceEquals(o, c)))
            outra.BeginAnimation(OpacityProperty, new DoubleAnimation(0.7, TimeSpan.FromMilliseconds(140)));
    }

    /// <summary>Animação de "soltar": volta ao tamanho com um quiquezinho e a barra toda retoma o balanço.</summary>
    private void AnimarSoltar(Capsula c)
    {
        var volta = new DoubleAnimation(1, TimeSpan.FromMilliseconds(320)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.9 } };
        Escala(c).BeginAnimation(ScaleTransform.ScaleXProperty, volta);
        Escala(c).BeginAnimation(ScaleTransform.ScaleYProperty, volta);
        c.Effect = null;
        Panel.SetZIndex(c, 0);
        Balancar(c);
        foreach (var outra in Reordenaveis().Where(o => !ReferenceEquals(o, c)))
            outra.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
    }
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
        _arrastado = CapsulaSobMouse(e.OriginalSource);
        if (_arrastado != null)
        {
            PainelWidgets.CaptureMouse();
            AnimarAgarrar(_arrastado);
        }
    }

    private void AoMoverWidget(object sender, MouseEventArgs e)
    {
        if (!ModoEdicaoWidgets.Ativo) return;
        e.Handled = true;
        if (_arrastado == null || e.LeftButton != MouseButtonState.Pressed) return;

        double x = e.GetPosition(PainelWidgets).X;
        foreach (var alvo in Reordenaveis().Where(c => c.Visibility == Visibility.Visible && !ReferenceEquals(c, _arrastado)))
        {
            double esquerda = alvo.TranslatePoint(new Point(0, 0), PainelWidgets).X;
            double meio = esquerda + alvo.ActualWidth / 2;
            int de = PainelWidgets.Children.IndexOf(_arrastado);
            int para = PainelWidgets.Children.IndexOf(alvo);
            // só troca quando o mouse passa do meio do vizinho, para não ficar indo e voltando
            bool passou = x >= esquerda && x <= esquerda + alvo.ActualWidth &&
                          ((para > de && x > meio) || (para < de && x < meio));
            if (!passou) continue;

            PainelWidgets.Children.Remove(_arrastado);
            PainelWidgets.Children.Insert(para, _arrastado);
            PainelWidgets.UpdateLayout();
            break;
        }
    }

    private void SoltarAgarrado()
    {
        if (_arrastado == null) return;
        var c = _arrastado;
        _arrastado = null;
        if (ModoEdicaoWidgets.Ativo) AnimarSoltar(c);
    }

    private void AoSoltarWidget(object sender, MouseButtonEventArgs e)
    {
        if (!ModoEdicaoWidgets.Ativo) return;
        e.Handled = true;
        if (_arrastado == null) return;
        _arrastado = null;
        PainelWidgets.ReleaseMouseCapture();

        Config.OrdemWidgets = Reordenaveis().Select(c => c.Chave).ToList();
        _configService.Salvar();
        _gerenciador.AplicarTodas(); // as outras barras (outros monitores) seguem a mesma ordem
    }
}
