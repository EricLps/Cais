using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>
/// A música que está tocando: uma cápsula com capa, título e artista. Ao clicar, abre um painel
/// com a capa grande e os controles de anterior, play/pausa e próxima.
/// </summary>
internal sealed class WidgetMidia : Capsula
{
    private static readonly FontFamily Glifos = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    private readonly MidiaService _midia;
    private readonly Popup _painel = new()
    {
        StaysOpen = false,
        AllowsTransparency = true,
        Placement = PlacementMode.Top,
        VerticalOffset = -10,
        PopupAnimation = PopupAnimation.Fade
    };

    private readonly Border _capa = new() { Width = 34, Height = 34, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 10, 0) };
    private readonly TextBlock _titulo = Texto(12.5, FontWeights.SemiBold);
    private readonly TextBlock _artista = Texto(11, cor: TextoApagado);

    private CliqueForaService? _cliqueFora;
    private bool _mostrar = true;

    public WidgetMidia(MidiaService midia)
    {
        _midia = midia;
        Cursor = Cursors.Hand;
        Padding = new Thickness(8, 6, 14, 6);
        _painel.PlacementTarget = this;
        _painel.Opened += (_, _) => _cliqueFora = new CliqueForaService(() => _painel.IsOpen = false);
        _painel.Closed += (_, _) => _cliqueFora?.Dispose();

        _titulo.TextTrimming = TextTrimming.CharacterEllipsis;
        _artista.TextTrimming = TextTrimming.CharacterEllipsis;
        var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 140 };
        textos.Children.Add(_titulo);
        textos.Children.Add(_artista);

        var conteudo = new StackPanel { Orientation = Orientation.Horizontal };
        conteudo.Children.Add(_capa);
        conteudo.Children.Add(textos);
        Child = conteudo;

        MouseLeftButtonUp += (_, e) =>
        {
            AbrirOuFecharPainel();
            e.Handled = true;
        };

        _midia.Mudou += Atualizar;
        Atualizar();
    }

    /// <summary>Liga ou desliga o widget pela configuração (ele também some quando nada está tocando).</summary>
    public void Mostrar(bool mostrar)
    {
        _mostrar = mostrar;
        Atualizar();
    }

    private void Atualizar()
    {
        Visibility = _mostrar && _midia.Disponivel ? Visibility.Visible : Visibility.Collapsed;
        if (Visibility != Visibility.Visible)
        {
            _painel.IsOpen = false;
            return;
        }

        _titulo.Text = _midia.Titulo;
        _artista.Text = _midia.Artista;
        _artista.Visibility = _midia.Artista.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        PintarCapa(_capa, _midia.Capa);
    }

    private static void PintarCapa(Border alvo, ImageSource? imagem)
    {
        alvo.Background = imagem != null
            ? new ImageBrush(imagem) { Stretch = Stretch.UniformToFill }
            : new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
    }

    // ---------- painel ----------

    private void AbrirOuFecharPainel()
    {
        if (_painel.IsOpen)
        {
            _painel.IsOpen = false;
            return;
        }

        var capa = new Border { Width = 168, Height = 168, CornerRadius = new CornerRadius(14), HorizontalAlignment = HorizontalAlignment.Center };
        PintarCapa(capa, _midia.Capa);

        var titulo = Texto(15, FontWeights.SemiBold);
        titulo.Text = _midia.Titulo;
        titulo.TextAlignment = TextAlignment.Center;
        titulo.TextTrimming = TextTrimming.CharacterEllipsis;
        titulo.Margin = new Thickness(0, 12, 0, 0);

        var artista = Texto(12.5, cor: TextoApagado);
        artista.Text = _midia.Artista;
        artista.TextAlignment = TextAlignment.Center;
        artista.TextTrimming = TextTrimming.CharacterEllipsis;

        var botaoPlay = CriarBotao(_midia.Tocando ? "" : "", 46, _midia.AlternarPlayPausa);
        var controles = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
        controles.Children.Add(CriarBotao("", 38, _midia.Anterior));
        controles.Children.Add(botaoPlay);
        controles.Children.Add(CriarBotao("", 38, _midia.Proxima));

        var coluna = new StackPanel { Width = 200 };
        coluna.Children.Add(capa);
        coluna.Children.Add(titulo);
        coluna.Children.Add(artista);
        coluna.Children.Add(controles);

        var fundo = new Border
        {
            Child = coluna,
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(20),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x18, 0x1A, 0x1F)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(12)
        };
        System.Windows.Documents.TextElement.SetFontFamily(fundo, Fonte);
        System.Windows.Documents.TextElement.SetForeground(fundo, TextoPrincipal);

        // O painel acompanha a faixa enquanto está aberto.
        void Refazer()
        {
            titulo.Text = _midia.Titulo;
            artista.Text = _midia.Artista;
            PintarCapa(capa, _midia.Capa);
            ((TextBlock)botaoPlay.Child).Text = _midia.Tocando ? "" : "";
        }
        _midia.Mudou += Refazer;
        _painel.Closed += (_, _) => _midia.Mudou -= Refazer;

        _painel.Child = fundo;
        _painel.IsOpen = true;
    }

    private static Border CriarBotao(string glifo, double lado, Action aoClicar)
    {
        var botao = new Border
        {
            Width = lado,
            Height = lado,
            CornerRadius = new CornerRadius(lado / 2),
            Margin = new Thickness(4, 0, 4, 0),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = glifo,
                FontFamily = Glifos,
                FontSize = lado * 0.42,
                Foreground = TextoPrincipal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        botao.MouseEnter += (_, _) => botao.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
        botao.MouseLeave += (_, _) => botao.Background = Brushes.Transparent;
        botao.MouseLeftButtonUp += (_, e) =>
        {
            aoClicar();
            e.Handled = true;
        };
        return botao;
    }
}
