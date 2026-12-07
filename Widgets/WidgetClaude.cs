using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>
/// Os limites de uso do Claude: na cápsula, o percentual do limite de 5 horas e quando reinicia. O painel mostra
/// as janelas do plano (sessão e semana) e o gasto, tudo vindo da status line do Claude Code.
/// </summary>
internal sealed class WidgetClaude : Capsula
{
    private static readonly Brush Alerta = new SolidColorBrush(Color.FromRgb(255, 105, 97));
    private static readonly Brush Barra = new SolidColorBrush(Color.FromRgb(120, 170, 255));

    private readonly LimitesClaudeService _limites;
    private readonly PainelPopup _painel;
    private readonly TextBlock _valor = Texto(18, FontWeights.SemiBold);
    private readonly TextBlock _legenda = Texto(11, cor: TextoApagado);
    private bool _mostrar;

    public WidgetClaude(LimitesClaudeService limites)
    {
        _limites = limites;
        _painel = new PainelPopup(this);
        Cursor = Cursors.Hand;
        Visibility = Visibility.Collapsed;

        var pilha = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 78 };
        pilha.Children.Add(_valor);
        pilha.Children.Add(_legenda);
        Child = pilha;

        MouseLeftButtonUp += (_, e) =>
        {
            _painel.Alternar(CriarPainel);
            e.Handled = true;
        };
        _limites.Mudou += Atualizar;
    }

    public void Mostrar(bool mostrar)
    {
        _mostrar = mostrar;
        _limites.Ativar(mostrar);
        Atualizar();
    }

    private void Atualizar()
    {
        Visibility = _mostrar ? Visibility.Visible : Visibility.Collapsed;

        var janela = _limites.CincoHoras;
        if (janela != null && !janela.JaReiniciou)
        {
            _valor.Text = $"{janela.Percentual:0}%";
            _valor.Foreground = janela.Percentual >= 85 ? Alerta : TextoPrincipal;
            _legenda.Text = $"5 h · reinicia em {Falta(janela)}";
        }
        else
        {
            _valor.Text = "—";
            _valor.Foreground = TextoApagado;
            _legenda.Text = janela != null ? "5 h · reiniciou" : "Limites · sem dados";
        }
    }

    // ---------- painel ----------

    private UIElement CriarPainel()
    {
        var coluna = new StackPanel { Width = 280 };
        coluna.Children.Add(Titulo("Limites do plano"));

        bool algum = false;
        foreach (var (nome, janela) in new[] { ("Sessão de 5 horas", _limites.CincoHoras), ("Semana", _limites.Semana) })
        {
            if (janela == null) continue;
            algum = true;
            coluna.Children.Add(LinhaDeLimite(nome, janela.JaReiniciou ? 0 : janela.Percentual,
                janela.JaReiniciou ? "reiniciou" : $"reinicia em {Falta(janela)}"));
        }
        foreach (var (nome, janela) in _limites.PorModelo)
        {
            algum = true;
            coluna.Children.Add(LinhaDeLimite($"Semana · {nome}", janela.JaReiniciou ? 0 : janela.Percentual,
                janela.JaReiniciou ? "reiniciou" : $"reinicia em {Falta(janela)}"));
        }
        if (_limites.Gasto is { } gasto)
        {
            algum = true;
            string detalhe = gasto.Usado != null && gasto.Limite != null ? $"US$ {gasto.Usado:0.00} de {gasto.Limite:0.00}" : "";
            coluna.Children.Add(LinhaDeLimite($"Gasto {Periodo(gasto.Periodo)}", gasto.Percentual, detalhe));
        }
        if (!algum)
        {
            var aviso = Texto(12, cor: TextoApagado);
            aviso.Text = _limites.Aviso ?? "Consultando a conta do Claude…";
            aviso.TextWrapping = TextWrapping.Wrap;
            coluna.Children.Add(aviso);
        }

        if (_limites.Aviso != null)
            coluna.Children.Add(BotaoDeLogin());

        var nota = Texto(11, cor: TextoApagado);
        nota.Text = _limites.AtualizadoEm is { } quando
            ? $"Atualizado às {quando.ToLocalTime():HH:mm}, direto da sua conta."
            : "Os limites vêm da sua conta Claude, usando o login do Claude Code.";
        if (_limites.Aviso != null && algum) nota.Text += " " + _limites.Aviso;
        nota.TextWrapping = TextWrapping.Wrap;
        nota.Margin = new Thickness(0, 4, 0, 0);
        coluna.Children.Add(nota);
        return coluna;
    }

    private UIElement BotaoDeLogin()
    {
        var texto = Texto(12.5, FontWeights.SemiBold);
        texto.Text = "Entrar com o Claude";
        var botao = new Border
        {
            Child = texto,
            Padding = new Thickness(14, 7, 14, 7),
            Margin = new Thickness(0, 10, 0, 0),
            CornerRadius = new CornerRadius(10),
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)),
            Cursor = Cursors.Hand
        };
        botao.MouseLeftButtonUp += (_, e) =>
        {
            _limites.Entrar();
            _painel.Fechar();
            e.Handled = true;
        };
        return botao;
    }

    private static TextBlock Titulo(string texto)
    {
        var titulo = Texto(14, FontWeights.SemiBold);
        titulo.Text = texto;
        titulo.Margin = new Thickness(0, 0, 0, 8);
        return titulo;
    }

    private static StackPanel LinhaDeLimite(string nome, double percentual, string detalhe)
    {
        var cabecalho = new Grid();
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition());
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var rotulo = Texto(13);
        rotulo.Text = nome;
        var valor = Texto(13, FontWeights.SemiBold);
        valor.Text = $"{percentual:0}%";
        Grid.SetColumn(valor, 1);
        cabecalho.Children.Add(rotulo);
        cabecalho.Children.Add(valor);

        var preenchido = new Border
        {
            CornerRadius = new CornerRadius(3),
            Background = percentual >= 85 ? Alerta : Barra,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var trilho = new Grid { Height = 6, Margin = new Thickness(0, 4, 0, 2), ClipToBounds = true };
        trilho.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) });
        trilho.Children.Add(preenchido);
        trilho.SizeChanged += (_, _) => preenchido.Width = trilho.ActualWidth * Math.Clamp(percentual, 0, 100) / 100;

        var linha = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        linha.Children.Add(cabecalho);
        linha.Children.Add(trilho);
        if (detalhe.Length > 0)
        {
            var texto = Texto(11, cor: TextoApagado);
            texto.Text = detalhe;
            linha.Children.Add(texto);
        }
        return linha;
    }

    private static string Periodo(string periodo) => periodo switch
    {
        "daily" => "diário",
        "weekly" => "semanal",
        "monthly" => "mensal",
        _ => ""
    };

    private static string Falta(JanelaDeUso janela)
    {
        var falta = janela.Falta;
        if (falta.TotalDays >= 1) return $"{(int)falta.TotalDays} d {falta.Hours} h";
        if (falta.TotalHours >= 1) return $"{(int)falta.TotalHours} h {falta.Minutes:00} min";
        return $"{Math.Max(1, (int)falta.TotalMinutes)} min";
    }
}
