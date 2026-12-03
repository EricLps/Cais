using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>
/// Volume master: ícone de alto-falante + porcentagem. Rolar muda o volume, clique do meio alterna o mudo,
/// clique esquerdo abre o EarTrumpet e o botão direito lista os apps tocando áudio com um slider cada.
/// </summary>
internal sealed class WidgetVolume : Capsula
{
    private readonly VolumeService _volume;
    private readonly TextBlock _percentual = Texto(16, FontWeights.SemiBold);
    private readonly Path _onda1 = Onda("M15,9 Q17.5,12 15,15");
    private readonly Path _onda2 = Onda("M17.5,6.5 Q22,12 17.5,17.5");
    private readonly Path _xis = Onda("M16,9 L21,15 M21,9 L16,15", new SolidColorBrush(Color.FromRgb(255, 105, 97)));

    /// <summary>Clique esquerdo: o dono decide como abrir o EarTrumpet.</summary>
    public event Action? AbrirMixerSolicitado;
    public event Action? ConfigurarAtalhoSolicitado;

    public WidgetVolume(VolumeService volume)
    {
        _volume = volume;
        Cursor = Cursors.Hand;
        Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));

        var corpo = new Path
        {
            Data = Geometry.Parse("M3,9 H7 L12,5 V19 L7,15 H3 Z"),
            Fill = TextoPrincipal
        };
        var tela = new Canvas { Width = 24, Height = 24 };
        tela.Children.Add(corpo);
        tela.Children.Add(_onda1);
        tela.Children.Add(_onda2);
        tela.Children.Add(_xis);
        var icone = new Viewbox { Width = 26, Height = 26, Child = tela, Margin = new Thickness(0, 0, 8, 0) };

        _percentual.MinWidth = 44;
        _percentual.VerticalAlignment = VerticalAlignment.Center;

        var linha = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        linha.Children.Add(icone);
        linha.Children.Add(_percentual);
        Child = linha;

        ToolTip = "Volume — rolar muda, clique do meio silencia, clique abre o EarTrumpet";

        MouseWheel += AoRolar;
        MouseUp += AoSoltar;
        ContextMenuOpening += (_, _) => MontarMenu();
        ContextMenu = new ContextMenu();

        _volume.Mudou += Atualizar;
        Atualizar();
    }

    private static Path Onda(string dados, Brush? cor = null) => new()
    {
        Data = Geometry.Parse(dados),
        Stroke = cor ?? TextoPrincipal,
        StrokeThickness = 1.8,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round
    };

    private void Atualizar()
    {
        if (!_volume.Disponivel)
        {
            _percentual.Text = "--%";
            _onda1.Visibility = _onda2.Visibility = _xis.Visibility = Visibility.Collapsed;
            return;
        }

        int pct = (int)Math.Round(_volume.Nivel * 100);
        bool mudo = _volume.Mudo || pct == 0;
        _percentual.Text = _volume.Mudo ? "Mudo" : pct + "%";
        _percentual.Foreground = _volume.Mudo ? TextoApagado : TextoPrincipal;

        _xis.Visibility = mudo ? Visibility.Visible : Visibility.Collapsed;
        _onda1.Visibility = !mudo ? Visibility.Visible : Visibility.Collapsed;
        _onda2.Visibility = !mudo && _volume.Nivel > 0.4f ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AoRolar(object sender, MouseWheelEventArgs e)
    {
        float passo = e.Delta / 120f * 0.02f;
        if (_volume.Mudo && passo > 0) _volume.DefinirMudo(false);
        _volume.DefinirNivel(_volume.Nivel + passo);
        e.Handled = true;
    }

    private void AoSoltar(object sender, MouseButtonEventArgs e)
    {
        switch (e.ChangedButton)
        {
            case MouseButton.Left:
                AbrirMixerSolicitado?.Invoke();
                e.Handled = true;
                break;
            case MouseButton.Middle:
                _volume.AlternarMudo();
                e.Handled = true;
                break;
        }
    }

    // ---------- botão direito: apps tocando áudio ----------

    private void MontarMenu()
    {
        var menu = ContextMenu!;
        menu.Items.Clear();

        var sessoes = _volume.ListarSessoesAtivas();
        if (sessoes.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "Nenhum app tocando áudio", IsEnabled = false });
        }
        else
        {
            foreach (var sessao in sessoes)
            {
                var slider = new Slider
                {
                    Minimum = 0, Maximum = 100, Value = Math.Round(sessao.Nivel * 100),
                    Width = 130, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
                };
                var alvo = sessao;
                slider.ValueChanged += (_, args) => alvo.DefinirNivel((float)(args.NewValue / 100.0));

                var painel = new StackPanel { Orientation = Orientation.Horizontal };
                painel.Children.Add(new TextBlock { Text = sessao.Nome, Width = 110, VerticalAlignment = VerticalAlignment.Center });
                painel.Children.Add(slider);
                menu.Items.Add(new MenuItem { Header = painel, StaysOpenOnClick = true });
            }
        }

        menu.Items.Add(new Separator());
        var abrir = new MenuItem { Header = "Abrir EarTrumpet" };
        abrir.Click += (_, _) => AbrirMixerSolicitado?.Invoke();
        menu.Items.Add(abrir);

        var atalho = new MenuItem { Header = "Configurar atalho do EarTrumpet…" };
        atalho.Click += (_, _) => ConfigurarAtalhoSolicitado?.Invoke();
        menu.Items.Add(atalho);
    }
}
