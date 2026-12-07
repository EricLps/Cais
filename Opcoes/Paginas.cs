using System.Reflection;
using Cais.Models;
using Cais.Services;

namespace Cais.Opcoes;

/// <summary>As páginas da janela de configurações. Cada uma recebe um <see cref="Construtor"/> já ligado à página.</summary>
internal static class Paginas
{
    /// <summary>Modelos prontos de expansão da barra: (nome, vertical, lateral).</summary>
    private static readonly (string Nome, double Vertical, double Lateral)[] ModelosDeExpansao =
    {
        ("Fixa", 0, 0),
        ("Cobrir o ícone", 1, 1),
        ("Só para cima", 1, 0),
        ("Só para os lados", 0, 1),
    };

    private static bool _expansaoPersonalizada;

    // ---------- Aparência ----------

    public static void Aparencia(Construtor c)
    {
        c.TituloDaPagina("Aparência", "Como a barra e os ícones se parecem. As mudanças valem na hora.");

        c.Secao("Ícones");
        c.Deslizante("Tamanho", c.Config.TamanhoIcone, 40, 96, 4, v => $"{v:0} px", v =>
        {
            c.Config.TamanhoIcone = (int)v;
            c.Contexto.RecriarIcones();
        });

        c.Texto("O tamanho é limitado sozinho pela resolução do monitor e diminui se faltar espaço para os ícones e widgets.");

        c.Secao("Estilo");
        c.Fichas(Enum.GetValues<EstiloBarra>().Select(estilo => (
            EstilosDaBarra.Nome(estilo), c.Config.EstiloBarra == estilo, (Action)(() =>
            {
                c.Config.EstiloBarra = estilo;
                c.Contexto.Aplicar();
                c.Contexto.Salvar();
                c.Recarregar();
            }))).ToList());
        c.Texto("Vidro usa gradiente translúcido com borda de luz; Sólido não tem transparência; Aurora mistura roxo e azul.");

        c.Secao("Barra");
        c.Deslizante("Opacidade do fundo", c.Config.OpacidadeBarra, 0.3, 1, 0.05, v => $"{v * 100:0}%", v =>
        {
            c.Config.OpacidadeBarra = v;
            c.Contexto.Aplicar();
        });
        c.Deslizante("Cantos arredondados", c.Config.RaioBarra, 0, 32, 1, v => $"{v:0} px", v =>
        {
            c.Config.RaioBarra = (int)v;
            c.Contexto.Aplicar();
        });

        c.Secao("Animações");
        c.Chave("Animar a entrada e a saída dos ícones", c.Config.AnimarEntradaSaida, v => c.Config.AnimarEntradaSaida = v,
            "Os ícones crescem ao abrir um app e encolhem ao fechar.");
        MontarZoom(c);

        c.Secao("Padrões");
        c.Botao("Restaurar aparência e zoom", () =>
        {
            var padrao = new CaisConfig();
            var atual = c.Config;
            atual.TamanhoIcone = padrao.TamanhoIcone;
            atual.Ampliacao = padrao.Ampliacao;
            atual.EscalaAmpliacao = padrao.EscalaAmpliacao;
            atual.AlcanceAmpliacao = padrao.AlcanceAmpliacao;
            atual.AmortecimentoAmpliacao = padrao.AmortecimentoAmpliacao;
            atual.ExpansaoVerticalBarra = padrao.ExpansaoVerticalBarra;
            atual.ExpansaoLateralBarra = padrao.ExpansaoLateralBarra;
            atual.OpacidadeBarra = padrao.OpacidadeBarra;
            atual.RaioBarra = padrao.RaioBarra;
            atual.EstiloBarra = padrao.EstiloBarra;
            atual.AnimarEntradaSaida = padrao.AnimarEntradaSaida;
            _expansaoPersonalizada = false;
            c.Contexto.RecriarIcones();
            c.Contexto.Aplicar();
            c.Contexto.Salvar();
            c.Recarregar();
        });
    }

    // ---------- Zoom (parte das animações) ----------

