# Cais

Uma dock estilo macOS para o Windows 10/11, nativa. Feita em **C# + WPF (.NET 10)**,
sem Electron, sem webview e sem pacotes NuGet: só P/Invoke e COM interop.

![Cais](docs/screenshot.png)

## O que é

Uma barra única, escura e semitransparente, centralizada na parte de baixo da tela, com:

- apps fixados e apps abertos, com ícones grandes e nítidos;
- destaque no app em primeiro plano e um pontinho embaixo de cada app aberto;
- widgets de **clima**, **relógio** (com calendário), **música**, **rede e bateria** e **volume** (com mixer próprio no mesmo estilo da barra) e, se quiser, **uso do Claude**, **temporizador**, **desempenho** e **velocidade da rede**;
- quatro estilos para a barra (Escuro, Vidro, Sólido e Aurora) e widgets que você reordena arrastando.

## Instalação

1. Baixe o `Cais.exe` na página de [Releases](../../releases).
2. Execute. Não precisa instalar nada: o executável já inclui o .NET.
3. Para abrir junto com o Windows: botão direito na barra → **Iniciar com o Windows**.

## Como compilar

Requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download) e Windows 10/11.

```powershell
git clone https://github.com/EricLps/Cais.git
cd Cais
dotnet run
```

Para gerar o executável único (o mesmo que o GitHub Actions publica nas releases):

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

## Recursos

- **Fixados:** clique abre o app. Se já estiver aberto, traz a janela pra frente; se já estiver na frente, minimiza;
  com várias janelas, alterna entre elas. `Shift`+clique ou clique do meio abre uma nova instância.
- **Arrastar e soltar:** solte `.exe`, `.lnk` ou uma pasta do Explorer na dock para fixar na posição do drop.
  Arraste um ícone para reordenar; arraste para cima, longe da barra, e solte para remover.
- **Apps abertos:** listados como na barra de tarefas (janelas visíveis, sem dono, não "cloaked"), agrupados pelo `.exe`.
  Apps da Store são identificados pela janela filha do `ApplicationFrameHost`.
