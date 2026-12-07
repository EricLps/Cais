using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;

namespace Cais.Widgets;

/// <summary>Relógio: "01:27" grande com ":03" menor e apagado, e a data em pt-BR embaixo.</summary>
internal sealed class WidgetRelogio : Capsula
{
    private static readonly string[] Dias = { "dom.", "seg.", "ter.", "qua.", "qui.", "sex.", "sáb." };
    private static readonly string[] Meses = { "jan.", "fev.", "mar.", "abr.", "mai.", "jun.", "jul.", "ago.", "set.", "out.", "nov.", "dez." };

    private readonly Run _horaMinuto = new() { FontSize = 26, FontWeight = FontWeights.SemiBold };
    private readonly Run _segundos = new() { FontSize = 15, Foreground = TextoApagado };
    private readonly TextBlock _data = Texto(12, cor: TextoApagado);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public WidgetRelogio()
    {
        var hora = Texto(26);
        hora.Inlines.Add(_horaMinuto);
        hora.Inlines.Add(_segundos);
        hora.LineHeight = 30;
        hora.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;

        var pilha = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 108 };
        pilha.Children.Add(hora);
        pilha.Children.Add(_data);
        Child = pilha;

        Cursor = System.Windows.Input.Cursors.Hand;
        var painel = new PainelPopup(this);
        MouseLeftButtonUp += (_, e) =>
        {
            painel.Alternar(PainelCalendario.Criar);
            e.Handled = true;
        };

        Atualizar();
        _timer.Tick += (_, _) => Atualizar();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    private bool _segundosVisiveis = true, _dataVisivel = true, _24Horas = true;

    /// <summary>Aplica as opções do relógio da configuração.</summary>
    public void Configurar(bool segundos, bool data, bool horas24)
    {
        _segundosVisiveis = segundos;
        _dataVisivel = data;
        _24Horas = horas24;
        Atualizar();
    }

    private void Atualizar()
    {
        var agora = DateTime.Now;
        _horaMinuto.Text = agora.ToString(_24Horas ? "HH:mm" : "h:mm");
        _segundos.Text = _segundosVisiveis ? agora.ToString(":ss") + (_24Horas ? "" : agora.ToString(" tt", System.Globalization.CultureInfo.InvariantCulture)) : "";
        _data.Visibility = _dataVisivel ? Visibility.Visible : Visibility.Collapsed;
        _data.Text = $"{Dias[(int)agora.DayOfWeek]}, {agora.Day} de {Meses[agora.Month - 1]}";
    }
}
