using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>Clima: temperatura atual grande, "Hoje" embaixo e previsão dos próximos 3 dias.</summary>
internal sealed class WidgetClima : Capsula
{
    private static readonly string[] Dias = { "dom", "seg", "ter", "qua", "qui", "sex", "sáb" };

    private readonly ClimaService _clima;
    private readonly StackPanel _raiz = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

    public WidgetClima(ClimaService clima)
    {
        _clima = clima;
        Child = _raiz;
        _clima.Atualizado += Desenhar;
        Desenhar();
    }

    private bool _previsao = true;

    /// <summary>Mostra ou esconde a previsão dos próximos dias (fica só o tempo de agora).</summary>
    public void MostrarPrevisao(bool mostrar)
    {
        if (_previsao == mostrar) return;
        _previsao = mostrar;
        Desenhar();
    }

    private void Desenhar()
    {
        _raiz.Children.Clear();
        var dados = _clima.Atual;

        // ---- bloco do tempo atual ----
        var atual = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        var linha = new StackPanel { Orientation = Orientation.Horizontal };
        if (dados != null)
        {
            var icone = IconesClima.Criar(dados.CodigoAtual, dados.EDia, 28);
            icone.Margin = new Thickness(0, 0, 6, 0);
            icone.VerticalAlignment = VerticalAlignment.Center;
            linha.Children.Add(icone);
        }
        var temperatura = Texto(24, FontWeights.SemiBold);
        temperatura.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        temperatura.LineHeight = 28;
        temperatura.Text = dados == null ? "--°" : Graus(dados.Temperatura);
        linha.Children.Add(temperatura);
        atual.Children.Add(linha);

        var rotulo = Texto(12, cor: TextoApagado);
        rotulo.Text = "Hoje";
        rotulo.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        rotulo.LineHeight = 14;
        atual.Children.Add(rotulo);
        _raiz.Children.Add(atual);

        // ---- próximos dias ----
        if (dados == null || !_previsao) return;
        foreach (var dia in dados.Dias)
        {
            var coluna = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(7, 0, 7, 0) };

            var nome = Texto(12, cor: TextoApagado);
            nome.Text = Dias[(int)dia.Data.DayOfWeek];
            nome.HorizontalAlignment = HorizontalAlignment.Center;
            coluna.Children.Add(nome);

            var icone = IconesClima.Criar(dia.Codigo, true, 22);
            icone.Margin = new Thickness(0, 1, 0, 1);
            icone.HorizontalAlignment = HorizontalAlignment.Center;
            coluna.Children.Add(icone);

            var temps = Texto(12.5);
            temps.HorizontalAlignment = HorizontalAlignment.Center;
            temps.Inlines.Add(new System.Windows.Documents.Run(Graus(dia.Maxima)) { FontWeight = FontWeights.Bold });
            temps.Inlines.Add(new System.Windows.Documents.Run(" " + Graus(dia.Minima)) { Foreground = TextoApagado });
            coluna.Children.Add(temps);

            _raiz.Children.Add(coluna);
        }

        ToolTip = $"{dados.Cidade} — atualizado às {dados.AtualizadoEm:HH:mm}";
    }

    private static string Graus(double valor) =>
        Math.Round(valor).ToString("0", CultureInfo.InvariantCulture) + "°";
}
