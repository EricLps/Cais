using System.Runtime.InteropServices;
using System.Text;

namespace Cais.Native;

/// <summary>Descobre o AppUserModelID de uma janela (identifica apps da Store e empacotados).</summary>
internal static class AppIdService
{
    private static Guid _iidPropertyStore = new("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
    private const ushort VT_LPWSTR = 31;

    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetApplicationUserModelId(IntPtr processo, ref uint tamanho, StringBuilder id);

    /// <summary>
    /// AppUserModelID da janela: o que a janela declara ou, para apps empacotados que não declaram
    /// (como o WhatsApp), o do pacote do processo dono dela.
    /// </summary>
    public static string? Obter(IntPtr hwnd) => DaJanela(hwnd) ?? DoProcesso(hwnd);

    private static string? DoProcesso(IntPtr hwnd)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0) return null;

        var processo = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (processo == IntPtr.Zero) return null;
        try
        {
            uint tamanho = 256;
            var id = new StringBuilder((int)tamanho);
            return GetApplicationUserModelId(processo, ref tamanho, id) == 0 ? id.ToString() : null;
        }
        finally
        {
            NativeMethods.CloseHandle(processo);
        }
    }

    private static string? DaJanela(IntPtr hwnd)
    {
        IPropertyStore? store = null;
        try
        {
            if (SHGetPropertyStoreForWindow(hwnd, ref _iidPropertyStore, out store) != 0 || store == null)
                return null;

            // System.AppUserModel.ID
            var chave = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };
            if (store.GetValue(ref chave, out var valor) != 0)
                return null;

            try
            {
                return valor.vt == VT_LPWSTR && valor.ponteiro != IntPtr.Zero ? Marshal.PtrToStringUni(valor.ponteiro) : null;
            }
            finally
            {
                NativeMethods.PropVariantClear(ref valor);
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            if (store != null) Marshal.ReleaseComObject(store);
        }
    }
}