- **Ícones:** `IShellItemImageFactory` em 256 px, convertidos com `GetDIBits` (preserva a transparência).
- **Tela cheia:** a dock some quando o app em primeiro plano está em tela cheia (jogos, vídeo).
- **Ampliação no hover** (estilo macOS, com mola), desligada por padrão; a barra pode crescer junto com o zoom.
- **Menus de contexto** no ícone (abrir, manter/remover, mostrar no Explorador, fechar janelas) e na barra (**Configurações…** e **Sair**).
- **Clima:** [Open-Meteo](https://open-meteo.com/) (gratuita, sem chave), atualiza a cada 30 min, com cache offline.
- **Relógio:** hora com segundos e data em pt-BR.
- **Volume:** Core Audio (`IAudioEndpointVolume`), atualizado em tempo real. Rolar muda o volume e o clique do meio silencia.
  - **Clique esquerdo:** abre o mixer acima do widget, com a saída atual (clique para trocar), o volume geral e um slider
    por app que usa áudio. Clicar no ícone de um app o silencia.
  - **Botão direito:** lista as saídas de áudio (a atual vem marcada; clicar em outra a torna o padrão), **Mais configurações**
    (som, reprodução, gravação, sons), **Mixer de volume**, **Configurações** e **Sair**.
- **Música:** mostra a faixa que está tocando (Spotify, navegador, qualquer player que use os controles de mídia do Windows), com capa e artista. Clicar abre um painel com a capa grande e os botões de anterior, play/pausa e próxima. Só aparece enquanto há mídia.
- **Calendário:** clicar no relógio abre o mês, com navegação para o anterior e o próximo.
- **Rede e bateria:** mostra se está no Wi-Fi ou no cabo e, em notebooks, o nível da bateria (vermelha quando baixa e fora da tomada). Clicar abre as configurações de rede ou de bateria.
- **Uso do Claude** (desligado por padrão): mostra o percentual do limite de 5 horas e quando reinicia; o painel traz também a semana, os limites por modelo que a conta informar (ex.: Sonnet) e o gasto extra. Os dados vêm direto da sua conta, pelo endpoint de uso da Anthropic (não documentado, pode mudar), usando o login do Claude Code (`~/.claude/.credentials.json`): o token só fica na memória, nunca é gravado nem registrado, e a Cais não o renova — se expirar, use o Claude Code uma vez para renová-lo. Sem token válido, a Cais usa como reserva o arquivo da *status line* ([`docs/cais-statusline.ps1`](docs/cais-statusline.ps1), configurado em `statusLine` no `~/.claude/settings.json`).
- **Subícones:** atalhos rápidos na barra: silenciar o microfone, silenciar o som, Wi-Fi e rede, Bluetooth, Foco e a **bandeja do Windows** (lista os ícones, inclusive os ocultos, e o clique abre o app). Aparecem em uma fileira de mini ícones ou em um botão que abre um painel.
- **Temporizador** (desligado por padrão): contagem regressiva de 5, 10, 25 ou 45 minutos. Clicar abre o painel com iniciar, pausar e zerar; ao terminar, toca um aviso sonoro.
- **Desempenho** (desligado por padrão): uso do processador e da memória do computador, com barrinhas, atualizado a cada 2 segundos. A coleta só roda enquanto o widget está ligado.
- **Velocidade da rede** (desligado por padrão): download e upload agora, somando as interfaces de rede ativas.
- **Apps fixados do Windows:** os apps fixados na barra de tarefas do Windows entram na dock (cada um uma vez, então o que você tirar não volta) e a Cais percebe quando você fixa algo novo. Dá para desligar em Geral ou importar de novo na hora.
- **Desempenho da barra:** a animação só roda enquanto algo se mexe.

### Configurações

Botão direito na barra → **Configurações…** (ou botão direito no volume → **Configurações**). Menu lateral com as páginas:

- **Aparência:** estilo da barra (**Escuro**, **Vidro**, **Sólido** e **Aurora**; o Vidro é um gradiente translúcido com aro de luz, sem desfoque real do fundo), tamanho dos ícones (limitado sozinho pela resolução do monitor e reduzido se faltar espaço), opacidade do fundo, cantos arredondados e animações de entrada e saída.
- **Zoom** (dentro de Aparência, em Animações): força, alcance, balanço e como a barra se expande durante o zoom (fixa, cobrindo o ícone, só para cima, só para os lados ou personalizada).
- **Exibição:** menu para marcar em quais monitores a barra aparece (uma barra completa em cada) e regras combináveis para ocultá-la: sempre escondida, janela cobrindo, janela maximizada, qualquer app aberto ou tela cheia, com opção de trazer de volta encostando o mouse na borda.
- **Widgets:** cartões com uma miniatura de cada widget; clicar liga ou desliga na barra. Com a página aberta, os widgets da barra balançam e podem ser **arrastados para mudar a ordem** (a cápsula segue o mouse e os vizinhos deslizam). Também ajusta o tamanho do texto dos widgets e, só dos que estão ligados: cidade e previsão do clima, segundos, data e 24 horas do relógio, de onde vem a mídia (Spotify, navegadores, outros apps) e o login do Claude.
- **Subícones:** escolher quais atalhos aparecem, se ficam em fileira ou em painel, e um interruptor para escondê-los todos.
- **Geral:** iniciar com o Windows, substituir a barra de tarefas do Windows (a Cais reserva o espaço dela) e abrir a pasta de configurações.
- **Ilha** (em breve), **Sobre.**

Tudo vale na hora e é salvo sozinho.

### Configuração

Tudo fica em `%APPDATA%\Cais\config.json` (botão direito na barra → **Abrir pasta de configurações**).
Na primeira execução, a dock já vem com os apps comuns que existirem na máquina.

## Limitações conhecidas

- A barra não reserva espaço na área de trabalho: janelas maximizadas ficam por baixo dela.
- O fundo é semitransparente, mas **sem desfoque** (acrílico) por enquanto.
- O widget de relógio atualiza a cada segundo, o que mantém um pequeno uso de CPU em repouso (cerca de 2% de um núcleo).
- Apps da Store usam o ícone do executável; alguns podem aparecer com ícone genérico.
- O Discord guarda o executável em uma pasta com a versão (`app-x.y.z`); depois de uma atualização, fixe-o de novo.
- Com **Substituir a barra de tarefas do Windows** ligado, a bandeja e o relógio do Windows ficam inacessíveis. Se a Cais for encerrada à força, a barra do Windows pode continuar escondida: rode `Cais.exe --restaurar-barra` (ou reinicie o Explorer) para trazê-la de volta.
- A **bandeja** mostra só os nomes dos ícones (o Windows não entrega as imagens), aciona só o clique esquerdo e não funciona com **Substituir a barra de tarefas do Windows** ligado: essa opção usa o ocultar automático, e nele o Windows esvazia a bandeja.
- Trocar a saída padrão usa a interface `IPolicyConfig` do Windows, que não é documentada e pode mudar em versões futuras.

## Licença

Todos os direitos reservados © 2026 Eric Lopes Winkelmann. Veja o arquivo [LICENSE](LICENSE).
