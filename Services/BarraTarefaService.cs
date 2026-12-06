using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Cais.Native;

namespace Cais.Services;

/// <summary>
/// Substitui a barra de tarefas do Windows: liga o "ocultar automaticamente" (a área de trabalho volta a
/// ocupar a tela toda) e esconde de fato as janelas da barra, para ela não reaparecer ao encostar o mouse.
/// </summary>
internal static class BarraTarefaService
{
    private static readonly string[] Classes = { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

    private static int? _estadoOriginal;
    private static bool _substituindo;
    private static Process? _vigia;

    /// <summary>Guarda o estado original da barra para sobreviver a um encerramento forçado da Cais.</summary>
    private static string ArquivoDoEstado => Path.Combine(ConfigService.Pasta, "barra-original.txt");

    public static bool Substituindo => _substituindo;

    /// <summary>
    /// Em vez de esconder (SW_HIDE), deixa a barra do Windows transparente. Escondida de verdade ela some da
    /// automação de interface; transparente continua legível, o que a bandeja da Cais precisa para listar os ícones.
    /// </summary>
    public static void DefinirModoInvisivel(bool invisivel)
    {
        if (_invisivel == invisivel) return;
        _invisivel = invisivel;
        if (_substituindo) MostrarBarras(false);
    }

    private static bool _invisivel;

    private static void DefinirTransparencia(IntPtr barra, bool transparente)
    {
        long estilo = (long)NativeMethods.GetWindowLongPtr(barra, NativeMethods.GWL_EXSTYLE);
        if (transparente)
        {
            if ((estilo & NativeMethods.WS_EX_LAYERED) == 0)
                NativeMethods.SetWindowLongPtr(barra, NativeMethods.GWL_EXSTYLE, new IntPtr(estilo | NativeMethods.WS_EX_LAYERED));
            NativeMethods.SetLayeredWindowAttributes(barra, 0, 0, NativeMethods.LWA_ALPHA);
        }
        else if ((estilo & NativeMethods.WS_EX_LAYERED) != 0)
        {
            NativeMethods.SetLayeredWindowAttributes(barra, 0, 255, NativeMethods.LWA_ALPHA);
            NativeMethods.SetWindowLongPtr(barra, NativeMethods.GWL_EXSTYLE, new IntPtr(estilo & ~NativeMethods.WS_EX_LAYERED));
        }
    }

    /// <summary>Liga ou desliga a substituição da barra do Windows.</summary>
    public static void Substituir(bool ativar)
    {
        _substituindo = ativar;
        DefinirOcultarAutomaticamente(ativar);
        MostrarBarras(!ativar);

        if (ativar) IniciarVigia(); else PararVigia();
    }

    /// <summary>
    /// Chamada periodicamente: o Explorer às vezes mostra a barra de novo (ao abrir o menu Iniciar,
    /// mudar de monitor...), então ela é escondida outra vez.
    /// </summary>
    public static void Manter()
    {
        if (!_substituindo) return;

        // Se algo desfez o ocultar automático (ex.: um vigia antigo restaurando), liga de novo.
        var barraPrincipal = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (barraPrincipal != IntPtr.Zero)
        {
            var dados = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = barraPrincipal };
            if ((NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETSTATE, ref dados).ToUInt32() & NativeMethods.ABS_AUTOHIDE) == 0)
                DefinirOcultarAutomaticamente(true);
        }

