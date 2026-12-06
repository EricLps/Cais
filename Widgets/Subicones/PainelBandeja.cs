using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets.Subicones;

/// <summary>A lista de ícones da bandeja do Windows, mostrada num popup da Cais.</summary>
internal static class PainelBandeja
{
    /// <summary>Cria o conteúdo do painel; a lista chega depois (a leitura é lenta e roda em segundo plano).</summary>
    public static FrameworkElement Criar(Action fechar)
    {
        var lista = new StackPanel();
        lista.Children.Add(Aviso("Lendo a bandeja…"));

        var rolagem = new ScrollViewer
        {
            Content = lista,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 360,
            MinWidth = 230
        };

        var fundo = new Border
        {
            Child = rolagem,
            Padding = new Thickness(8),
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x18, 0x1A, 0x1F)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(12)
        };
        System.Windows.Documents.TextElement.SetFontFamily(fundo, Capsula.Fonte);
        System.Windows.Documents.TextElement.SetForeground(fundo, Capsula.TextoPrincipal);

        _ = Preencher(lista, fechar);
        return fundo;
    }

    private static async Task Preencher(StackPanel lista, Action fechar)
    {
        lista.Children.Clear();
        if (BarraTarefaService.Substituindo)
        {
            // Com a barra do Windows substituída ela fica em ocultar automático, e o Windows esvazia a bandeja.
            lista.Children.Add(Aviso("Indisponível enquanto a barra do Windows está substituída. Desligue em Configurações > Geral para ver a bandeja."));
            return;
        }

        var itens = await Task.Run(BandejaService.Listar);

        lista.Children.Clear();
        if (itens.Count == 0)
        {
            lista.Children.Add(Aviso("Nenhum ícone encontrado."));
            return;
        }

        bool separou = false;
        foreach (var item in itens)
        {
            if (item.Oculto && !separou && lista.Children.Count > 0)
            {
                lista.Children.Add(new Border { Height = 1, Margin = new Thickness(6, 4, 6, 4), Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) });
                separou = true;
            }
            lista.Children.Add(CriarLinha(item, fechar));
        }
    }

    private static Border CriarLinha(ItemBandeja item, Action fechar)
    {
        var linha = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = new TextBlock { Text = item.Nome, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 300 }
        };
        linha.MouseEnter += (_, _) => linha.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
        linha.MouseLeave += (_, _) => linha.Background = Brushes.Transparent;
        linha.MouseLeftButtonUp += (_, e) =>
        {
            fechar();
            _ = Task.Run(() => BandejaService.Acionar(item));
            e.Handled = true;
        };
        return linha;
    }

    private static TextBlock Aviso(string texto) => new()
    {
        Text = texto,
        FontSize = 12.5,
        Foreground = Capsula.TextoApagado,
        Margin = new Thickness(10, 8, 10, 8),
        TextWrapping = TextWrapping.Wrap,
        MaxWidth = 260
    };
}
