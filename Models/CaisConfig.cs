namespace Cais.Models;

/// <summary>Um item fixado na dock (arquivo .exe, atalho .lnk ou pasta).</summary>
internal sealed class ItemFixado
{
    public string Caminho { get; set; } = "";
}

/// <summary>Quando a barra aparece.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
internal enum ModoVisibilidade
{
    /// <summary>Sempre à mostra.</summary>
    Sempre,
    /// <summary>Some sozinha e reaparece ao encostar o mouse na borda de baixo.</summary>
    Automatico,
    /// <summary>Some quando uma janela cobre a área da barra; aparece de novo na área de trabalho.</summary>
    QuandoCobre,
    /// <summary>Só aparece na área de trabalho (sem nenhum app aberto na frente).</summary>
    SoAreaDeTrabalho
}

/// <summary>Configuração persistida em %APPDATA%\Cais\config.json.</summary>
internal sealed class CaisConfig
{
    public List<ItemFixado> Fixados { get; set; } = new();
    public string Cidade { get; set; } = "São Paulo";
    public int TamanhoIcone { get; set; } = 56;
    public bool Ampliacao { get; set; } = false;
    public bool OcultarBarraTarefas { get; set; } = false;

    // ---- exibição ----
    /// <summary>Nomes dos monitores (ex.: \.\DISPLAY2) em que a barra aparece. Vazio = só o principal.</summary>
    public List<string> Monitores { get; set; } = new();
    public ModoVisibilidade Visibilidade { get; set; } = ModoVisibilidade.Sempre;
    /// <summary>Janelas maximizadas param acima da barra (só vale com a barra do Windows oculta e a Cais sempre visível).</summary>
    public bool ReservarEspaco { get; set; } = false;

    // ---- widgets ----
    public bool MostrarClima { get; set; } = true;
    public bool MostrarRelogio { get; set; } = true;
    public bool MostrarVolume { get; set; } = true;

    // ---- aparência ----
    /// <summary>Escala do ícone sob o mouse quando a ampliação está ligada (1,2 a 2,2).</summary>
    public double EscalaAmpliacao { get; set; } = 1.65;
    /// <summary>Quantos ícones vizinhos acompanham o zoom (1,5 a 4).</summary>
    public double AlcanceAmpliacao { get; set; } = 2.6;
    /// <summary>Amortecimento da mola do zoom: menor balança mais, 1 assenta seco (0,5 a 1).</summary>
    public double AmortecimentoAmpliacao { get; set; } = 0.72;
    /// <summary>Quanto a barra sobe para cobrir o ícone ampliado: 0 = fica parada, 1 = cobre certinho (0 a 1,5).</summary>
    public double ExpansaoVerticalBarra { get; set; } = 1.0;
    /// <summary>Quanto a barra se alarga para acomodar os ícones que crescem: 0 = parada, 1 = acomoda tudo (0 a 1).</summary>
    public double ExpansaoLateralBarra { get; set; } = 1.0;
    /// <summary>Opacidade do fundo da barra (0,3 a 1).</summary>
    public double OpacidadeBarra { get; set; } = 0.85;
    /// <summary>Raio dos cantos da barra (0 a 32).</summary>
    public int RaioBarra { get; set; } = 20;
    /// <summary>Anima a entrada e a saída dos ícones.</summary>
    public bool AnimarEntradaSaida { get; set; } = true;
}