    private static void MontarZoom(Construtor c)
    {
        c.Chave("Ampliar os ícones ao passar o mouse", c.Config.Ampliacao, v =>
        {
            c.Config.Ampliacao = v;
            c.Contexto.Aplicar();
        }, "Ampliação dos ícones no estilo do macOS.");

        c.Secao("Movimento do zoom");
        c.Deslizante("Força", c.Config.EscalaAmpliacao, 1.2, 2.2, 0.05, v => $"{v:0.00}x", v =>
        {
            c.Config.EscalaAmpliacao = v;
            c.Contexto.Aplicar();
        });
        c.Deslizante("Alcance", c.Config.AlcanceAmpliacao, 1.5, 4, 0.1, v => $"{v:0.0} ícones", v =>
        {
            c.Config.AlcanceAmpliacao = v;
            c.Contexto.Aplicar();
        });
        c.Deslizante("Balanço", 1.5 - c.Config.AmortecimentoAmpliacao, 0.5, 1.0, 0.02,
            v => v < 0.62 ? "seco" : v > 0.9 ? "elástico" : "suave", v =>
            {
                c.Config.AmortecimentoAmpliacao = 1.5 - v;
                c.Contexto.Aplicar();
            });

        c.Secao("Barra durante o zoom");
        MontarExpansao(c);
    }

    private static int ModeloAtual(CaisConfig config)
    {
        for (int i = 0; i < ModelosDeExpansao.Length; i++)
        {
            if (Math.Abs(ModelosDeExpansao[i].Vertical - config.ExpansaoVerticalBarra) < 0.001
                && Math.Abs(ModelosDeExpansao[i].Lateral - config.ExpansaoLateralBarra) < 0.001)
                return i;
        }
        return -1;
    }

    private static void MontarExpansao(Construtor c)
    {
        int atual = ModeloAtual(c.Config);
        bool personalizada = _expansaoPersonalizada || atual < 0;

        var fichas = new List<(string, bool, Action)>();
        for (int i = 0; i < ModelosDeExpansao.Length; i++)
        {
            var modelo = ModelosDeExpansao[i];
            fichas.Add((modelo.Nome, !personalizada && i == atual, () =>
            {
                _expansaoPersonalizada = false;
                c.Config.ExpansaoVerticalBarra = modelo.Vertical;
                c.Config.ExpansaoLateralBarra = modelo.Lateral;
                c.Contexto.Aplicar();
                c.Contexto.Salvar();
                c.Recarregar();
            }));
        }
        fichas.Add(("Personalizada", personalizada, () =>
        {
            _expansaoPersonalizada = true;
            c.Recarregar();
        }));
        c.Fichas(fichas);

        if (!personalizada) return;

        c.Deslizante("Subir a barra", c.Config.ExpansaoVerticalBarra, 0, 1.5, 0.05,
            v => v < 0.03 ? "parada" : Math.Abs(v - 1) < 0.03 ? "cobre o ícone" : $"{v * 100:0}%", v =>
            {
                c.Config.ExpansaoVerticalBarra = v;
                c.Contexto.Aplicar();
            });
        c.Deslizante("Alargar a barra", c.Config.ExpansaoLateralBarra, 0, 1, 0.05,
            v => v < 0.03 ? "parada" : Math.Abs(v - 1) < 0.03 ? "acomoda tudo" : $"{v * 100:0}%", v =>
            {
                c.Config.ExpansaoLateralBarra = v;
                c.Contexto.Aplicar();
            });
    }

    // ---------- Exibição ----------

