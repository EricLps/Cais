namespace Cais.Models;

/// <summary>Um item fixado na dock (arquivo .exe, atalho .lnk ou pasta).</summary>
internal sealed class ItemFixado
{
    public string Caminho { get; set; } = "";
}

/// <summary>Como os subícones aparecem na barra.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
internal enum ModoSubicones
{
    /// <summary>Mini ícones lado a lado, direto na barra.</summary>
    Fileira,
    /// <summary>Um botão que abre um painel com todos.</summary>
    Painel
}

/// <summary>Configuração persistida em %APPDATA%\Cais\config.json.</summary>
internal sealed class CaisConfig
{
    public List<ItemFixado> Fixados { get; set; } = new();
    /// <summary>Traz para a dock os apps fixados na barra de tarefas do Windows.</summary>
    public bool ImportarFixadosDoWindows { get; set; } = true;
    /// <summary>Atalhos da barra do Windows que já foram importados (não voltam se você tirar da dock).</summary>
    public List<string> FixadosDoWindowsVistos { get; set; } = new();
    public string Cidade { get; set; } = "São Paulo";
    public int TamanhoIcone { get; set; } = 56;
    public bool Ampliacao { get; set; } = false;
    public bool OcultarBarraTarefas { get; set; } = false;

    // ---- exibição ----
    /// <summary>Nomes dos monitores (ex.: \.\DISPLAY2) em que a barra aparece. Vazio = só o principal.</summary>
    public List<string> Monitores { get; set; } = new();

    // Regras para esconder a barra: valem juntas (basta uma delas acontecer para a barra descer).
    /// <summary>A barra fica escondida o tempo todo e só aparece quando o mouse chama.</summary>
    public bool OcultarSempre { get; set; } = false;
    /// <summary>Esconde quando uma janela cobre a área da barra.</summary>
    public bool OcultarAoCobrir { get; set; } = false;
    /// <summary>Esconde quando há uma janela maximizada no monitor.</summary>
    public bool OcultarComMaximizada { get; set; } = false;
    /// <summary>Esconde quando há qualquer app aberto na frente (só aparece na área de trabalho).</summary>
    public bool OcultarComQualquerApp { get; set; } = false;
    /// <summary>Esconde quando um app está em tela cheia (jogo, vídeo).</summary>
    public bool OcultarEmTelaCheia { get; set; } = true;
    /// <summary>Encostar o mouse na borda de baixo traz a barra de volta.</summary>
    public bool RevelarComMouse { get; set; } = true;

    /// <summary>Alguma regra que faz a barra descer (a tela cheia não conta: é passageira).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool TemRegrasDeOcultar => OcultarSempre || OcultarAoCobrir || OcultarComMaximizada || OcultarComQualquerApp;
    /// <summary>Janelas maximizadas param acima da barra (só vale com a barra do Windows oculta e a Cais sempre visível).</summary>
    public bool ReservarEspaco { get; set; } = false;

    // ---- subícones ----
    /// <summary>Ids dos subícones que aparecem na barra (microfone, som, rede, bluetooth, foco).</summary>
    public List<string> Subicones { get; set; } = new() { "microfone", "som" };
    public ModoSubicones ModoSubicones { get; set; } = ModoSubicones.Fileira;
    /// <summary>Liga ou desliga todos os subícones de uma vez.</summary>
    public bool MostrarSubicones { get; set; } = true;

    /// <summary>Ordem dos widgets na barra (chaves). Os que não estiverem aqui ficam no fim, na ordem de fábrica.</summary>
    public List<string> OrdemWidgets { get; set; } = new();

    // ---- widgets ----
    public bool MostrarClima { get; set; } = true;
    public bool MostrarRelogio { get; set; } = true;
    public bool MostrarVolume { get; set; } = true;
    public bool MostrarMidia { get; set; } = true;
    public bool MostrarSistema { get; set; } = true;
    public bool MostrarClaude { get; set; }
    public bool MostrarDesempenho { get; set; }
    public bool MostrarVelocidadeRede { get; set; }
    public bool MostrarTemporizador { get; set; }
    /// <summary>Tamanho do conteúdo dos widgets (0,8 a 1,2); nunca passa da altura da cápsula.</summary>
    public double EscalaWidgets { get; set; } = 1.0;
    public bool RelogioSegundos { get; set; } = true;
    public bool RelogioData { get; set; } = true;
    public bool Relogio24Horas { get; set; } = true;
    public bool ClimaPrevisao { get; set; } = true;
    /// <summary>De onde a música pode vir (controles de mídia do Windows).</summary>
    public bool MidiaSpotify { get; set; } = true;
    public bool MidiaNavegadores { get; set; } = true;
    public bool MidiaOutrosApps { get; set; } = true;

    // ---- aparência ----
    public EstiloBarra EstiloBarra { get; set; } = EstiloBarra.Escuro;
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