        foreach (var barra in Enumerar())
        {
            if (_invisivel)
            {
                if (!NativeMethods.IsWindowVisible(barra)) NativeMethods.ShowWindow(barra, NativeMethods.SW_SHOW);
                DefinirTransparencia(barra, true);
            }
            else if (NativeMethods.IsWindowVisible(barra))
            {
                NativeMethods.ShowWindow(barra, NativeMethods.SW_HIDE);
            }
        }
    }

    /// <summary>Devolve a barra ao estado em que estava antes da Cais mexer.</summary>
    public static void Restaurar()
    {
        if (!_substituindo && _estadoOriginal == null) return;
        _substituindo = false;
        PararVigia();
        MostrarBarras(true);
        DefinirOcultarAutomaticamente(false);
        try { File.Delete(ArquivoDoEstado); } catch { /* sem problema */ }
    }

    /// <summary>
    /// Socorro: mostra a barra e tira o ocultar automático mesmo sem saber o estado anterior.
    /// Usado por "Cais.exe --restaurar-barra" quando a Cais foi encerrada à força.
    /// </summary>
    public static void RestaurarForcado()
    {
        _substituindo = false;
        _invisivel = false;
        MostrarBarras(true);
        var barra = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (barra == IntPtr.Zero) return;
        var dados = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = barra, lParam = new IntPtr(NativeMethods.ABS_ALWAYSONTOP) };
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETSTATE, ref dados);
    }

    private static void DefinirOcultarAutomaticamente(bool ocultar)
    {
        var barra = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (barra == IntPtr.Zero) return;

        var dados = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = barra };

        // Guarda o estado em que a barra estava antes da Cais mexer, para restaurar ao sair. Se uma Cais anterior
        // foi encerrada à força, o estado verdadeiro ficou salvo em arquivo (agora a barra já está alterada).
        _estadoOriginal ??= LerEstadoSalvo() ?? SalvarEstado((int)NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETSTATE, ref dados).ToUInt32());

        dados.lParam = new IntPtr(ocultar ? NativeMethods.ABS_AUTOHIDE : _estadoOriginal.Value);
        NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETSTATE, ref dados);
    }

    private static void MostrarBarras(bool mostrar)
    {
        foreach (var barra in Enumerar())
        {
            DefinirTransparencia(barra, !mostrar && _invisivel);
            NativeMethods.ShowWindow(barra, mostrar || _invisivel ? NativeMethods.SW_SHOW : NativeMethods.SW_HIDE);
        }
    }

    /// <summary>A barra principal e as dos outros monitores.</summary>
    private static List<IntPtr> Enumerar()
    {
        var lista = new List<IntPtr>();
        foreach (var classe in Classes)
        {
            var atual = IntPtr.Zero;
            while ((atual = NativeMethods.FindWindowEx(IntPtr.Zero, atual, classe, null)) != IntPtr.Zero)
                lista.Add(atual);
        }
        return lista;
    }

    private static int? LerEstadoSalvo()
    {
        try
        {
            return File.Exists(ArquivoDoEstado) && int.TryParse(File.ReadAllText(ArquivoDoEstado).Trim(), out int estado) ? estado : null;
        }
        catch
        {
            return null;
        }
    }

    private static int SalvarEstado(int estado)
    {
        try
        {
            Directory.CreateDirectory(ConfigService.Pasta);
            File.WriteAllText(ArquivoDoEstado, estado.ToString());
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao salvar o estado original da barra de tarefas", ex);
        }
        return estado;
    }

    // ---------- vigia: devolve a barra do Windows mesmo se a Cais for morta ----------

    /// <summary>
    /// Inicia um PowerShell escondido que espera a Cais terminar e então devolve a barra do Windows.
    /// Cobre o encerramento forçado (Gerenciador de Tarefas). Fica de fora do nome "Cais.exe" de propósito,
    /// para não morrer junto quando a pessoa encerra a Cais.
    /// </summary>
    private static void IniciarVigia()
    {
        if (_vigia is { HasExited: false }) return;

        try
        {
            string script = $@"
$alvo = {Environment.ProcessId}; $estado = {_estadoOriginal ?? 2}; $arquivo = '{ArquivoDoEstado.Replace("'", "''")}'
try {{ Wait-Process -Id $alvo -ErrorAction Stop }} catch {{ }}
Add-Type -Namespace C -Name N -MemberDefinition '
[DllImport(""user32.dll"", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
[DllImport(""user32.dll"")] public static extern bool ShowWindow(IntPtr h, int n);
[DllImport(""user32.dll"", EntryPoint=""GetWindowLongPtrW"")] public static extern IntPtr GetL(IntPtr h, int i);
[DllImport(""user32.dll"", EntryPoint=""SetWindowLongPtrW"")] public static extern IntPtr SetL(IntPtr h, int i, IntPtr v);
[DllImport(""user32.dll"")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
[DllImport(""shell32.dll"")] public static extern UIntPtr SHAppBarMessage(uint m, ref AB d);
[StructLayout(LayoutKind.Sequential)] public struct RC {{ public int l, t, r, b; }}
[StructLayout(LayoutKind.Sequential)] public struct AB {{ public uint cb; public IntPtr hw; public uint cm; public uint ed; public RC rc; public IntPtr lp; }}'
foreach ($c in 'Shell_TrayWnd','Shell_SecondaryTrayWnd') {{
  $h = [IntPtr]::Zero
  while (($h = [C.N]::FindWindowEx([IntPtr]::Zero, $h, $c, $null)) -ne [IntPtr]::Zero) {{ [void][C.N]::ShowWindow($h, 5); [void][C.N]::SetLayeredWindowAttributes($h, 0, 255, 2); $e = [C.N]::GetL($h, -20).ToInt64(); [void][C.N]::SetL($h, -20, [IntPtr]($e -band -524289)) }}
}}
$principal = [C.N]::FindWindowEx([IntPtr]::Zero, [IntPtr]::Zero, 'Shell_TrayWnd', $null)
$d = New-Object 'C.N+AB'
$d.cb = [Runtime.InteropServices.Marshal]::SizeOf($d); $d.hw = $principal; $d.lp = [IntPtr]$estado
[void][C.N]::SHAppBarMessage(10, [ref]$d)
Remove-Item $arquivo -ErrorAction SilentlyContinue";

            var codificado = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            _vigia = Process.Start(new ProcessStartInfo("powershell.exe",
                $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {codificado}")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao iniciar o vigia da barra de tarefas", ex);
        }
    }

    private static void PararVigia()
    {
        try
        {
            if (_vigia is { HasExited: false }) _vigia.Kill();
        }
        catch
        {
            // já terminou
        }
        _vigia = null;
    }
}
