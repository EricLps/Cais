using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>
/// Volume master: ícone de alto-falante + porcentagem. Rolar muda o volume, clique do meio alterna o mudo,
/// clique esquerdo abre o mixer e o botão direito mostra as saídas de áudio e os atalhos de som.
/// </summary>
internal sealed class WidgetVolume : Capsula
{
    private readonly VolumeService _volume;
    private readonly TextBlock _percentual = Texto(16, FontWeights.SemiBold);
    private readonly ContentControl _icone = new() { Margin = new Thickness(0, 0, 8, 0) };

    /// <summary>Clique esquerdo: o dono abre o mixer acima do widget.</summary>
    public event Action? AbrirMixerSolicitado;
    public event Action? ConfiguracoesSolicitadas;
    public event Action? SairSolicitado;

    public WidgetVolume(VolumeService volume)
    {
        _volume = volume;
        Cursor = Cursors.Hand;
        Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));

        _percentual.MinWidth = 44;
        _percentual.VerticalAlignment = VerticalAlignment.Center;

        var linha = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        linha.Children.Add(_icone);
        linha.Children.Add(_percentual);
        Child = linha;

        ToolTip = "Volume — rolar muda, clique do meio silencia, clique abre o mixer";

        MouseWheel += AoRolar;
        MouseUp += AoSoltar;
        ContextMenuOpening += (_, _) => MontarMenu();
        ContextMenu = new ContextMenu();

        _volume.Mudou += Atualizar;
        Atualizar();
    }

    private void Atualizar()
    {
        if (!_volume.Disponivel)
        {
            _percentual.Text = "--%";
            _icone.Content = IconesVolume.Criar(0, false, 26, apagado: true);
            return;
        }

        int pct = (int)Math.Round(_volume.Nivel * 100);
        _percentual.Text = _volume.Mudo ? "Mudo" : pct + "%";
        _percentual.Foreground = _volume.Mudo ? TextoApagado : TextoPrincipal;
        _icone.Content = IconesVolume.Criar(_volume.Nivel, _volume.Mudo, 26);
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

    // ---------- botão direito: saídas de áudio e atalhos ----------

    private void MontarMenu() =>
        MenuVolume.Montar(ContextMenu!.Items, _volume,
            () => ConfiguracoesSolicitadas?.Invoke(),
            () => SairSolicitado?.Invoke());
}
