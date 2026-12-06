using System.Runtime.InteropServices;
using Cais.Native;

namespace Cais.Services;

/// <summary>
/// Reserva uma faixa na parte de baixo do monitor (como a barra de tarefas), para que janelas maximizadas
/// parem acima da Cais em vez de ficarem por baixo dela. Usa a API de "app bar" do shell.
/// </summary>
internal sealed class AreaReservadaService
{
    private IntPtr _hwnd;
    private bool _registrada;

    /// <summary>Reserva <paramref name="alturaPx"/> pixels no rodapé de <paramref name="monitor"/>.</summary>
    public void Reservar(IntPtr hwnd, RECT monitor, int alturaPx)
    {
        _hwnd = hwnd;
        var dados = Novo();

        if (!_registrada)
        {
            dados.uCallbackMessage = NativeMethods.WM_USER + 100;
            _registrada = NativeMethods.SHAppBarMessage(NativeMethods.ABM_NEW, ref dados) != UIntPtr.Zero;
            if (!_registrada) return;
        }

        dados.uEdge = NativeMethods.ABE_BOTTOM;
        dados.rc = new RECT { Left = monitor.Left, Right = monitor.Right, Top = monitor.Bottom - alturaPx, Bottom = monitor.Bottom };
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_QUERYPOS, ref dados);
        dados.rc.Top = dados.rc.Bottom - alturaPx; // o shell pode ter subido a borda; mantém a altura pedida
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETPOS, ref dados);
    }

    /// <summary>Devolve o espaço reservado ao Windows.</summary>
    public void Liberar()
    {
        if (!_registrada) return;
        var dados = Novo();
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_REMOVE, ref dados);
        _registrada = false;
    }

    private APPBARDATA Novo() => new() { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = _hwnd };
}
