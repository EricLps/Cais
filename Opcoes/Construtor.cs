using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Models;
using Cais.Widgets;

namespace Cais.Opcoes;

/// <summary>O que a janela de configurações precisa da dock (tudo aplicado ao vivo).</summary>
internal sealed class ContextoConfiguracoes
{
    public required CaisConfig Config { get; init; }
    /// <summary>Reaplica aparência, zoom e widgets na barra.</summary>
    public required Action Aplicar { get; init; }
    public required Action Salvar { get; init; }
    public required Action RecriarIcones { get; init; }
    public required Func<Task> AlterarCidade { get; init; }
    public required Action AbrirPastaDeConfiguracoes { get; init; }
    /// <summary>Esconde a barra do Windows e reserva o espaço dela para a Cais (ou desfaz).</summary>
    public required Action<bool> SubstituirBarraDeTarefas { get; init; }
    /// <summary>Todos os subícones disponíveis (nome e id) para a página de subícones.</summary>
    public required IReadOnlyList<Cais.Widgets.Subicones.Subicone> Subicones { get; init; }
}

/// <summary>Uma opção do menu de marcação. <see cref="AoMudar"/> devolve false para recusar a mudança.</summary>
internal sealed record OpcaoMarcavel(string Nome, bool Marcado, Func<bool, bool> AoMudar);

/// <summary>Monta os controles das páginas (títulos, sliders, interruptores, fichas) no estilo da Cais.</summary>
internal sealed class Construtor
{
    private readonly ContextoConfiguracoes _contexto;
    private readonly StackPanel _destino;
    private readonly Action _recarregar;
    private bool _montando = true;

    public Construtor(ContextoConfiguracoes contexto, StackPanel destino, Action recarregar)
    {
        _contexto = contexto;
        _destino = destino;
        _recarregar = recarregar;
    }

    public ContextoConfiguracoes Contexto => _contexto;
    public CaisConfig Config => _contexto.Config;

    /// <summary>Refaz a página atual (usado quando um controle muda o que deve aparecer).</summary>
    public void Recarregar() => _recarregar();

    public void Concluir() => _montando = false;

    private static Brush Destaque => (Brush)Application.Current.FindResource("PincelDestaque");

    // ---------- textos ----------

