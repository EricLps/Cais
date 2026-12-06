using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Cais.Models;
using Cais.Native;
using Cais.Widgets;

namespace Cais;

// Visibilidade da barra: sempre, automática, quando uma janela cobre ou só na área de trabalho.
public partial class DockWindow
{
    private const int FolgaDoMouseEmPx = 14;
    private const int AtrasoParaOcultarMs = 600;

    private readonly TranslateTransform _ocultacao = new();
    private readonly DispatcherTimer _timerMouse = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private bool _oculta;
    private DateTime _ultimaPresenca = DateTime.MinValue;

    private void IniciarVisibilidade()
    {
        Raiz.RenderTransform = _ocultacao;
        _timerMouse.Tick += (_, _) => AvaliarVisibilidade();
    }

    /// <summary>Liga o relógio rápido do mouse só quando algum modo de ocultar está ativo.</summary>
    private void AplicarVisibilidade()
    {
        if (Config.Visibilidade == ModoVisibilidade.Sempre)
        {
            _timerMouse.Stop();
            DefinirOculta(false);
        }
        else
        {
            _timerMouse.Start();
            AvaliarVisibilidade();
        }
    }

    private void AvaliarVisibilidade()
    {
        var modo = Config.Visibilidade;
        if (modo == ModoVisibilidade.Sempre || !IsLoaded)
            return;

        var agora = DateTime.UtcNow;
        // Menus abertos e o mixer contam como "usando a barra": ela não some por baixo deles.
        if (MouseNaBarra() || InputManager.Current.IsInMenuMode || MixerWindow.Aberto)
            _ultimaPresenca = agora;

        bool presente = (agora - _ultimaPresenca).TotalMilliseconds < AtrasoParaOcultarMs;
        bool ocultar = modo switch
        {
            ModoVisibilidade.Automatico => !presente,
            ModoVisibilidade.QuandoCobre => !presente && JanelaCobreABarra(),
            ModoVisibilidade.SoAreaDeTrabalho => !presente && HaJanelaAberta(),
            _ => false
        };
        DefinirOculta(ocultar);
    }

    /// <summary>Retângulo da barra em pixels de tela, sem depender da animação de ocultar.</summary>
    private RECT RetanguloDaBarraPx()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        double esquerda = Left + Raiz.Margin.Left + (Raiz.ActualWidth - Barra.ActualWidth) / 2;
        double base0 = Top + ActualHeight - Barra.Margin.Bottom;
        double altura = Math.Max(Barra.ActualHeight, 1);
        return new RECT
        {
            Left = (int)(esquerda * dpi.DpiScaleX),
            Right = (int)((esquerda + Barra.ActualWidth) * dpi.DpiScaleX),
            Top = (int)((base0 - altura) * dpi.DpiScaleY),
            Bottom = (int)((Top + ActualHeight) * dpi.DpiScaleY)
        };
    }

    /// <summary>Mouse sobre a barra, ou (com ela escondida) na faixa de baixo da tela, na largura dela.</summary>
    private bool MouseNaBarra()
    {
        if (!NativeMethods.GetCursorPos(out var mouse)) return false;
        var barra = RetanguloDaBarraPx();
        if (mouse.X < barra.Left - FolgaDoMouseEmPx || mouse.X > barra.Right + FolgaDoMouseEmPx) return false;

        int topo = _oculta ? barra.Bottom - FolgaDoMouseEmPx / 2 : barra.Top - FolgaDoMouseEmPx;
        return mouse.Y >= topo;
    }

    private static bool JanelaVisivelNormal(IntPtr janela) =>
        NativeMethods.IsWindowVisible(janela) && !NativeMethods.IsIconic(janela);

    private bool HaJanelaAberta() =>
        _fixados.Concat(_abertos).SelectMany(e => e.Janelas).Any(JanelaVisivelNormal);

    private bool JanelaCobreABarra()
    {
        var barra = RetanguloDaBarraPx();
        foreach (var janela in _fixados.Concat(_abertos).SelectMany(e => e.Janelas))
        {
            if (!JanelaVisivelNormal(janela) || !NativeMethods.GetWindowRect(janela, out var r)) continue;
            if (r.Left < barra.Right && r.Right > barra.Left && r.Top < barra.Bottom && r.Bottom > barra.Top)
                return true;
        }
        return false;
    }

    private void DefinirOculta(bool ocultar)
    {
        if (_oculta == ocultar) return;
        _oculta = ocultar;

        double destino = ocultar ? ActualHeight + 8 : 0;
        var animacao = new DoubleAnimation(destino, TimeSpan.FromMilliseconds(ocultar ? 240 : 200))
        {
            EasingFunction = new CubicEase { EasingMode = ocultar ? EasingMode.EaseIn : EasingMode.EaseOut }
        };
        _ocultacao.BeginAnimation(TranslateTransform.YProperty, animacao);
        Raiz.IsHitTestVisible = !ocultar;
    }
}
