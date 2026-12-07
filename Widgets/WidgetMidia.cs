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

    private readonly TextBlock _quantidade = Texto(11, FontWeights.SemiBold);
    private readonly Border _selo = new()
    {
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(6, 1, 6, 1),
        Margin = new Thickness(8, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Background = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)),
        Visibility = Visibility.Collapsed
    };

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
        _selo.Child = _quantidade;
        conteudo.Children.Add(_selo);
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
        var principal = _midia.Principal;
        Visibility = _mostrar && principal != null ? Visibility.Visible : Visibility.Collapsed;
        if (Visibility != Visibility.Visible || principal == null)
        {
            _painel.IsOpen = false;
            return;
        }

        _titulo.Text = principal.Titulo;
        _artista.Text = principal.Artista;
        _artista.Visibility = principal.Artista.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        PintarCapa(_capa, principal.Capa);

        // Mais de uma fonte (música e vídeo, por exemplo): o selo avisa que há mais para controlar no painel.
        int outras = _midia.Sessoes.Count - 1;
        _selo.Visibility = outras > 0 ? Visibility.Visible : Visibility.Collapsed;
        _quantidade.Text = $"+{outras}";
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

        var lista = new StackPanel { Width = 300 };
        var fundo = new Border
        {
            Child = lista,
            Padding = new Thickness(16, 12, 16, 12),
            CornerRadius = new CornerRadius(20),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x18, 0x1A, 0x1F)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(12)
        };
        System.Windows.Documents.TextElement.SetFontFamily(fundo, Fonte);
        System.Windows.Documents.TextElement.SetForeground(fundo, TextoPrincipal);

        // O painel acompanha as fontes enquanto está aberto (faixa nova, play/pausa, app que abre ou fecha).
        void Refazer()
        {
            lista.Children.Clear();
            var fontes = _midia.Sessoes;
            if (fontes.Count == 0)
            {
                _painel.IsOpen = false;
                return;
            }
            for (int i = 0; i < fontes.Count; i++)
            {
                if (i > 0)
                    lista.Children.Add(new Border { Height = 1, Margin = new Thickness(0, 10, 0, 10), Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)) });
                lista.Children.Add(CriarLinhaDaFonte(fontes[i]));
            }
        }
        Refazer();
        _midia.Mudou += Refazer;
        _painel.Closed += (_, _) => _midia.Mudou -= Refazer;

        _painel.Child = fundo;
        _painel.IsOpen = true;
    }

    /// <summary>Capa, faixa, app de origem e os controles de uma fonte de mídia.</summary>
    private static UIElement CriarLinhaDaFonte(SessaoMidia fonte)
    {
        var capa = new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 12, 0) };
        PintarCapa(capa, fonte.Capa);

        var origem = Texto(11, cor: TextoApagado);
        origem.Text = fonte.Tocando ? $"{fonte.Aplicativo} · tocando" : $"{fonte.Aplicativo} · pausado";
        var titulo = Texto(13.5, FontWeights.SemiBold);
        titulo.Text = fonte.Titulo;
        titulo.TextTrimming = TextTrimming.CharacterEllipsis;
        var artista = Texto(12, cor: TextoApagado);
        artista.Text = fonte.Artista;
        artista.TextTrimming = TextTrimming.CharacterEllipsis;
        artista.Visibility = fonte.Artista.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        var controles = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-4, 4, 0, 0) };
        controles.Children.Add(CriarBotao("\uE892", 30, fonte.Anterior));
        controles.Children.Add(CriarBotao(fonte.Tocando ? "\uE769" : "\uE768", 34, fonte.AlternarPlayPausa));
        controles.Children.Add(CriarBotao("\uE893", 30, fonte.Proxima));

        var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textos.Children.Add(origem);
        textos.Children.Add(titulo);
        textos.Children.Add(artista);
        textos.Children.Add(controles);

        var linha = new DockPanel();
        DockPanel.SetDock(capa, Dock.Left);
        linha.Children.Add(capa);
        linha.Children.Add(textos);
        return linha;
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