    public void TituloDaPagina(string titulo, string descricao)
    {
        _destino.Children.Add(new TextBlock { Text = titulo, FontSize = 24, FontWeight = FontWeights.SemiBold });
        _destino.Children.Add(new TextBlock
        {
            Text = descricao,
            FontSize = 13,
            Foreground = Capsula.TextoApagado,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 6)
        });
    }

    public void Secao(string texto)
    {
        _destino.Children.Add(new TextBlock
        {
            Text = texto,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = Capsula.TextoApagado,
            Margin = new Thickness(0, 22, 0, 6)
        });
    }

    public void Texto(string texto, double tamanho = 13, bool apagado = true)
    {
        _destino.Children.Add(new TextBlock
        {
            Text = texto,
            FontSize = tamanho,
            Foreground = apagado ? Capsula.TextoApagado : Capsula.TextoPrincipal,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4)
        });
    }

    /// <summary>Cartão com título e texto, usado para o que ainda está por vir.</summary>
    public void Cartao(string titulo, string texto, string? selo = null)
    {
        var linha = new DockPanel();
        if (selo != null)
        {
            var etiqueta = new Border
            {
                Child = new TextBlock { Text = selo, FontSize = 11, FontWeight = FontWeights.SemiBold },
                Padding = new Thickness(8, 2, 8, 2),
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(etiqueta, Dock.Right);
            linha.Children.Add(etiqueta);
        }
        linha.Children.Add(new TextBlock { Text = titulo, FontSize = 14, FontWeight = FontWeights.SemiBold });

        var corpo = new StackPanel();
        corpo.Children.Add(linha);
        corpo.Children.Add(new TextBlock
        {
            Text = texto,
            FontSize = 13,
            Foreground = Capsula.TextoApagado,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        });

        _destino.Children.Add(new Border
        {
            Child = corpo,
            Padding = new Thickness(16, 12, 16, 14),
            Margin = new Thickness(0, 6, 0, 0),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.FromArgb(22, 255, 255, 255))
        });
    }

    // ---------- controles ----------

    public void Deslizante(string nome, double valor, double minimo, double maximo, double passo,
        Func<double, string> formatar, Action<double> aoMudar)
    {
        var valorTexto = new TextBlock
        {
            Text = formatar(valor),
            FontSize = 13,
            Foreground = Capsula.TextoApagado,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var cabecalho = new Grid();
        cabecalho.Children.Add(new TextBlock { Text = nome, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
        cabecalho.Children.Add(valorTexto);

        var slider = new Slider
        {
            Style = (Style)Application.Current.FindResource("SliderCais"),
            Minimum = minimo,
            Maximum = maximo,
            Value = valor,
            SmallChange = passo,
            LargeChange = passo * 4,
            Margin = new Thickness(0, 2, 0, 0)
        };
        slider.ValueChanged += (_, e) =>
        {
            double v = Math.Round(e.NewValue / passo) * passo;
            valorTexto.Text = formatar(v);
            if (_montando) return;
            aoMudar(v);
        };
        slider.PreviewMouseLeftButtonUp += (_, _) => _contexto.Salvar();

        var bloco = new StackPanel { Margin = new Thickness(0, 6, 0, 2) };
        bloco.Children.Add(cabecalho);
        bloco.Children.Add(slider);
        _destino.Children.Add(bloco);
    }

    public void Chave(string nome, bool ligado, Action<bool> aoMudar, string? descricao = null, bool habilitada = true)
    {
        var interruptor = CriarInterruptor(ligado, habilitada, v =>
        {
            if (_montando) return;
            aoMudar(v);
            _contexto.Salvar();
        });

        var texto = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texto.Children.Add(new TextBlock { Text = nome, FontSize = 14 });
        if (descricao != null)
        {
            texto.Children.Add(new TextBlock
            {
                Text = descricao,
                FontSize = 12,
                Foreground = Capsula.TextoApagado,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 12, 0)
            });
        }

        var linha = new DockPanel { Margin = new Thickness(0, 8, 0, 4), LastChildFill = true, Opacity = habilitada ? 1 : 0.5 };
        DockPanel.SetDock(interruptor, Dock.Right);
        linha.Children.Add(interruptor);
        linha.Children.Add(texto);
        _destino.Children.Add(linha);
    }

    /// <summary>Linha de fichas (escolha única).</summary>
    public void Fichas(IReadOnlyList<(string Nome, bool Selecionada, Action AoEscolher)> opcoes)
    {
        var fileira = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
        foreach (var (nome, selecionada, aoEscolher) in opcoes)
            fileira.Children.Add(CriarFicha(nome, selecionada, aoEscolher));
        _destino.Children.Add(fileira);
    }

    /// <summary>
    /// Botão que abre um menu com itens marcáveis (várias escolhas). O texto do botão resume o que está marcado.
    /// </summary>
    public void MenuDeMarcacao(string vazio, IReadOnlyList<OpcaoMarcavel> opcoes)
    {
        var marcados = opcoes.Select(o => o.Marcado).ToArray();

        string Resumo()
        {
            var nomes = opcoes.Where((_, i) => marcados[i]).Select(o => o.Nome).ToList();
            return nomes.Count == 0 ? vazio : string.Join(", ", nomes);
        }

        var resumo = new TextBlock { Text = Resumo(), FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis };
        var seta = new TextBlock
        {
            Text = "⌄",
            FontSize = 14,
            Foreground = Capsula.TextoApagado,
            Margin = new Thickness(12, 0, 0, 2)
        };
        DockPanel.SetDock(seta, Dock.Right);
        var linha = new DockPanel { LastChildFill = true };
        linha.Children.Add(seta);
        linha.Children.Add(resumo);

        var normal = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
        var botao = new Border
        {
            Child = linha,
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 6, 0, 4),
            CornerRadius = new CornerRadius(10),
            Cursor = Cursors.Hand,
            Background = normal
        };
        botao.MouseEnter += (_, _) => botao.Background = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255));
        botao.MouseLeave += (_, _) => botao.Background = normal;

        botao.MouseLeftButtonUp += (_, _) =>
        {
            var menu = new ContextMenu
            {
                PlacementTarget = botao,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
                MinWidth = botao.ActualWidth
            };
            for (int i = 0; i < opcoes.Count; i++)
            {
                int indice = i;
                var item = new MenuItem { Header = opcoes[i].Nome, IsCheckable = true, IsChecked = marcados[i], StaysOpenOnClick = true };
                item.Click += (_, _) =>
                {
                    if (opcoes[indice].AoMudar(item.IsChecked))
                    {
                        marcados[indice] = item.IsChecked;
                        resumo.Text = Resumo();
                        _contexto.Salvar();
                    }
                    else
                    {
                        item.IsChecked = marcados[indice]; // recusado: volta ao que estava
                    }
                };
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        };

        _destino.Children.Add(botao);
    }

    /// <summary>Botão discreto (ação única).</summary>
    public void Botao(string texto, Action aoClicar)
    {
        var botao = CriarFicha(texto, false, aoClicar);
        botao.Padding = new Thickness(16, 9, 16, 9);
        botao.HorizontalAlignment = HorizontalAlignment.Left;
        botao.Margin = new Thickness(0, 10, 0, 0);
        _destino.Children.Add(botao);
    }

    private static Border CriarFicha(string texto, bool selecionada, Action aoClicar)
    {
        var normal = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
        var ficha = new Border
        {
            Child = new TextBlock { Text = texto, FontSize = 13 },
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 8),
            CornerRadius = new CornerRadius(14),
            Cursor = Cursors.Hand,
            Background = selecionada ? Destaque : normal
        };
        if (!selecionada)
        {
            ficha.MouseEnter += (_, _) => ficha.Background = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255));
            ficha.MouseLeave += (_, _) => ficha.Background = normal;
        }
        ficha.MouseLeftButtonUp += (_, _) => aoClicar();
        return ficha;
    }

    /// <summary>Interruptor no estilo do sistema: trilho arredondado e bolinha que desliza.</summary>
    private static FrameworkElement CriarInterruptor(bool ligado, bool habilitado, Action<bool> aoMudar)
    {
        var apagado = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
        var bolinha = new Border
        {
            Width = 16, Height = 16, CornerRadius = new CornerRadius(8),
            Background = Brushes.White, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var trilho = new Border
        {
            Width = 42, Height = 24, CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Center,
            Cursor = habilitado ? Cursors.Hand : Cursors.Arrow, Child = bolinha
        };

        void Aplicar()
        {
            trilho.Background = ligado ? Destaque : apagado;
            bolinha.Margin = new Thickness(ligado ? 22 : 4, 0, 0, 0);
        }
        Aplicar();

        if (habilitado)
        {
            trilho.MouseLeftButtonUp += (_, _) =>
            {
                ligado = !ligado;
                Aplicar();
                aoMudar(ligado);
            };
        }
        return trilho;
    }
}
