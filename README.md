# Cais

Uma dock estilo macOS para o Windows 10/11, nativa. Feita em **C# + WPF (.NET 10)**,
sem Electron, sem webview e sem pacotes NuGet: só P/Invoke e COM interop.

![Cais](docs/screenshot.png)

## O que é

Uma barra única, escura e semitransparente, centralizada na parte de baixo da tela, com:

- apps fixados e apps abertos, com ícones grandes e nítidos;
- destaque no app em primeiro plano e um pontinho embaixo de cada app aberto;
- widgets de **clima**, **relógio** e **volume** (com integração com o [EarTrumpet](https://github.com/File-New-Project/EarTrumpet)).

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
- **Ampliação no hover** (estilo macOS, curva de cosseno), desligada por padrão.
- **Menus de contexto** no ícone (abrir, manter/remover, mostrar no Explorador, fechar janelas) e na barra
  (ampliação, tamanho, ocultar a barra de tarefas do Windows, iniciar com o Windows, cidade do clima, pasta de configurações).
- **Clima:** [Open-Meteo](https://open-meteo.com/) (gratuita, sem chave), atualiza a cada 30 min, com cache offline.
- **Relógio:** hora com segundos e data em pt-BR.
- **Volume:** Core Audio (`IAudioEndpointVolume`), atualizado em tempo real. Rolar muda o volume, clique do meio silencia,
  botão direito lista os apps tocando áudio, cada um com seu slider.
- **Desempenho:** a animação só roda enquanto algo se mexe.

### Integração com o EarTrumpet

O EarTrumpet **não tem protocolo URI nem argumento de linha de comando** para abrir o flyout (conferido no código-fonte:
`App.xaml.cs`, `AppSettings.cs` e `Package.appxmanifest`); uma segunda instância apenas encerra. Por isso, ao clicar no
widget de volume, a Cais **invoca o ícone do EarTrumpet na bandeja do Windows** (Automação de UI), com o mesmo efeito de
um clique nele. Se o ícone estiver nos ícones ocultos (`^`), a Cais abre essa área e o encontra.

Plano B, caso o ícone não esteja disponível: no EarTrumpet, defina um atalho para o flyout (Configurações) e, na Cais,
clique com o botão direito no volume → **Configurar atalho do EarTrumpet…** e informe o mesmo atalho (ex.: `Ctrl+Alt+E`).

Se o EarTrumpet não estiver rodando, a Cais o inicia (procurando o app em `AppsFolder`, sem chutar o AUMID). Se não estiver
instalado, oferece instalar com `winget install -e --id File-New-Project.EarTrumpet` e abre o mixer do Windows
(`ms-settings:apps-volume`).

### Configuração

Tudo fica em `%APPDATA%\Cais\config.json` (botão direito na barra → **Abrir pasta de configurações**).
Na primeira execução, a dock já vem com os apps comuns que existirem na máquina.

## Limitações conhecidas

- A barra não reserva espaço na área de trabalho: janelas maximizadas ficam por baixo dela.
- O fundo é semitransparente, mas **sem desfoque** (acrílico) por enquanto.
- O widget de relógio atualiza a cada segundo, o que mantém um pequeno uso de CPU em repouso (cerca de 2% de um núcleo).
- Apps da Store usam o ícone do executável; alguns podem aparecer com ícone genérico.
- Só o monitor principal é usado.
- O Discord guarda o executável em uma pasta com a versão (`app-x.y.z`); depois de uma atualização, fixe-o de novo.
- Se a Cais for encerrada à força enquanto "Ocultar a barra de tarefas" está ativo, a barra do Windows pode continuar
  escondida (desative em Configurações do Windows → Personalização → Barra de tarefas).
- O EarTrumpet depende do ícone dele estar habilitado na bandeja (ou de um atalho configurado, veja acima).

## Licença

Todos os direitos reservados © 2026 Eric Lopes Winkelmann. Veja o arquivo [LICENSE](LICENSE).
