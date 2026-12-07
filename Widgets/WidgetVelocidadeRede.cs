using System.Windows;
using System.Windows.Controls;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>Velocidade da internet agora: download em cima, upload embaixo.</summary>
internal sealed class WidgetVelocidadeRede : Capsula
{
    private readonly VelocidadeRedeService _rede;
    private readonly TextBlock _baixando = Texto(12, FontWeights.SemiBold);
    private readonly TextBlock _enviando = Texto(12, FontWeights.SemiBold);
    private bool _mostrar;

    public WidgetVelocidadeRede(VelocidadeRedeService rede)
    {
        _rede = rede;
        Visibility = Visibility.Collapsed;
        Padding = new Thickness(12, 5, 12, 5);

        var pilha = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 78 };
        pilha.Children.Add(_baixando);
        pilha.Children.Add(_enviando);
        Child = pilha;

        _rede.Mudou += Atualizar;
    }

    public void Mostrar(bool mostrar)
    {
        _mostrar = mostrar;
        _rede.Ativar(mostrar);
        Visibility = mostrar ? Visibility.Visible : Visibility.Collapsed;
        Atualizar();
    }

    private void Atualizar()
    {
        if (!_mostrar) return;
        _baixando.Text = "↓ " + Formatar(_rede.Baixando);
        _enviando.Text = "↑ " + Formatar(_rede.Enviando);
        ToolTip = "Velocidade da rede agora (download e upload)";
    }

    internal static string Formatar(double bytesPorSegundo) => bytesPorSegundo switch
    {
        >= 1_048_576 => $"{bytesPorSegundo / 1_048_576:0.0} MB/s",
        >= 1024 => $"{bytesPorSegundo / 1024:0} KB/s",
        _ => $"{bytesPorSegundo:0} B/s"
    };
}
