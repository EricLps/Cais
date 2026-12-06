using System.Text;
using Cais.Native;

namespace Cais.Services;

/// <param name="AppId">AppUserModelID, só para apps da Store/empacotados (usado para buscar o ícone certo).</param>
internal sealed record JanelaInfo(IntPtr Hwnd, string ExePath, string Titulo, string? AppId = null);

/// <summary>Enumera as janelas "de barra de tarefas" e descobre o .exe de cada uma.</summary>
internal sealed class JanelasService
{
    private static readonly HashSet<string> ClassesIgnoradas = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"
    };

    private readonly uint _meuPid = (uint)Environment.ProcessId;
    private Dictionary<uint, string?> _cachePid = new();

    /// <summary>Lista as janelas visíveis, na ordem de z (topo primeiro).</summary>
    public List<JanelaInfo> Enumerar()
    {
        var resultado = new List<JanelaInfo>();
        var pidsVistos = new Dictionary<uint, string?>();

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            try
            {
                var info = AvaliarJanela(hwnd, pidsVistos);
                if (info != null)
                    resultado.Add(info);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao avaliar janela", ex);
            }
            return true;
        }, IntPtr.Zero);

        _cachePid = pidsVistos; // descarta PIDs que sumiram (evita reaproveitar PID reciclado)
        return resultado;
    }

    private JanelaInfo? AvaliarJanela(IntPtr hwnd, Dictionary<uint, string?> pidsVistos)
    {
        if (!NativeMethods.IsWindowVisible(hwnd)) return null;
        if (NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER) != IntPtr.Zero) return null;

        long exEstilo = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        if ((exEstilo & NativeMethods.WS_EX_TOOLWINDOW) != 0 && (exEstilo & NativeMethods.WS_EX_APPWINDOW) == 0)
            return null;

        // Janelas "cloaked" (apps da Store suspensos, outras áreas de trabalho virtuais)
        if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return null;

        int tamTitulo = NativeMethods.GetWindowTextLength(hwnd);
        if (tamTitulo <= 0) return null;

        var classe = new StringBuilder(256);
        NativeMethods.GetClassName(hwnd, classe, classe.Capacity);
        if (ClassesIgnoradas.Contains(classe.ToString())) return null;

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == _meuPid) return null;

        var exe = ExePorPid(pid, pidsVistos);
        if (exe == null) return null;

        // Apps da Store: a janela é do ApplicationFrameHost; o app real está numa janela filha.
        if (Path.GetFileName(exe).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
        {
            exe = ExeDoAppDaStore(hwnd, pid, pidsVistos);
            if (exe == null) return null; // sem como descobrir: ignora
        }

        var titulo = new StringBuilder(tamTitulo + 1);
        NativeMethods.GetWindowText(hwnd, titulo, titulo.Capacity);
        // Apps empacotados (Store) não têm o ícone no .exe: ele vem do manifesto, achado pelo AppUserModelID.
        string? appId = exe.Contains("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) ? AppIdService.Obter(hwnd) : null;
        return new JanelaInfo(hwnd, exe, titulo.ToString(), appId);
    }

    private string? ExeDoAppDaStore(IntPtr hwndFrame, uint pidHost, Dictionary<uint, string?> pidsVistos)
    {
        string? encontrado = null;
        NativeMethods.EnumChildWindows(hwndFrame, (filha, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(filha, out uint pidFilha);
            if (pidFilha != 0 && pidFilha != pidHost)
            {
                encontrado = ExePorPid(pidFilha, pidsVistos);
                if (encontrado != null) return false; // achou: para a enumeração
            }
            return true;
        }, IntPtr.Zero);
        return encontrado;
    }

    /// <summary>Descobre o .exe do processo dono de uma janela qualquer (usa cache por PID).</summary>
    public string? ExeDaJanela(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0) return null;

        var exe = ExePorPid(pid, new Dictionary<uint, string?>());
        if (exe != null && Path.GetFileName(exe).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
            return ExeDoAppDaStore(hwnd, pid, new Dictionary<uint, string?>());
        return exe;
    }

    private string? ExePorPid(uint pid, Dictionary<uint, string?> pidsVistos)
    {
        if (pidsVistos.TryGetValue(pid, out var jaVisto)) return jaVisto;

        if (!_cachePid.TryGetValue(pid, out var caminho))
            caminho = ConsultarExe(pid);

        pidsVistos[pid] = caminho;
        return caminho;
    }

    /// <summary>Caminho do .exe de um processo (ou nulo se não houver acesso).</summary>
    internal static string? ConsultarExe(uint pid)
    {
        IntPtr processo = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (processo == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int tamanho = sb.Capacity;
            return NativeMethods.QueryFullProcessImageName(processo, 0, sb, ref tamanho) ? sb.ToString() : null;
        }
        finally
        {
            NativeMethods.CloseHandle(processo);
        }
    }
}
