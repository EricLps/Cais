using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>Temporizador: mostra a contagem na barra; o painel escolhe a duração e inicia, pausa ou zera.</summary>
internal sealed class WidgetTemporizador : Capsula
{
    private static readonly FontFamily Glifos = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    private static readonly Brush Destaque = new SolidColorBrush(Color.FromRgb(255, 159, 10));
    private static readonly int[] Minutos = { 5, 10, 25, 45 };

    private readonly TemporizadorService _tempo;
    private readonly PainelPopup _painel;
    private readonly TextBlock _valor = Texto(18, FontWeights.SemiBold);
    private readonly TextBlock _legenda = Texto(11, cor: TextoApagado);
    private bool _mostrar;

    public WidgetTemporizador(TemporizadorService tempo)
    {
        _tempo = tempo;
        _painel = new PainelPopup(this);
        Cursor = Cursors.Hand;
        Visibility = Visibility.Collapsed;

        var pilha = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 64 };
        pilha.Children.Add(_valor);
        pilha.Children.Add(_legenda);
        Child = pilha;

        MouseLeftButtonUp += (_, e) =>
        {
            _painel.Alternar(CriarPainel);
            e.Handled = true;
        };
        _tempo.Mudou += Atualizar;
    }

    public void Mostrar(bool mostrar)
    {
        _mostrar = mostrar;
        Visibility = mostrar ? Visibility.Visible : Visibility.Collapsed;
        Atualizar();
    }

    private static string Formatar(TimeSpan t)
    {
        int total = (int)Math.Ceiling(Math.Max(0, t.TotalSeconds));
        return total >= 3600 ? $"{total / 3600}:{total % 3600 / 60:00}:{total % 60:00}" : $"{total / 60:00}:{total % 60:00}";
    }

    private void Atualizar()
    {
        if (!_mostrar) return;
        _valor.Text = _tempo.Terminou ? "Pronto" : Formatar(_tempo.Restante);
        _valor.Foreground = _tempo.Terminou ? Destaque : TextoPrincipal;
        _legenda.Text = _tempo.Terminou ? "Toque para zerar" : _tempo.Correndo ? "Temporizador" : "Pausado";
    }

    // ---------- painel ----------

    private UIElement CriarPainel()
    {
        var coluna = new StackPanel { Width = 240 };
        var titulo = Texto(14, FontWeights.SemiBold);
        titulo.Text = "Temporizador";
        coluna.Children.Add(titulo);

        var tempo = Texto(40, FontWeights.Light);
        tempo.HorizontalAlignment = HorizontalAlignment.Center;
        tempo.Margin = new Thickness(0, 10, 0, 6);
        coluna.Children.Add(tempo);

        var duracoes = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        foreach (int minutos in Minutos)
        {
            var texto = Texto(12.5, FontWeights.SemiBold);
            texto.Text = $"{minutos} min";
            bool ativo = Math.Abs(_tempo.Duracao.TotalMinutes - minutos) < 0.01;
            var ficha = new Border
            {
                Child = texto,
                Padding = new Thickness(11, 5, 11, 5),
                Margin = new Thickness(3),
                CornerRadius = new CornerRadius(12),
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromArgb(ativo ? (byte)90 : (byte)32, 255, 255, 255))
            };
            ficha.MouseLeftButtonUp += (_, e) =>
            {
                _tempo.Escolher(TimeSpan.FromMinutes(minutos));
                e.Handled = true;
            };
            duracoes.Children.Add(ficha);
        }
        coluna.Children.Add(duracoes);

        var iniciar = Botao("", 46, _tempo.AlternarIniciarPausar);
        var zerar = Botao("\uE777", 38, _tempo.Zerar);
        var controles = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
        controles.Children.Add(zerar);
        controles.Children.Add(iniciar);
        coluna.Children.Add(controles);

        void Refazer()
        {
            tempo.Text = Formatar(_tempo.Restante);
            ((TextBlock)iniciar.Child).Text = _tempo.Correndo ? "\uE769" : "\uE768";
        }
        Refazer();
        _tempo.Mudou += Refazer;
        coluna.Unloaded += (_, _) => _tempo.Mudou -= Refazer;
        return coluna;
    }

    private static Border Botao(string glifo, double lado, Action aoClicar)
    {
        var botao = new Border
        {
            Width = lado,
            Height = lado,
            CornerRadius = new CornerRadius(lado / 2),
            Margin = new Thickness(6, 0, 6, 0),
            Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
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
        botao.MouseLeftButtonUp += (_, e) =>
        {
            aoClicar();
            e.Handled = true;
        };
        return botao;
    }
}
