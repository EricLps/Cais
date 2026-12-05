using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Cais.Native;

/// <summary>
/// Extrai ícones em alta resolução via IShellItemImageFactory (exe, lnk e pasta).
/// O HBITMAP é convertido com GetDIBits para um buffer BGRA top-down, porque
/// Imaging.CreateBitmapSourceFromHBitmap perde o canal alfa.
/// </summary>
internal static class IconeService
{
    private const uint SIIGBF_BIGGERSIZEOK = 0x1;
    private const uint SIIGBF_ICONONLY = 0x4;
    // 128 px cobre o ícone máximo (tamanho + ampliação) mesmo em telas de 150%; 256 px custava 4x mais memória.
    private const int TamanhoPx = 128;

    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static Guid _iidImageFactory = new("BCC18B79-BA16-442F-80C4-8A59C30C463B");

    /// <summary>Obtém o ícone de um caminho (ou parsing name do shell). Usa cache. Deve ser chamado na thread de UI (STA).</summary>
    public static ImageSource? Obter(string caminho)
    {
        if (Cache.TryGetValue(caminho, out var existente))
            return existente;

        ImageSource? icone = null;
        try
        {
            icone = Extrair(caminho);
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao extrair ícone de '{caminho}'", ex);
        }

        Cache[caminho] = icone;
        return icone;
    }

    public static void LimparCache() => Cache.Clear();

    private static ImageSource? Extrair(string caminho)
    {
        NativeMethods.SHCreateItemFromParsingName(caminho, IntPtr.Zero, ref _iidImageFactory, out var fabrica);
        try
        {
            var tamanho = new SIZE { cx = TamanhoPx, cy = TamanhoPx };
            int hr = fabrica.GetImage(tamanho, SIIGBF_BIGGERSIZEOK | SIIGBF_ICONONLY, out var hbitmap);
            if (hr != 0 || hbitmap == IntPtr.Zero)
                return null;

            try
            {
                return ConverterHBitmap(hbitmap);
            }
            finally
            {
                NativeMethods.DeleteObject(hbitmap);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(fabrica);
        }
    }

    private static BitmapSource? ConverterHBitmap(IntPtr hbitmap)
    {
        if (NativeMethods.GetObject(hbitmap, Marshal.SizeOf<BITMAP>(), out var bmp) == 0)
            return null;

        int largura = bmp.bmWidth;
        int altura = Math.Abs(bmp.bmHeight);
        if (largura <= 0 || altura <= 0)
            return null;

        var cabecalho = new BITMAPINFOHEADER
        {
            biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = largura,
            biHeight = -altura, // negativo = top-down
            biPlanes = 1,
            biBitCount = 32,
            biCompression = 0 // BI_RGB
        };

        var pixels = new byte[largura * altura * 4];
        IntPtr dc = NativeMethods.GetDC(IntPtr.Zero);
        try
        {
            int linhas = NativeMethods.GetDIBits(dc, hbitmap, 0, (uint)altura, pixels, ref cabecalho, 0);
            if (linhas == 0)
                return null;
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, dc);
        }

        // Alguns ícones vêm com alfa totalmente zerado: nesse caso deixa tudo opaco.
        bool temAlfa = false;
        for (int i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0) { temAlfa = true; break; }
        }
        if (!temAlfa)
        {
            for (int i = 3; i < pixels.Length; i += 4)
                pixels[i] = 255;
        }

        var fonte = BitmapSource.Create(largura, altura, 96, 96, PixelFormats.Bgra32, null, pixels, largura * 4);
        fonte.Freeze();
        return fonte;
    }
}
