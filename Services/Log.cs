using System.Text;

namespace Cais;

/// <summary>Log simples em arquivo (%APPDATA%\Cais\cais.log). Nunca lança exceção.</summary>
internal static class Log
{
    private static readonly object Trava = new();

    public static void Erro(string mensagem, Exception? ex = null)
    {
        try
        {
            var sb = new StringBuilder();
            sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append(" [ERRO] ").AppendLine(mensagem);
            if (ex != null) sb.AppendLine(ex.ToString());

            lock (Trava)
            {
                Directory.CreateDirectory(Services.ConfigService.Pasta);
                var arquivo = Path.Combine(Services.ConfigService.Pasta, "cais.log");
                // evita crescer sem limite
                if (File.Exists(arquivo) && new FileInfo(arquivo).Length > 512 * 1024)
                    File.Delete(arquivo);
                File.AppendAllText(arquivo, sb.ToString());
            }
        }
        catch
        {
            // log nunca pode derrubar o app
        }
    }
}
