using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>Uso do processador e da memória, em duas linhas com uma barrinha cada.</summary>
internal sealed class WidgetDesempenho : Capsula
{
    private static readonly Brush Normal = new SolidColorBrush(Color.FromRgb(120, 170, 255));
    private static readonly Brush Alto = new SolidColorBrush(Color.FromRgb(255, 105, 97));

    private sealed class Linha
    {
        public readonly TextBlock Valor = Texto(11.5, FontWeights.SemiBold);
        public readonly Border Preenchimento = new() { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
        public readonly Grid Trilho = new() { Width = 54, Height = 4, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true };
    }

    private readonly DesempenhoService _desempenho;
    private readonly Linha _cpu = new();
    private readonly Linha _ram = new();
    private bool _mostrar;

    public WidgetDesempenho(DesempenhoService desempenho)
    {
        _desempenho = desempenho;
        Visibility = Visibility.Collapsed;
        Padding = new Thickness(12, 5, 12, 5);

        var pilha = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        pilha.Children.Add(Montar("CPU", _cpu));
        pilha.Children.Add(Montar("RAM", _ram));
        Child = pilha;

        _desempenho.Mudou += Atualizar;
    }

    private static UIElement Montar(string nome, Linha linha)
    {
        var rotulo = Texto(10.5, FontWeights.SemiBold, TextoApagado);
        rotulo.Text = nome;
        rotulo.Width = 28;
        linha.Valor.Width = 34;
        linha.Valor.TextAlignment = TextAlignment.Right;
        linha.Valor.Margin = new Thickness(8, 0, 0, 0);

        linha.Trilho.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) });
        linha.Trilho.Children.Add(linha.Preenchimento);

        var fileira = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
        fileira.Children.Add(rotulo);
        fileira.Children.Add(linha.Trilho);
        fileira.Children.Add(linha.Valor);
        return fileira;
    }

    public void Mostrar(bool mostrar)
    {
        _mostrar = mostrar;
        _desempenho.Ativar(mostrar);
        Visibility = mostrar ? Visibility.Visible : Visibility.Collapsed;
        Atualizar();
    }

    private void Atualizar()
    {
        if (!_mostrar) return;
        Pintar(_cpu, _desempenho.Processador);
        Pintar(_ram, _desempenho.Memoria);
        ToolTip = $"Processador {_desempenho.Processador:0}% · Memória {_desempenho.MemoriaUsadaGb:0.0} de {_desempenho.MemoriaTotalGb:0.0} GB";
    }

    private static void Pintar(Linha linha, double percentual)
    {
        linha.Valor.Text = $"{percentual:0}%";
        linha.Preenchimento.Background = percentual >= 85 ? Alto : Normal;
        linha.Preenchimento.Width = linha.Trilho.Width * Math.Clamp(percentual, 0, 100) / 100;
    }
}
