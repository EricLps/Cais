namespace Cais.Models;

/// <summary>Uma entrada exibida na dock: app fixado e/ou em execução.</summary>
internal sealed class EntradaDock
{
    public required string Chave { get; init; }
    public string Nome { get; set; } = "";

    /// <summary>Caminho original fixado (exe, lnk ou pasta). Nulo se não estiver fixado.</summary>
    public string? ArquivoFixado { get; set; }

    /// <summary>Caminho do .exe real (para casar com as janelas abertas).</summary>
    public string? Exe { get; set; }

    public string? CaminhoIcone { get; set; }
    public bool EhPasta { get; set; }

    public bool Fixado => ArquivoFixado != null;
    public List<IntPtr> Janelas { get; } = new();
    public bool EmPrimeiroPlano { get; set; }
    public bool Aberto => Janelas.Count > 0;

    /// <summary>O que o ShellExecute deve abrir ao clicar.</summary>
    public string? AlvoParaAbrir => ArquivoFixado ?? Exe;
}
