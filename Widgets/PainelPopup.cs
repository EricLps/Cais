using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>O painel flutuante padrão dos widgets: fundo escuro arredondado, aberto acima do widget e fechado ao clicar fora.</summary>
internal sealed class PainelPopup
{
    private readonly Popup _popup = new()
    {
        StaysOpen = false,
        AllowsTransparency = true,
        Placement = PlacementMode.Top,
        VerticalOffset = -10,
        PopupAnimation = PopupAnimation.Fade
    };

    private CliqueForaService? _cliqueFora;

    public PainelPopup(FrameworkElement alvo)
    {
        _popup.PlacementTarget = alvo;
        _popup.Opened += (_, _) => _cliqueFora = new CliqueForaService(() => _popup.IsOpen = false);
        _popup.Closed += (_, _) => _cliqueFora?.Dispose();
    }

    public bool Aberto => _popup.IsOpen;
    public void Fechar() => _popup.IsOpen = false;

    /// <summary>Abre com o conteúdo dado, ou fecha se já estiver aberto.</summary>
    public void Alternar(Func<UIElement> criarConteudo)
    {
        if (_popup.IsOpen)
        {
            _popup.IsOpen = false;
            return;
        }

        var fundo = new Border
        {
            Child = criarConteudo(),
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(20),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x18, 0x1A, 0x1F)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(12)
        };
        System.Windows.Documents.TextElement.SetFontFamily(fundo, Capsula.Fonte);
        System.Windows.Documents.TextElement.SetForeground(fundo, Capsula.TextoPrincipal);

        _popup.Child = fundo;
        _popup.IsOpen = true;
    }
}
