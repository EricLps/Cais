using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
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
/// Por isso: se rodando, a Cais invoca o ícone dele na bandeja (Automação de UI, mesmo efeito de um clique);
/// se isso falhar, envia o atalho que o usuário informou nas configurações da Cais. Se estiver instalado
/// e fechado, inicia o app pelo AppsFolder (sem chutar o AUMID).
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

    /// <param name="ancora">Retângulo (em pixels de tela) do widget de volume; o flyout é reposicionado acima dele.</param>
    public static async Task<ResultadoEarTrumpet> AbrirAsync(CaisConfig config, RECT? ancora = null)
    {
        using (var processo = ProcessoEmExecucao())
        {
            if (processo != null)
            {
                // Melhor método: fazer o mesmo que um clique no ícone dele na bandeja.
                bool jaEstavaAberto = JanelasVisiveisDo(processo.Id).Count > 0; // clicar de novo fecha o flyout
                if (await Task.Run(InvocarIconeDaBandeja))
                {
                    if (ancora is RECT alvo && !jaEstavaAberto)
                        await PosicionarFlyoutAsync(processo.Id, alvo);
                    return ResultadoEarTrumpet.FlyoutAcionado;
                }

                // Plano B: o atalho do flyout que o usuário informou nas configurações da Cais.
                if (!string.IsNullOrWhiteSpace(config.AtalhoEarTrumpet) && AtalhoTeclado.Enviar(config.AtalhoEarTrumpet))
                    return ResultadoEarTrumpet.FlyoutAcionado;

                // Sem ícone na bandeja e sem atalho: se ele tiver alguma janela visível, traz pra frente.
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

    // ---------- posição do flyout ----------

    /// <summary>
    /// O EarTrumpet abre o flyout perto do ícone dele na bandeja. Assim que a janela aparece,
    /// ela é movida para ficar centralizada acima do widget de volume da Cais.
    /// </summary>
    private static async Task PosicionarFlyoutAsync(int pid, RECT ancora)
    {
        for (int i = 0; i < 60; i++) // até ~1 s esperando a janela aparecer
        {
            var janelas = JanelasVisiveisDo(pid);
            if (janelas.Count > 0)
            {
                MoverAcima(janelas[0], ancora);
                await Task.Delay(120); // o flyout anima a entrada: confirma a posição depois
                if (NativeMethods.IsWindowVisible(janelas[0]))
                    MoverAcima(janelas[0], ancora);
                return;
            }
            await Task.Delay(15);
        }
    }

    private static void MoverAcima(IntPtr janela, RECT ancora)
    {
        if (!NativeMethods.GetWindowRect(janela, out var atual)) return;
        if (!NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETWORKAREA, 0, out var area, 0)) return;

        int largura = atual.Width, altura = atual.Height;
        int folga = 12;
        int x = (ancora.Left + ancora.Right) / 2 - largura / 2;
        x = Math.Clamp(x, area.Left + folga, Math.Max(area.Left + folga, area.Right - largura - folga));
        int y = ancora.Top - altura - folga;
        if (y < area.Top + folga) y = area.Top + folga;

        NativeMethods.SetWindowPos(janela, IntPtr.Zero, x, y, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    private static List<IntPtr> JanelasVisiveisDo(int pid)
    {
        var lista = new List<IntPtr>();
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint dono);
            if (dono == (uint)pid && NativeMethods.IsWindowVisible(hwnd) &&
                NativeMethods.GetWindowRect(hwnd, out var r) && r.Width > 0 && r.Height > 0)
                lista.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return lista;
    }

    // ---------- ícone da bandeja (Automação de UI) ----------

    /// <summary>
    /// Invoca o botão do EarTrumpet na área de notificação da barra de tarefas, com o mesmo efeito de um clique.
    /// Procura primeiro na bandeja visível e, se ele estiver escondido, abre os ícones ocultos.
    /// </summary>
    private static bool InvocarIconeDaBandeja()
    {
        try
        {
            var raiz = AutomationElement.RootElement;
            var bandeja = raiz.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.ClassNameProperty, "Shell_TrayWnd"));
            if (bandeja == null) return false;

            var botao = ProcurarBotao(bandeja);
            if (botao != null)
                return Invocar(botao);

            // Escondido no "^" (ícones ocultos): abre o estouro da bandeja e procura lá.
            var seta = bandeja.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.AutomationIdProperty, "SystemTrayIcon"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton")));
            if (seta == null || !Invocar(seta)) return false;

            for (int tentativa = 0; tentativa < 8; tentativa++)
            {
                Thread.Sleep(120);
                var estouro = raiz.FindFirst(TreeScope.Children,
                    new PropertyCondition(AutomationElement.ClassNameProperty, "TopLevelWindowForOverflowXamlIsland"));
                var escondido = estouro != null ? ProcurarBotao(estouro) : null;
                if (escondido != null)
                    return Invocar(escondido);
            }
            return false;
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao invocar o ícone do EarTrumpet na bandeja", ex);
            return false;
        }
    }

    private static AutomationElement? ProcurarBotao(AutomationElement area)
    {
        foreach (AutomationElement botao in area.FindAll(TreeScope.Descendants,
                     new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
        {
            // O nome do botão é a dica do ícone: "EarTrumpet: 24% - <dispositivo>".
            if (botao.Current.Name.StartsWith(NomeNoShell, StringComparison.OrdinalIgnoreCase))
                return botao;
        }
        return null;
    }

    private static bool Invocar(AutomationElement elemento)
    {
        if (!elemento.TryGetCurrentPattern(InvokePattern.Pattern, out var padrao))
            return false;
        ((InvokePattern)padrao).Invoke();
        return true;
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
