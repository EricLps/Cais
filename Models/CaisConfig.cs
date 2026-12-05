namespace Cais.Models;

/// <summary>Um item fixado na dock (arquivo .exe, atalho .lnk ou pasta).</summary>
internal sealed class ItemFixado
{
    public string Caminho { get; set; } = "";
}

/// <summary>Configuração persistida em %APPDATA%\Cais\config.json.</summary>
internal sealed class CaisConfig
{
    public List<ItemFixado> Fixados { get; set; } = new();
    public string Cidade { get; set; } = "São Paulo";
    public int TamanhoIcone { get; set; } = 56;
    public bool Ampliacao { get; set; } = false;
    public bool OcultarBarraTarefas { get; set; } = false;
}