    public static void Exibicao(Construtor c)
    {
        c.TituloDaPagina("Exibição", "Quando e onde a barra aparece.");

        c.Secao("Monitores");
        c.Texto("Escolha em quais monitores a barra aparece. Cada um ganha uma barra completa.");
        var monitores = MonitoresService.Listar();
        var ativos = MonitoresService.Escolhidos(c.Config.Monitores).Select(m => m.Nome).ToHashSet(StringComparer.OrdinalIgnoreCase);
        c.MenuDeMarcacao("Nenhum monitor", monitores.Select(monitor => new OpcaoMarcavel(
            monitor.Descricao, ativos.Contains(monitor.Nome), marcar =>
            {
                var novos = new HashSet<string>(ativos, StringComparer.OrdinalIgnoreCase);
                if (marcar) novos.Add(monitor.Nome); else novos.Remove(monitor.Nome);
                if (novos.Count == 0) return false; // sempre fica pelo menos uma barra

                ativos.Clear();
                foreach (var nome in novos) ativos.Add(nome);
                c.Config.Monitores = novos.ToList();
                c.Contexto.Aplicar();
                return true;
            })).ToList());

        c.Secao("Ocultar a barra");
        c.Texto("Marque quando a barra deve descer. As regras valem juntas: basta uma delas acontecer.");
        c.Chave("Ocultar sempre", c.Config.OcultarSempre, v => RegraDeOcultar(c, () => c.Config.OcultarSempre = v),
            "Fica escondida o tempo todo e só aparece quando você chama com o mouse.");
        c.Chave("Quando uma janela cobre a barra", c.Config.OcultarAoCobrir, v => RegraDeOcultar(c, () => c.Config.OcultarAoCobrir = v),
            "Desce se uma janela está sobre a área da barra e volta na área de trabalho.");
        c.Chave("Quando há uma janela maximizada", c.Config.OcultarComMaximizada, v => RegraDeOcultar(c, () => c.Config.OcultarComMaximizada = v),
            "Desce enquanto houver uma janela maximizada no monitor.");
        c.Chave("Quando há qualquer app aberto", c.Config.OcultarComQualquerApp, v => RegraDeOcultar(c, () => c.Config.OcultarComQualquerApp = v),
            "A barra só aparece na área de trabalho, sem nenhum app aberto na frente.");
        c.Chave("Em tela cheia", c.Config.OcultarEmTelaCheia, v => RegraDeOcultar(c, () => c.Config.OcultarEmTelaCheia = v),
            "Some durante jogos e vídeos em tela cheia.");

        c.Secao("Mostrar de novo");
        c.Chave("Encostar o mouse na borda de baixo", c.Config.RevelarComMouse, v => RegraDeOcultar(c, () => c.Config.RevelarComMouse = v),
            "Traz a barra de volta enquanto o mouse estiver ali.");
    }

    private static void RegraDeOcultar(Construtor c, Action alterar)
    {
        alterar();
        c.Contexto.Aplicar();
    }

    // ---------- Subícones ----------

    public static void Subicones(Construtor c)
    {
        c.TituloDaPagina("Subícones", "Atalhos rápidos que ficam na barra, como silenciar o microfone.");

        c.Chave("Mostrar subícones na barra", c.Config.MostrarSubicones, v =>
        {
            c.Config.MostrarSubicones = v;
            c.Contexto.Aplicar();
        }, "Desligue para esconder todos os atalhos de uma vez, sem perder a sua escolha.");

        c.Secao("Como aparecem");
        c.Fichas(new List<(string, bool, Action)>
        {
            ("Fileira de ícones", c.Config.ModoSubicones == ModoSubicones.Fileira, () => MudarModoSubicones(c, ModoSubicones.Fileira)),
            ("Botão com painel", c.Config.ModoSubicones == ModoSubicones.Painel, () => MudarModoSubicones(c, ModoSubicones.Painel)),
        });
        c.Texto("Na fileira, cada atalho fica visível na barra. No painel, um único botão abre todos juntos.");

        c.Secao("Atalhos na barra");
        var ativos = new HashSet<string>(c.Config.Subicones, StringComparer.OrdinalIgnoreCase);
        c.MenuDeMarcacao("Nenhum atalho", c.Contexto.Subicones.Select(subicone => new OpcaoMarcavel(
            subicone.Nome, ativos.Contains(subicone.Id), marcar =>
            {
                if (marcar) ativos.Add(subicone.Id); else ativos.Remove(subicone.Id);
                c.Config.Subicones = c.Contexto.Subicones.Where(s => ativos.Contains(s.Id)).Select(s => s.Id).ToList();
                c.Contexto.Aplicar();
                return true;
            })).ToList());
    }

    private static void MudarModoSubicones(Construtor c, ModoSubicones modo)
    {
        c.Config.ModoSubicones = modo;
        c.Contexto.Aplicar();
        c.Recarregar();
    }

    // ---------- Widgets ----------

