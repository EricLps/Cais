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

    private readonly Run _horaMinuto = new() { FontSize = 30, FontWeight = FontWeights.SemiBold };
    private readonly Run _segundos = new() { FontSize = 17, Foreground = TextoApagado };
    private readonly TextBlock _data = Texto(13, cor: TextoApagado);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public WidgetRelogio()
    {
        var hora = Texto(30);
        hora.Inlines.Add(_horaMinuto);
        hora.Inlines.Add(_segundos);
        hora.LineHeight = 34;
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

    private void Atualizar()
    {
        var agora = DateTime.Now;
        _horaMinuto.Text = agora.ToString("HH:mm");
        _segundos.Text = agora.ToString(":ss");
        _data.Text = $"{Dias[(int)agora.DayOfWeek]}, {agora.Day} de {Meses[agora.Month - 1]}";
    }
}
