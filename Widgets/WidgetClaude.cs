using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>
/// O uso do Claude: na cápsula, o percentual do limite de 5 horas e quando reinicia (ou, sem esses dados,
/// os tokens locais). O painel mostra as janelas do plano, o gasto e o consumo deste computador.
/// </summary>
internal sealed class WidgetClaude : Capsula
{
    private static readonly Brush Alerta = new SolidColorBrush(Color.FromRgb(255, 105, 97));
    private static readonly Brush Barra = new SolidColorBrush(Color.FromRgb(120, 170, 255));

    private readonly ClaudeUsoService _uso;
    private readonly LimitesClaudeService _limites;
    private readonly PainelPopup _painel;
    private readonly TextBlock _valor = Texto(18, FontWeights.SemiBold);
    private readonly TextBlock _legenda = Texto(11, cor: TextoApagado);
    private bool _mostrar;

    public WidgetClaude(ClaudeUsoService uso, LimitesClaudeService limites)
    {
        _uso = uso;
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
        _uso.Mudou += Atualizar;
        _limites.Mudou += Atualizar;
    }

    public void Mostrar(bool mostrar)
    {
        _mostrar = mostrar;
        _uso.Ativar(mostrar);
        _limites.Ativar(mostrar);
        Atualizar();
    }

    private void Atualizar()
    {
        Visibility = _mostrar && (_limites.Disponivel || _uso.Disponivel) ? Visibility.Visible : Visibility.Collapsed;

        var janela = _limites.CincoHoras;
        if (janela != null && !janela.JaReiniciou)
        {
            _valor.Text = $"{janela.Percentual:0}%";
            _valor.Foreground = janela.Percentual >= 85 ? Alerta : TextoPrincipal;
            _legenda.Text = $"5 h · reinicia em {Falta(janela)}";
        }
        else
        {
            _valor.Text = Formatar(_uso.Ultimas5Horas);
            _valor.Foreground = TextoPrincipal;
            _legenda.Text = "Claude · 5 h";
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
        if (_limites.Gasto is { } gasto)
        {
            algum = true;
            string detalhe = gasto.Usado != null && gasto.Limite != null ? $"US$ {gasto.Usado:0.00} de {gasto.Limite:0.00}" : "";
            coluna.Children.Add(LinhaDeLimite($"Gasto {Periodo(gasto.Periodo)}", gasto.Percentual, detalhe));
        }
        if (!algum)
        {
            var aviso = Texto(12, cor: TextoApagado);
            aviso.Text = "Ainda sem dados. Eles chegam depois da primeira resposta do Claude Code em uma sessão (planos Pro, Max ou Ultra).";
            aviso.TextWrapping = TextWrapping.Wrap;
            coluna.Children.Add(aviso);
        }

        var separador = new Border { Height = 1, Margin = new Thickness(0, 12, 0, 10), Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) };
        coluna.Children.Add(separador);
        coluna.Children.Add(Titulo("Tokens neste computador"));
        coluna.Children.Add(LinhaSimples("Últimas 5 horas", Formatar(_uso.Ultimas5Horas)));
        coluna.Children.Add(LinhaSimples("Hoje", Formatar(_uso.Hoje)));
        coluna.Children.Add(LinhaSimples("Últimos 7 dias", Formatar(_uso.Ultimos7Dias)));

        var nota = Texto(11, cor: TextoApagado);
        nota.Text = _limites.AtualizadoEm is { } quando
            ? $"Limites atualizados {quando.ToLocalTime():dd/MM HH:mm}, pelo Claude Code. O plano não informa limite por modelo."
            : "Os limites vêm da status line do Claude Code. O plano não informa limite por modelo.";
        nota.TextWrapping = TextWrapping.Wrap;
        nota.Margin = new Thickness(0, 10, 0, 0);
        coluna.Children.Add(nota);
        return coluna;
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

    private static Grid LinhaSimples(string nome, string valor)
    {
        var linha = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        linha.ColumnDefinitions.Add(new ColumnDefinition());
        linha.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var rotulo = Texto(12.5, cor: TextoApagado);
        rotulo.Text = nome;
        var numero = Texto(12.5, FontWeights.SemiBold);
        numero.Text = valor;
        Grid.SetColumn(numero, 1);
        linha.Children.Add(rotulo);
        linha.Children.Add(numero);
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

    private static string Formatar(long tokens) => tokens switch
    {
        >= 1_000_000 => $"{tokens / 1_000_000.0:0.0} mi",
        >= 1_000 => $"{tokens / 1_000.0:0.#} mil",
        _ => tokens.ToString()
    };
}