    public static void Widgets(Construtor c)
    {
        c.TituloDaPagina("Widgets", "Escolha o que aparece na barra, ao lado dos ícones.");

        c.Secao("Na barra", false);
        c.Texto("Clique em um widget para colocá-lo na barra ou tirá-lo de lá. Com esta página aberta, os widgets da barra balançam: arraste-os para mudar a ordem.");
        void Cartao(string nome, string descricao, bool ligado, Action<bool> mudar, System.Windows.FrameworkElement previa) =>
            c.CartaoDeWidget(nome, descricao, ligado, v =>
            {
                mudar(v);
                c.Contexto.Aplicar();
            }, previa);

        Cartao("Clima", "Temperatura atual e previsão dos próximos dias.", c.Config.MostrarClima, v => c.Config.MostrarClima = v, PreviasDeWidgets.Clima());
        Cartao("Relógio", "Hora com segundos e a data. Ao clicar, abre o calendário.", c.Config.MostrarRelogio, v => c.Config.MostrarRelogio = v, PreviasDeWidgets.Relogio());
        Cartao("Música", "Faixa que está tocando (Spotify, navegador...) com capa e controles. Só aparece enquanto há mídia.", c.Config.MostrarMidia, v => c.Config.MostrarMidia = v, PreviasDeWidgets.Musica());
        Cartao("Uso do Claude", "Limites do plano (sessão de 5 horas, semana, por modelo e gasto) e quando reiniciam, direto da sua conta.", c.Config.MostrarClaude, v => c.Config.MostrarClaude = v, PreviasDeWidgets.Claude());
        Cartao("Temporizador", "Contagem regressiva na barra (5, 10, 25 ou 45 minutos) com aviso sonoro ao terminar.", c.Config.MostrarTemporizador, v => c.Config.MostrarTemporizador = v, PreviasDeWidgets.Temporizador());
        Cartao("Desempenho", "Uso do processador e da memória do computador, em tempo real.", c.Config.MostrarDesempenho, v => c.Config.MostrarDesempenho = v, PreviasDeWidgets.Desempenho());
        Cartao("Velocidade da rede", "Download e upload da internet agora.", c.Config.MostrarVelocidadeRede, v => c.Config.MostrarVelocidadeRede = v, PreviasDeWidgets.VelocidadeRede());
        Cartao("Rede e bateria", "Tipo de conexão (Wi-Fi ou cabo) e nível da bateria, quando o computador tem uma.", c.Config.MostrarSistema, v => c.Config.MostrarSistema = v, PreviasDeWidgets.Sistema());
        Cartao("Volume", "Volume geral, mixer por app e troca da saída de áudio.", c.Config.MostrarVolume, v => c.Config.MostrarVolume = v, PreviasDeWidgets.Volume());

        c.Secao("Tamanho");
        c.Deslizante("Texto dos widgets", c.Config.EscalaWidgets, 0.8, 1.2, 0.05, v => $"{v * 100:0}%", v =>
        {
            c.Config.EscalaWidgets = v;
            c.Contexto.Aplicar();
        });
        c.Texto("O conteúdo nunca passa da altura da barra: se não couber, ele encolhe sozinho.");

        // Ajustes de cada widget, na mesma ordem dos cartões acima.
        if (c.Config.MostrarClima)
        {
        c.Secao("Clima");
        c.Texto($"Cidade atual: {c.Config.Cidade}", 14, apagado: false);
        c.Botao("Alterar cidade…", async () =>
        {
            await c.Contexto.AlterarCidade();
            c.Recarregar();
        });
        c.Chave("Mostrar os próximos dias", c.Config.ClimaPrevisao, v =>
        {
            c.Config.ClimaPrevisao = v;
            c.Contexto.Aplicar();
        }, "Desligado, o widget mostra só o tempo de agora.");

        }
        if (c.Config.MostrarRelogio)
        {
        c.Secao("Relógio");
        c.Chave("Mostrar segundos", c.Config.RelogioSegundos, v =>
        {
            c.Config.RelogioSegundos = v;
            c.Contexto.Aplicar();
        });
        c.Chave("Mostrar a data", c.Config.RelogioData, v =>
        {
            c.Config.RelogioData = v;
            c.Contexto.Aplicar();
        });
        c.Chave("Formato de 24 horas", c.Config.Relogio24Horas, v =>
        {
            c.Config.Relogio24Horas = v;
            c.Contexto.Aplicar();
        });

        }
        if (c.Config.MostrarMidia)
        {
        c.Secao("Música e vídeo");
        c.Texto("De onde a Cais pode mostrar mídia. Se houver mais de uma fonte tocando (música e vídeo, por exemplo), a cápsula mostra um selo \"+1\" e o painel traz os controles de cada uma.");
        c.Chave("Spotify", c.Config.MidiaSpotify, v =>
        {
            c.Config.MidiaSpotify = v;
            c.Contexto.Aplicar();
        });
        c.Chave("Navegadores", c.Config.MidiaNavegadores, v =>
        {
            c.Config.MidiaNavegadores = v;
            c.Contexto.Aplicar();
        }, "Chrome, Edge, Firefox... (YouTube, vídeos e músicas na web).");
        c.Chave("Outros aplicativos", c.Config.MidiaOutrosApps, v =>
        {
            c.Config.MidiaOutrosApps = v;
            c.Contexto.Aplicar();
        }, "Players de música e vídeo instalados no computador.");

        }
        if (c.Config.MostrarClaude)
        {
        c.Secao("Uso do Claude");
        c.Texto("Os limites vêm da sua conta, usando o login do Claude Code. Se ele expirar ou ainda não existir, entre de novo: abre o navegador para você autorizar.");
        c.Botao("Entrar com o Claude", c.Contexto.EntrarNoClaude);
        }

        c.Secao("Em breve", false);
        c.Cartao("Calendário", "Próximos eventos do dia.", "em breve");
    }

