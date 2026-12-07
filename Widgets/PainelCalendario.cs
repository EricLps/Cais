using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Cais.Widgets;

/// <summary>Calendário do mês, com navegação para o mês anterior e o próximo. Mostra só as datas (sem eventos).</summary>
internal static class PainelCalendario
{
    private static readonly string[] Semana = { "D", "S", "T", "Q", "Q", "S", "S" };
    private static readonly CultureInfo Cultura = new("pt-BR");

    public static UIElement Criar()
    {
        var raiz = new StackPanel { Width = 266 };
        Montar(raiz, new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
        return raiz;
    }

    private static void Montar(StackPanel raiz, DateTime mes)
    {
        void irPara(DateTime novo) => Montar(raiz, novo);
        raiz.Children.Clear();

        var titulo = new TextBlock
        {
            Text = char.ToUpper(mes.ToString("MMMM", Cultura)[0]) + mes.ToString("MMMM", Cultura)[1..] + " de " + mes.Year,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var cabecalho = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition());
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabecalho.Children.Add(Seta("‹", () => irPara(mes.AddMonths(-1)), 0));
        Grid.SetColumn(titulo, 1);
        cabecalho.Children.Add(titulo);
        cabecalho.Children.Add(Seta("›", () => irPara(mes.AddMonths(1)), 2));
        raiz.Children.Add(cabecalho);

        var grade = new UniformGrid { Columns = 7 };
        foreach (var letra in Semana)
            grade.Children.Add(Celula(letra, apagada: true, hoje: false));

        // A semana começa no domingo: preenche os dias do mês anterior até lá.
        var primeiro = mes.AddDays(-(int)mes.DayOfWeek);
        for (int i = 0; i < 42; i++)
        {
            var dia = primeiro.AddDays(i);
            grade.Children.Add(Celula(dia.Day.ToString(), dia.Month != mes.Month, dia.Date == DateTime.Today));
        }
        raiz.Children.Add(grade);

        var hoje = new TextBlock
        {
            Text = DateTime.Today.ToString("dddd, d 'de' MMMM", Cultura),
            FontSize = 12,
            Opacity = 0.6,
            Margin = new Thickness(0, 10, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        raiz.Children.Add(hoje);
    }

    private static Border Seta(string texto, Action aoClicar, int coluna)
    {
        var seta = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(15),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = new TextBlock { Text = texto, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -3, 0, 0) }
        };
        seta.MouseEnter += (_, _) => seta.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
        seta.MouseLeave += (_, _) => seta.Background = Brushes.Transparent;
        seta.MouseLeftButtonUp += (_, e) =>
        {
            aoClicar();
            e.Handled = true;
        };
        Grid.SetColumn(seta, coluna);
        return seta;
    }

    private static Border Celula(string texto, bool apagada, bool hoje)
    {
        var cor = SystemParameters.WindowGlassColor;
        return new Border
        {
            Width = 36,
            Height = 32,
            CornerRadius = new CornerRadius(16),
            Margin = new Thickness(1),
            Background = hoje ? new SolidColorBrush(Color.FromRgb(cor.R, cor.G, cor.B)) : Brushes.Transparent,
            Child = new TextBlock
            {
                Text = texto,
                FontSize = 13,
                FontWeight = hoje ? FontWeights.Bold : FontWeights.Normal,
                Opacity = apagada ? 0.35 : 1,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }
}
