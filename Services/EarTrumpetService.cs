using System.Diagnostics;
using System.Runtime.InteropServices;
using Cais.Models;
using Cais.Native;

namespace Cais.Services;

internal enum ResultadoEarTrumpet
{
    /// <summary>O atalho de abrir o flyout foi enviado ao EarTrumpet.</summary>
    FlyoutAcionado,
    /// <summary>Rodando, sem atalho configurado: só foi possível trazer uma janela dele (se houver).</summary>
    RodandoSemAtalho,
    /// <summary>Não estava rodando; foi iniciado.</summary>
    Iniciado,
    /// <summary>Não está instalado.</summary>
    NaoInstalado
}

/// <summary>
/// Integração com o EarTrumpet (https://github.com/File-New-Project/EarTrumpet).
///
/// O que o código-fonte dele oferece (verificado em App.xaml.cs, AppSettings.cs e Package.appxmanifest):
///  - NÃO há protocolo URI nem argumento de linha de comando para abrir o flyout;
///    uma segunda instância apenas encerra (mutex de instância única).
///  - O flyout abre por um atalho global (configuração "Hotkey", vazio por padrão, registrado com
///    RegisterHotKey) ou clicando no ícone da bandeja.
///  - Versão da Store: Package Identity Name "40459File-New-Project.EarTrumpet", Application Id "EarTrumpet".
///
/// Por isso: se rodando, a Cais envia o atalho que o usuário informou nas configurações da Cais;
/// se instalado e fechado, inicia o app pelo AppsFolder (sem chutar o AUMID).
/// </summary>
internal static class EarTrumpetService
{
    public const string IdWinget = "File-New-Project.EarTrumpet";
    private const string NomeNoShell = "EarTrumpet";

    private static string? _aumidEmCache;
    private static bool _procurou;

    public static Process? ProcessoEmExecucao()
    {
        var processos = Process.GetProcessesByName("EarTrumpet");
        for (int i = 1; i < processos.Length; i++) processos[i].Dispose();
        return processos.Length > 0 ? processos[0] : null;
    }

    public static async Task<ResultadoEarTrumpet> AbrirAsync(CaisConfig config)
    {
        using (var processo = ProcessoEmExecucao())
        {
            if (processo != null)
            {
                if (!string.IsNullOrWhiteSpace(config.AtalhoEarTrumpet) && AtalhoTeclado.Enviar(config.AtalhoEarTrumpet))
                    return ResultadoEarTrumpet.FlyoutAcionado;

                // Sem atalho: se ele tiver alguma janela visível (Configurações/Mixer), traz pra frente.
                processo.Refresh();
                var janela = processo.MainWindowHandle;
                if (janela != IntPtr.Zero && NativeMethods.IsWindowVisible(janela))
                    AtivadorJanelas.Ativar(janela);
                return ResultadoEarTrumpet.RodandoSemAtalho;
            }
        }

        var aumid = await ObterAumidAsync();
        if (aumid != null)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{aumid}") { UseShellExecute = true });
            return ResultadoEarTrumpet.Iniciado;
        }

        return ResultadoEarTrumpet.NaoInstalado;
    }

    /// <summary>Instala pelo winget numa janela de console visível.</summary>
    public static void InstalarComWinget()
    {
        Process.Start(new ProcessStartInfo("cmd.exe", $"/k winget install -e --id {IdWinget}") { UseShellExecute = true });
    }

    public static void AbrirMixerDoWindows()
    {
        Process.Start(new ProcessStartInfo("ms-settings:apps-volume") { UseShellExecute = true });
    }

    // ---------- descoberta pelo AppsFolder ----------

    /// <summary>Procura o EarTrumpet na pasta virtual de aplicativos (AppsFolder) e devolve o AUMID real.</summary>
    private static Task<string?> ObterAumidAsync()
    {
        if (_procurou) return Task.FromResult(_aumidEmCache);

        // O shell exige thread STA; a enumeração pode demorar, então não roda na UI.
        var origem = new TaskCompletionSource<string?>();
        var thread = new Thread(() =>
        {
            try
            {
                _aumidEmCache = ProcurarNoAppsFolder();
                _procurou = true;
                origem.SetResult(_aumidEmCache);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao procurar EarTrumpet no AppsFolder", ex);
                origem.SetResult(null);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return origem.Task;
    }

    private static string? ProcurarNoAppsFolder()
    {
        const uint SIGDN_NORMALDISPLAY = 0x00000000;
        const uint SIGDN_PARENTRELATIVEPARSING = 0x80018001;

        var iidItem = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
        var bhidEnumItems = new Guid("94F60519-2850-4924-AA5A-D15E84868039");
        var iidEnum = new Guid("70629033-E363-4A28-A567-0DB78006E6D7");

        NativeMethods.SHCreateShellItem("shell:AppsFolder", IntPtr.Zero, ref iidItem, out var pasta);
        try
        {
            if (pasta.BindToHandler(IntPtr.Zero, ref bhidEnumItems, ref iidEnum, out var ponteiro) != 0)
                return null;

            var enumerador = (IEnumShellItems)Marshal.GetObjectForIUnknown(ponteiro);
            Marshal.Release(ponteiro);
            try
            {
                while (enumerador.Next(1, out var item, out uint obtidos) == 0 && obtidos == 1)
                {
                    try
                    {
                        var nome = NomeDoItem(item, SIGDN_NORMALDISPLAY);
                        if (string.Equals(nome, NomeNoShell, StringComparison.OrdinalIgnoreCase))
                            return NomeDoItem(item, SIGDN_PARENTRELATIVEPARSING);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(item);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(enumerador);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(pasta);
        }
        return null;
    }

    private static string? NomeDoItem(IShellItem item, uint sigdn)
    {
        if (item.GetDisplayName(sigdn, out var ponteiro) != 0 || ponteiro == IntPtr.Zero)
            return null;
        try
        {
            return Marshal.PtrToStringUni(ponteiro);
        }
        finally
        {
            Marshal.FreeCoTaskMem(ponteiro);
        }
    }
}
