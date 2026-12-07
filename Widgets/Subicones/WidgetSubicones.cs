using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Models;
using Cais.Services;

namespace Cais.Widgets.Subicones;

/// <summary>
/// Os subícones na barra: ou uma fileira de mini ícones, ou um botão que abre um painel com todos.
/// </summary>
internal sealed class WidgetSubicones : Capsula
{
    private const double TamanhoIcone = 20;

    private readonly Func<List<Subicone>> _escolhidos;
    private readonly Popup _painel = new()
    {
        StaysOpen = false,
        AllowsTransparency = true,
        Placement = PlacementMode.Top,
        VerticalOffset = -10,
        PopupAnimation = PopupAnimation.Fade
    };

    private readonly Popup _proprio = new()
    {
        StaysOpen = false,
        AllowsTransparency = true,
        Placement = PlacementMode.Top,
        VerticalOffset = -10,
        PopupAnimation = PopupAnimation.Fade
    };

    private CliqueForaService? _cliqueForaPainel;
    private CliqueForaService? _cliqueForaProprio;
    private List<Subicone> _itens = new();
    private ModoSubicones _modo = ModoSubicones.Fileira;
    private readonly List<(Subicone Subicone, Border Botao)> _botoes = new();

    public WidgetSubicones(Func<List<Subicone>> escolhidos)
    {
        _escolhidos = escolhidos;
        Padding = new Thickness(8, 6, 8, 6);
        _painel.PlacementTarget = this;
        _painel.Opened += (_, _) => _cliqueForaPainel = new CliqueForaService(() => _painel.IsOpen = false);
        _painel.Closed += (_, _) => _cliqueForaPainel?.Dispose();
        _proprio.Opened += (_, _) => _cliqueForaProprio = new CliqueForaService(() => _proprio.IsOpen = false);
        _proprio.Closed += (_, _) => _cliqueForaProprio?.Dispose();
    }

    /// <summary>Refaz o widget com a lista e o modo atuais da configuração.</summary>
    public void Atualizar(ModoSubicones modo, bool ligado = true)
    {
        foreach (var (subicone, _) in _botoes)
            subicone.Mudou -= AoMudarSubicone;
        _botoes.Clear();
        _painel.IsOpen = false;
        _proprio.IsOpen = false;

        _modo = modo;
        _itens = ligado ? _escolhidos() : new List<Subicone>();
        Visibility = _itens.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (_itens.Count == 0) return;

        foreach (var subicone in _itens)
            subicone.Mudou += AoMudarSubicone;

        if (modo == ModoSubicones.Fileira)
            MontarFileira();
        else
            MontarBotaoDoPainel();
    }

    // ---------- fileira ----------

    private void MontarFileira()
    {
        var fileira = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var subicone in _itens)
        {
            var botao = CriarBotao(subicone, 36);
            _botoes.Add((subicone, botao));
            fileira.Children.Add(botao);
        }
        Child = fileira;
    }

    private Border CriarBotao(Subicone subicone, double lado)
    {
        var botao = new Border
        {
            Width = lado,
            Height = lado,
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(1, 0, 1, 0),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = subicone.CriarIcone(TamanhoIcone),
            ToolTip = subicone.Dica
        };
        botao.MouseEnter += (_, _) => botao.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
        botao.MouseLeave += (_, _) => botao.Background = Brushes.Transparent;
        botao.MouseLeftButtonUp += (_, e) =>
        {
            if (!AbrirPainelProprio(subicone, botao)) subicone.Acionar();
            e.Handled = true;
        };
        return botao;
    }

    // ---------- painel ----------

    private void MontarBotaoDoPainel()
    {
        var botao = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = IconesSubicones.Grade(TamanhoIcone),
            ToolTip = "Atalhos"
        };
        botao.MouseEnter += (_, _) => botao.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
        botao.MouseLeave += (_, _) => botao.Background = Brushes.Transparent;
        botao.MouseLeftButtonUp += (_, e) =>
        {
            AbrirOuFecharPainel();
            e.Handled = true;
        };
        Child = botao;
    }

    private void AbrirOuFecharPainel()
    {
        if (_painel.IsOpen)
        {
            _painel.IsOpen = false;
            return;
        }

        _botoes.Clear();
        var grade = new UniformGrid { Columns = Math.Min(3, _itens.Count) };
        foreach (var subicone in _itens)
        {
            var ladrilho = CriarLadrilho(subicone);
            _botoes.Add((subicone, ladrilho));
            grade.Children.Add(ladrilho);
        }

        var fundo = new Border
        {
            Child = grade,
            Padding = new Thickness(10),
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x18, 0x1A, 0x1F)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(12) // folga para a sombra/transparência do popup
        };
        TextElement.SetFontFamily(fundo, Fonte);
        TextElement.SetForeground(fundo, TextoPrincipal);
        _painel.Child = fundo;
        _painel.IsOpen = true;
    }

    private Border CriarLadrilho(Subicone subicone)
    {
        var conteudo = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        conteudo.Children.Add(new ContentControl { Content = subicone.CriarIcone(26), HorizontalAlignment = HorizontalAlignment.Center });
        conteudo.Children.Add(new TextBlock
        {
            Text = subicone.Nome,
            FontSize = 11.5,
            Foreground = TextoApagado,
            Margin = new Thickness(0, 6, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center
        });

        var ladrilho = new Border
        {
            Width = 84,
            Height = 76,
            CornerRadius = new CornerRadius(12),
            Margin = new Thickness(2),
            Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)),
            Cursor = Cursors.Hand,
            Padding = new Thickness(0, 12, 0, 0),
            Child = conteudo,
            ToolTip = subicone.Dica
        };
        ladrilho.MouseEnter += (_, _) => ladrilho.Background = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255));
        ladrilho.MouseLeave += (_, _) => ladrilho.Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
        ladrilho.MouseLeftButtonUp += (_, e) =>
        {
            if (AbrirPainelProprio(subicone, this))
            {
                _painel.IsOpen = false;
            }
            else
            {
                subicone.Acionar();
                if (subicone.FechaPainelAoAcionar) _painel.IsOpen = false;
            }
            e.Handled = true;
        };
        return ladrilho;
    }

    /// <summary>Subícones com painel próprio (a bandeja) abrem um popup ancorado no botão clicado.</summary>
    private bool AbrirPainelProprio(Subicone subicone, FrameworkElement ancora)
    {
        var conteudo = subicone.CriarPainelProprio(() => _proprio.IsOpen = false);
        if (conteudo == null) return false;

        _proprio.IsOpen = false;
        _proprio.PlacementTarget = ancora;
        _proprio.Child = conteudo;
        _proprio.IsOpen = true;
        return true;
    }

    // ---------- estado ----------

    /// <summary>Um subícone mudou de estado: refaz o ícone e a dica dele.</summary>
    private void AoMudarSubicone()
    {
        foreach (var (subicone, botao) in _botoes)
        {
            botao.ToolTip = subicone.Dica;
            if (_modo == ModoSubicones.Fileira)
            {
                botao.Child = subicone.CriarIcone(TamanhoIcone);
            }
            else if (botao.Child is StackPanel conteudo && conteudo.Children[0] is ContentControl icone)
            {
                icone.Content = subicone.CriarIcone(26);
            }
        }
    }
}
