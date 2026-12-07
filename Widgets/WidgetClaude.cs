using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>O consumo local do Claude Code (tokens): total das últimas 5 horas na cápsula e o detalhe no painel.</summary>
internal sealed class WidgetClaude : Capsula
{
    private readonly ClaudeUsoService _uso;
    private readonly PainelPopup _painel;
    private readonly TextBlock _valor = Texto(18, FontWeights.SemiBold);
    private readonly TextBlock _legenda = Texto(11, cor: TextoApagado);
    private bool _mostrar;

    public WidgetClaude(ClaudeUsoService uso)
    {
        _uso = uso;
        _painel = new PainelPopup(this);
        Cursor = Cursors.Hand;
        Visibility = Visibility.Collapsed;

        _legenda.Text = "Claude · 5 h";
        var pilha = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 70 };
        pilha.Children.Add(_valor);
        pilha.Children.Add(_legenda);
        Child = pilha;

        MouseLeftButtonUp += (_, e) =>
        {
            _painel.Alternar(CriarPainel);
            e.Handled = true;
        };
        _uso.Mudou += Atualizar;
    }

    public void Mostrar(bool mostrar)
    {
        _mostrar = mostrar;
        _uso.Ativar(mostrar);
        Atualizar();
    }

    private void Atualizar()
    {
        Visibility = _mostrar && _uso.Disponivel ? Visibility.Visible : Visibility.Collapsed;
        _valor.Text = Formatar(_uso.Ultimas5Horas);
    }

    private UIElement CriarPainel()
    {
        var coluna = new StackPanel { Width = 250 };
        var titulo = Texto(15, FontWeights.SemiBold);
        titulo.Text = "Uso do Claude neste computador";
        titulo.Margin = new Thickness(0, 0, 0, 10);
        coluna.Children.Add(titulo);

        coluna.Children.Add(Linha("Últimas 5 horas", _uso.Ultimas5Horas));
        coluna.Children.Add(Linha("Hoje", _uso.Hoje));
        coluna.Children.Add(Linha("Últimos 7 dias", _uso.Ultimos7Dias));

        var nota = Texto(11, cor: TextoApagado);
        nota.Text = "Tokens de entrada, saída e criação de cache lidos dos registros do Claude Code. A cota do plano não aparece aqui: ela só existe nos servidores da Anthropic.";
        nota.TextWrapping = TextWrapping.Wrap;
        nota.Margin = new Thickness(0, 12, 0, 0);
        coluna.Children.Add(nota);
        return coluna;
    }

    private static Grid Linha(string nome, long tokens)
    {
        var linha = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        linha.ColumnDefinitions.Add(new ColumnDefinition());
        linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var rotulo = Texto(13, cor: TextoApagado);
        rotulo.Text = nome;
        var valor = Texto(13, FontWeights.SemiBold);
        valor.Text = Formatar(tokens);
        Grid.SetColumn(valor, 1);
        linha.Children.Add(rotulo);
        linha.Children.Add(valor);
        return linha;
    }

    private static string Formatar(long tokens) => tokens switch
    {
        >= 1_000_000 => $"{tokens / 1_000_000.0:0.0} mi",
        >= 1_000 => $"{tokens / 1_000.0:0.#} mil",
        _ => tokens.ToString()
    };
}
