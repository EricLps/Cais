using System.Windows;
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
        PainelWidgets.LostMouseCapture += (_, _) => _arrastado = null;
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

    private void AplicarModoEdicao()
    {
        foreach (var capsula in Reordenaveis())
        {
            if (ModoEdicaoWidgets.Ativo)
            {
                var giro = new RotateTransform();
                capsula.RenderTransformOrigin = new Point(0.5, 0.5);
                capsula.RenderTransform = giro;
                giro.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-1.1, 1.1, TimeSpan.FromMilliseconds(130))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    BeginTime = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 120))
                });
            }
            else
            {
                capsula.RenderTransform = Transform.Identity;
            }
        }
        if (!ModoEdicaoWidgets.Ativo) PainelWidgets.ReleaseMouseCapture();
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
        if (_arrastado != null) PainelWidgets.CaptureMouse();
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