    // ---------- Geral ----------

    public static void Geral(Construtor c)
    {
        c.TituloDaPagina("Geral", "Comportamento da Cais no Windows.");

        c.Secao("Inicialização");
        c.Chave("Iniciar com o Windows", InicioAutomaticoService.Ativo, v =>
        {
            try
            {
                InicioAutomaticoService.Definir(v);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao alterar início automático", ex);
            }
        }, "Abre a Cais sozinha quando você entra no Windows.");

        c.Secao("Barra de tarefas do Windows");
        c.Chave("Substituir a barra de tarefas do Windows", c.Config.OcultarBarraTarefas && c.Config.ReservarEspaco,
            v => c.Contexto.SubstituirBarraDeTarefas(v),
            "Esconde a barra do Windows e reserva o espaço dela para a Cais: janelas maximizadas param acima da barra. "
            + "O espaço só é reservado quando nenhuma regra de ocultar a barra está ligada.");

        c.Secao("Apps fixados");
        c.Chave("Trazer os fixados da barra do Windows", c.Config.ImportarFixadosDoWindows,
            v => c.Config.ImportarFixadosDoWindows = v,
            "Os apps fixados na barra de tarefas do Windows entram na dock. Cada um é importado só uma vez: se você tirar da dock, ele não volta.");
        c.Botao("Importar de novo agora", c.Contexto.ImportarFixadosAgora);

        c.Secao("Arquivos");
        c.Texto("As configurações ficam em %APPDATA%\\Cais\\config.json.");
        c.Botao("Abrir pasta de configurações", c.Contexto.AbrirPastaDeConfiguracoes);
    }

    // ---------- Ilha ----------

    public static void Ilha(Construtor c)
    {
        c.TituloDaPagina("Ilha", "Uma área flutuante no topo da tela, como a Dynamic Island, que mostra o que está acontecendo agora.");

        c.Chave("Ativar a ilha", false, _ => { }, "Disponível numa versão futura.", habilitada: false);

        c.Secao("O que vem por aí");
        c.Cartao("Mídia", "Música ou vídeo tocando, com capa e controles.", "em breve");
        c.Cartao("Temporizador", "Contagem regressiva e cronômetro sempre à vista.", "em breve");
        c.Cartao("Avisos", "Chamadas, downloads e notificações em uma bolha que expande ao passar o mouse.", "em breve");
    }

    // ---------- Sobre ----------

    public static void Sobre(Construtor c)
    {
        var versao = Assembly.GetExecutingAssembly().GetName().Version;
        c.TituloDaPagina("Sobre", "Cais — dock para Windows.");

        c.Secao("Versão");
        c.Texto(versao != null ? $"{versao.Major}.{versao.Minor}.{versao.Build}" : "desenvolvimento", 14, apagado: false);

        c.Secao("Licença");
        c.Texto("Todos os direitos reservados © 2026 Eric Lopes Winkelmann.");

        c.Secao("Créditos");
        c.Texto("Dados de clima: Open-Meteo.com (licença CC BY 4.0).");
    }
}



