using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Models;

namespace Cais.Widgets;

/// <summary>
/// Janela de opções de aparência. Cada mudança é aplicada na hora na barra e salva ao soltar o controle.
/// </summary>
internal sealed class JanelaOpcoes : Window
{
    private static JanelaOpcoes? _aberta;

    private readonly CaisConfig _config;
    private readonly Action _aplicar;
    private readonly Action _salvar;
    private readonly Action _recriarIcones;
    private readonly StackPanel _conteudo = new();
    private bool _montando;
    private bool _personalizado;

    /// <summary>Modelos prontos de expansão da barra: (nome, vertical, lateral).</summary>
    private static readonly (string Nome, double Vertical, double Lateral)[] Modelos =
    {
        ("Fixa", 0, 0),
        ("Cobrir o ícone", 1, 1),
        ("Só para cima", 1, 0),
        ("Só para os lados", 0, 1),
    };

    private JanelaOpcoes(CaisConfig config, Action aplicar, Action salvar, Action recriarIcones)
    {
        _config = config;
        _aplicar = aplicar;
        _salvar = salvar;
        _recriarIcones = recriarIcones;

        Title = "Cais — Opções";
        Width = 420;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 720;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1D, 0x22));
        FontFamily = Capsula.Fonte;
        Foreground = Capsula.TextoPrincipal;

        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Padding = new Thickness(24, 18, 24, 22), Child = _conteudo }
        };

        Montar();
        Closed += (_, _) =>
        {
            _salvar();
            _aberta = null;
        };
    }

    public static void Abrir(CaisConfig config, Action aplicar, Action salvar, Action recriarIcones)
    {
        if (_aberta != null)
        {
            if (_aberta.WindowState == WindowState.Minimized) _aberta.WindowState = WindowState.Normal;
            _aberta.Activate();
            return;
        }
        _aberta = new JanelaOpcoes(config, aplicar, salvar, recriarIcones);
        _aberta.Show();
    }

    // ---------- conteúdo ----------

    private void Montar()
    {
        _montando = true;
        _conteudo.Children.Clear();

        Titulo("Ícones");
        Deslizante("Tamanho", _config.TamanhoIcone, 40, 96, 4, v => $"{v:0} px", v =>
        {
            _config.TamanhoIcone = (int)v;
            _recriarIcones();
        });

        Titulo("Zoom ao passar o mouse");
        Chave("Ampliar os ícones", _config.Ampliacao, v =>
        {
            _config.Ampliacao = v;
            _aplicar();
        });
        Deslizante("Força", _config.EscalaAmpliacao, 1.2, 2.2, 0.05, v => $"{v:0.00}x", v =>
        {
            _config.EscalaAmpliacao = v;
            _aplicar();
        });
        Deslizante("Alcance", _config.AlcanceAmpliacao, 1.5, 4, 0.1, v => $"{v:0.0} ícones", v =>
        {
            _config.AlcanceAmpliacao = v;
            _aplicar();
        });
        Deslizante("Balanço", 1.5 - _config.AmortecimentoAmpliacao, 0.5, 1.0, 0.02, v => v < 0.62 ? "seco" : v > 0.9 ? "elástico" : "suave", v =>
        {
            _config.AmortecimentoAmpliacao = 1.5 - v;
            _aplicar();
        });

        Titulo("Barra durante o zoom");
        MontarExpansao();

        Titulo("Barra");
        Deslizante("Opacidade do fundo", _config.OpacidadeBarra, 0.3, 1, 0.05, v => $"{v * 100:0}%", v =>
        {
            _config.OpacidadeBarra = v;
            _aplicar();
        });
        Deslizante("Cantos arredondados", _config.RaioBarra, 0, 32, 1, v => $"{v:0} px", v =>
        {
            _config.RaioBarra = (int)v;
            _aplicar();
        });

        Titulo("Animações");
        Chave("Animar a entrada e a saída dos ícones", _config.AnimarEntradaSaida, v => _config.AnimarEntradaSaida = v);

        var restaurar = new Border
        {
            Child = new TextBlock { Text = "Restaurar padrões", FontSize = 14 },
            Margin = new Thickness(0, 24, 0, 0),
            Padding = new Thickness(16, 9, 16, 9),
            CornerRadius = new CornerRadius(10),
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = Cursors.Hand,
            Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255))
        };
        restaurar.MouseEnter += (_, _) => restaurar.Background = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255));
        restaurar.MouseLeave += (_, _) => restaurar.Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
        restaurar.MouseLeftButtonUp += (_, _) => RestaurarPadroes();
        _conteudo.Children.Add(restaurar);

        _montando = false;
    }

    private int ModeloAtual()
    {
        for (int i = 0; i < Modelos.Length; i++)
        {
            if (Math.Abs(Modelos[i].Vertical - _config.ExpansaoVerticalBarra) < 0.001
                && Math.Abs(Modelos[i].Lateral - _config.ExpansaoLateralBarra) < 0.001)
                return i;
        }
        return -1;
    }

    /// <summary>Escolha entre modelos prontos ou "Personalizada" (dois controles livres).</summary>
    private void MontarExpansao()
    {
        int atual = ModeloAtual();
        bool personalizada = _personalizado || atual < 0;

        var fileira = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
        for (int i = 0; i < Modelos.Length; i++)
        {
            var modelo = Modelos[i];
            fileira.Children.Add(CriarFicha(modelo.Nome, !personalizada && i == atual, () =>
            {
                _personalizado = false;
                _config.ExpansaoVerticalBarra = modelo.Vertical;
                _config.ExpansaoLateralBarra = modelo.Lateral;
                _aplicar();
                _salvar();
                Montar();
            }));
        }
        fileira.Children.Add(CriarFicha("Personalizada", personalizada, () =>
        {
            _personalizado = true;
            Montar();
        }));
        _conteudo.Children.Add(fileira);

        if (!personalizada) return;

        Deslizante("Subir a barra", _config.ExpansaoVerticalBarra, 0, 1.5, 0.05,
            v => v < 0.03 ? "parada" : Math.Abs(v - 1) < 0.03 ? "cobre o ícone" : $"{v * 100:0}%", v =>
            {
                _config.ExpansaoVerticalBarra = v;
                _aplicar();
            });
        Deslizante("Alargar a barra", _config.ExpansaoLateralBarra, 0, 1, 0.05,
            v => v < 0.03 ? "parada" : Math.Abs(v - 1) < 0.03 ? "acomoda tudo" : $"{v * 100:0}%", v =>
            {
                _config.ExpansaoLateralBarra = v;
                _aplicar();
            });
    }

    private static Border CriarFicha(string texto, bool selecionada, Action aoClicar)
    {
        var destaque = (Brush)Application.Current.FindResource("PincelDestaque");
        var ficha = new Border
        {
            Child = new TextBlock { Text = texto, FontSize = 13 },
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 8),
            CornerRadius = new CornerRadius(14),
            Cursor = Cursors.Hand,
            Background = selecionada ? destaque : new SolidColorBrush(Color.FromArgb(30, 255, 255, 255))
        };
        ficha.MouseLeftButtonUp += (_, _) => aoClicar();
        return ficha;
    }

    private void RestaurarPadroes()
    {
        var padrao = new CaisConfig();
        _config.TamanhoIcone = padrao.TamanhoIcone;
        _config.Ampliacao = padrao.Ampliacao;
        _config.EscalaAmpliacao = padrao.EscalaAmpliacao;
        _config.AlcanceAmpliacao = padrao.AlcanceAmpliacao;
        _config.AmortecimentoAmpliacao = padrao.AmortecimentoAmpliacao;
        _config.ExpansaoVerticalBarra = padrao.ExpansaoVerticalBarra;
        _config.ExpansaoLateralBarra = padrao.ExpansaoLateralBarra;
        _personalizado = false;
        _config.OpacidadeBarra = padrao.OpacidadeBarra;
        _config.RaioBarra = padrao.RaioBarra;
        _config.AnimarEntradaSaida = padrao.AnimarEntradaSaida;
        _recriarIcones();
        _aplicar();
        _salvar();
        Montar();
    }

    private void Titulo(string texto)
    {
        _conteudo.Children.Add(new TextBlock
        {
            Text = texto,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = Capsula.TextoApagado,
            Margin = new Thickness(0, _conteudo.Children.Count == 0 ? 0 : 22, 0, 6)
        });
    }

    private void Deslizante(string nome, double valor, double minimo, double maximo, double passo,
        Func<double, string> formatar, Action<double> aoMudar)
    {
        var rotulo = new TextBlock { Text = nome, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        var valorTexto = new TextBlock
        {
            Text = formatar(valor),
            FontSize = 13,
            Foreground = Capsula.TextoApagado,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var cabecalho = new Grid();
        cabecalho.Children.Add(rotulo);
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
        slider.PreviewMouseLeftButtonUp += (_, _) => _salvar();

        var bloco = new StackPanel { Margin = new Thickness(0, 6, 0, 2) };
        bloco.Children.Add(cabecalho);
        bloco.Children.Add(slider);
        _conteudo.Children.Add(bloco);
    }

    private void Chave(string nome, bool ligado, Action<bool> aoMudar)
    {
        var rotulo = new TextBlock { Text = nome, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        var interruptor = CriarInterruptor(ligado, v =>
        {
            if (_montando) return;
            aoMudar(v);
            _salvar();
        });

        var linha = new DockPanel { Margin = new Thickness(0, 8, 0, 4), LastChildFill = true };
        DockPanel.SetDock(interruptor, Dock.Right);
        linha.Children.Add(interruptor);
        linha.Children.Add(rotulo);
        _conteudo.Children.Add(linha);
    }

    /// <summary>Interruptor no estilo do sistema: trilho arredondado e bolinha que desliza.</summary>
    private static FrameworkElement CriarInterruptor(bool ligado, Action<bool> aoMudar)
    {
        var destaque = (Brush)Application.Current.FindResource("PincelDestaque");
        var apagado = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
        var bolinha = new Border
        {
            Width = 16, Height = 16, CornerRadius = new CornerRadius(8),
            Background = Brushes.White, VerticalAlignment = VerticalAlignment.Center
        };
        var trilho = new Border
        {
            Width = 42, Height = 24, CornerRadius = new CornerRadius(12),
            Cursor = Cursors.Hand, Child = bolinha
        };

        void Aplicar()
        {
            trilho.Background = ligado ? destaque : apagado;
            bolinha.Margin = new Thickness(ligado ? 22 : 4, 0, 0, 0);
            bolinha.HorizontalAlignment = HorizontalAlignment.Left;
        }
        Aplicar();

        trilho.MouseLeftButtonUp += (_, _) =>
        {
            ligado = !ligado;
            Aplicar();
            aoMudar(ligado);
        };
        return trilho;
    }
}
