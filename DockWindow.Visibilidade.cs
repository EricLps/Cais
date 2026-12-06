using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Cais.Models;
using Cais.Native;
using Cais.Widgets;

namespace Cais;

// Visibilidade da barra: regras combináveis (sempre escondida, janela cobre, maximizada, qualquer app).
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
        if (!Config.TemRegrasDeOcultar)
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
        if (!Config.TemRegrasDeOcultar || !IsLoaded)
            return;

        var agora = DateTime.UtcNow;
        // Menus abertos e o mixer contam como "usando a barra": ela não some por baixo deles.
        if (InputManager.Current.IsInMenuMode || MixerWindow.Aberto || (Config.RevelarComMouse && MouseNaBarra()))
            _ultimaPresenca = agora;

        bool presente = (agora - _ultimaPresenca).TotalMilliseconds < AtrasoParaOcultarMs;
        bool regra = Config.OcultarSempre
                     || (Config.OcultarAoCobrir && JanelaCobreABarra())
                     || (Config.OcultarComMaximizada && HaJanelaMaximizada())
                     || (Config.OcultarComQualquerApp && HaJanelaAberta());
        DefinirOculta(regra && !presente);
    }

    /// <summary>Retângulo da barra em pixels de tela, sem depender da animação de ocultar.</summary>
    private RECT RetanguloDaBarraPx()
    {
        NativeMethods.GetWindowRect(_hwnd, out var janela);
        var dpi = VisualTreeHelper.GetDpi(this);
        double esquerda = Raiz.Margin.Left + (Raiz.ActualWidth - Barra.ActualWidth) / 2;
        double altura = Math.Max(Barra.ActualHeight, 1);
        return new RECT
        {
            Left = janela.Left + (int)(esquerda * dpi.DpiScaleX),
            Right = janela.Left + (int)((esquerda + Barra.ActualWidth) * dpi.DpiScaleX),
            Top = janela.Bottom - (int)((Barra.Margin.Bottom + altura) * dpi.DpiScaleY),
            Bottom = janela.Bottom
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

    private bool HaJanelaAberta()
    {
        var meuMonitor = NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        return _fixados.Concat(_abertos).SelectMany(e => e.Janelas).Any(j =>
            JanelaVisivelNormal(j) && NativeMethods.MonitorFromWindow(j, NativeMethods.MONITOR_DEFAULTTONEAREST) == meuMonitor);
    }

    private bool HaJanelaMaximizada()
    {
        var meuMonitor = NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        return _fixados.Concat(_abertos).SelectMany(e => e.Janelas).Any(j =>
            JanelaVisivelNormal(j) && NativeMethods.IsZoomed(j)
            && NativeMethods.MonitorFromWindow(j, NativeMethods.MONITOR_DEFAULTTONEAREST) == meuMonitor);
    }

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
