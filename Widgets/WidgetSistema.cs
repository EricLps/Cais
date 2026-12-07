using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Cais.Services;
using Cais.Widgets.Subicones;

namespace Cais.Widgets;

/// <summary>Conexão de rede e bateria (a bateria só aparece em computadores que têm uma). Clicar abre as configurações.</summary>
internal sealed class WidgetSistema : Capsula
{
    private readonly SistemaService _sistema;
    private readonly StackPanel _conteudo = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private bool _mostrar = true;

    public WidgetSistema(SistemaService sistema)
    {
        _sistema = sistema;
        Cursor = Cursors.Hand;
        Padding = new Thickness(12, 6, 12, 6);
        Child = _conteudo;

        MouseLeftButtonUp += (_, e) =>
        {
            Abrir(_sistema.TemBateria && e.GetPosition(this).X > ActualWidth / 2 ? "ms-settings:batterysaver" : "ms-settings:network");
            e.Handled = true;
        };

        _sistema.Mudou += Montar;
        Montar();
    }

    public void Mostrar(bool mostrar)
    {
        _mostrar = mostrar;
        Visibility = mostrar ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Montar()
    {
        _conteudo.Children.Clear();

        var rede = _sistema.Rede == TipoDeRede.Cabo ? IconesSubicones.Cabo(24) : IconesSubicones.Rede(24);
        rede.Opacity = _sistema.Rede == TipoDeRede.Desconectada ? 0.35 : 1;
        _conteudo.Children.Add(rede);

        string dica = _sistema.Rede switch
        {
            TipoDeRede.Wifi => "Wi-Fi conectado",
            TipoDeRede.Cabo => "Rede cabeada conectada",
            TipoDeRede.Outra => "Conectado",
            _ => "Sem conexão"
        };

        if (_sistema.TemBateria)
        {
            var icone = IconesSubicones.Bateria(_sistema.Porcentagem, _sistema.Carregando, 26);
            icone.Margin = new Thickness(12, 0, 4, 0);
            _conteudo.Children.Add(icone);
            var texto = Texto(13, FontWeights.SemiBold);
            texto.Text = $"{_sistema.Porcentagem}%";
            texto.VerticalAlignment = VerticalAlignment.Center;
            _conteudo.Children.Add(texto);
            dica += $" · Bateria {_sistema.Porcentagem}%{(_sistema.Carregando ? " (carregando)" : "")}";
        }

        ToolTip = dica;
    }

    private static void Abrir(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao abrir '{uri}'", ex);
        }
    }
}
