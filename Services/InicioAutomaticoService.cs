using Microsoft.Win32;

namespace Cais.Services;

/// <summary>Iniciar com o Windows via HKCU\Software\Microsoft\Windows\CurrentVersion\Run.</summary>
internal static class InicioAutomaticoService
{
    private const string ChaveRun = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Nome = "Cais";

    private static string Comando => $"\"{Environment.ProcessPath}\"";

    public static bool Ativo
    {
        get
        {
            using var chave = Registry.CurrentUser.OpenSubKey(ChaveRun);
            return chave?.GetValue(Nome) is string valor && valor.Equals(Comando, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Definir(bool ativar)
    {
        using var chave = Registry.CurrentUser.CreateSubKey(ChaveRun);
        if (ativar)
            chave.SetValue(Nome, Comando);
        else
            chave.DeleteValue(Nome, throwOnMissingValue: false);
    }
}
