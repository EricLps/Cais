using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Cais.Services;

/// <summary>De que tipo de aplicativo vem a mídia (para a configuração poder aceitar ou ignorar cada tipo).</summary>
internal enum OrigemMidia { Spotify, Navegador, Outro }

/// <summary>Uma fonte de mídia do Windows (um app tocando): faixa, estado e controles próprios.</summary>
internal sealed class SessaoMidia
{
    private static readonly (string Trecho, string Nome)[] Navegadores =
    {
        ("chrome", "Chrome"), ("msedge", "Edge"), ("edge", "Edge"), ("firefox", "Firefox"), ("brave", "Brave"),
        ("opera", "Opera"), ("vivaldi", "Vivaldi"), ("arc", "Arc"),
    };

    internal GlobalSystemMediaTransportControlsSession Origem { get; }
    public string Id { get; }
    public OrigemMidia Tipo { get; }
    public string Aplicativo { get; }
    public string Titulo { get; internal set; } = "";
    public string Artista { get; internal set; } = "";
    public bool Tocando { get; internal set; }
    public BitmapSource? Capa { get; internal set; }

    public bool TemConteudo => Titulo.Length > 0 || Artista.Length > 0;

    public SessaoMidia(GlobalSystemMediaTransportControlsSession origem)
    {
        Origem = origem;
        Id = origem.SourceAppUserModelId ?? "";
        string baixo = Id.ToLowerInvariant();

        if (baixo.Contains("spotify"))
        {
            Tipo = OrigemMidia.Spotify;
            Aplicativo = "Spotify";
            return;
        }
        foreach (var (trecho, nome) in Navegadores)
        {
            if (!baixo.Contains(trecho)) continue;
            Tipo = OrigemMidia.Navegador;
            Aplicativo = nome;
            return;
        }
        Tipo = OrigemMidia.Outro;
        // "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic" ou "vlc.exe": fica só o nome do app.
        string nomeApp = Id.Split('!').Last().Split('\\').Last();
        if (nomeApp.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) nomeApp = nomeApp[..^4];
        nomeApp = nomeApp.Split('.').Last();
        Aplicativo = nomeApp.Length > 0 ? char.ToUpper(nomeApp[0]) + nomeApp[1..] : "Mídia";
    }

    public void AlternarPlayPausa() => Enviar(s => s.TryTogglePlayPauseAsync());
    public void Proxima() => Enviar(s => s.TrySkipNextAsync());
    public void Anterior() => Enviar(s => s.TrySkipPreviousAsync());

    private void Enviar(Func<GlobalSystemMediaTransportControlsSession, Windows.Foundation.IAsyncOperation<bool>> acao) =>
        _ = EnviarAsync(acao);

    private async Task EnviarAsync(Func<GlobalSystemMediaTransportControlsSession, Windows.Foundation.IAsyncOperation<bool>> acao)
    {
        try
        {
            await acao(Origem);
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao enviar comando de mídia", ex);
        }
    }
}

/// <summary>
/// Mídia que está tocando no Windows (Spotify, navegador, player...), pelos controles de mídia do sistema:
/// os mesmos que aparecem ao mexer no volume. Acompanha todas as fontes ao mesmo tempo (música e vídeo, por
/// exemplo) para que cada uma possa ser controlada.
/// </summary>
internal sealed class MidiaService : IDisposable
{
    private readonly Dispatcher _ui;
    private readonly List<SessaoMidia> _todas = new();
    private GlobalSystemMediaTransportControlsSessionManager? _gerente;
    private bool _spotify = true, _navegadores = true, _outros = true;

    /// <summary>As fontes aceitas pela configuração e com algo para mostrar, a que toca primeiro.</summary>
    public IReadOnlyList<SessaoMidia> Sessoes => _todas
        .Where(s => s.TemConteudo && Aceita(s))
        .OrderByDescending(s => s.Tocando)
        .ToList();

    /// <summary>A fonte que aparece na cápsula: a que está tocando (a do sistema, se houver empate).</summary>
    public SessaoMidia? Principal
    {
        get
        {
            var lista = Sessoes;
            if (lista.Count == 0) return null;
            string? atual = _gerente?.GetCurrentSession()?.SourceAppUserModelId;
            return lista.FirstOrDefault(s => s.Tocando && s.Id == atual) ?? lista[0];
        }
    }

    public bool Disponivel => Sessoes.Count > 0;

    /// <summary>A lista, a faixa ou o estado mudou (sempre na thread da interface).</summary>
    public event Action? Mudou;

    public MidiaService(Dispatcher ui)
    {
        _ui = ui;
        _ = IniciarAsync();
    }

    /// <summary>Define de que tipos de app a música é aceita.</summary>
    public void Definir(bool spotify, bool navegadores, bool outros)
    {
        if (_spotify == spotify && _navegadores == navegadores && _outros == outros) return;
        _spotify = spotify;
        _navegadores = navegadores;
        _outros = outros;
        Mudou?.Invoke();
    }

    private bool Aceita(SessaoMidia s) => s.Tipo switch
    {
        OrigemMidia.Spotify => _spotify,
        OrigemMidia.Navegador => _navegadores,
        _ => _outros
    };

    private async Task IniciarAsync()
    {
        try
        {
            _gerente = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _gerente.SessionsChanged += (_, _) => _ui.BeginInvoke(Sincronizar);
            _gerente.CurrentSessionChanged += (_, _) => _ui.BeginInvoke(() => Mudou?.Invoke());
            _ = _ui.BeginInvoke(Sincronizar);
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao iniciar os controles de mídia", ex);
        }
    }

    /// <summary>Compara a lista do Windows com a nossa: assina as novas fontes e solta as que saíram.</summary>
    private void Sincronizar()
    {
        if (_gerente == null) return;
        var atuais = _gerente.GetSessions();
        var ids = atuais.Select(s => s.SourceAppUserModelId).ToHashSet();

        foreach (var saiu in _todas.Where(s => !ids.Contains(s.Id)).ToList())
        {
            Desassinar(saiu);
            _todas.Remove(saiu);
        }
        foreach (var nova in atuais.Where(s => _todas.All(t => t.Id != s.SourceAppUserModelId)))
        {
            var sessao = new SessaoMidia(nova);
            nova.MediaPropertiesChanged += AoMudar;
            nova.PlaybackInfoChanged += AoMudar;
            _todas.Add(sessao);
            _ = AtualizarAsync(sessao);
        }
        Mudou?.Invoke();
    }

    private void Desassinar(SessaoMidia sessao)
    {
        sessao.Origem.MediaPropertiesChanged -= AoMudar;
        sessao.Origem.PlaybackInfoChanged -= AoMudar;
    }

    private void AoMudar(GlobalSystemMediaTransportControlsSession origem, object? _) =>
        _ui.BeginInvoke(() =>
        {
            var sessao = _todas.FirstOrDefault(s => ReferenceEquals(s.Origem, origem));
            if (sessao != null) _ = AtualizarAsync(sessao);
        });

    private async Task AtualizarAsync(SessaoMidia sessao)
    {
        string titulo = "", artista = "";
        bool tocando = false;
        BitmapSource? capa = null;

        try
        {
            var props = await sessao.Origem.TryGetMediaPropertiesAsync();
            titulo = props.Title ?? "";
            artista = props.Artist ?? "";
            tocando = sessao.Origem.GetPlaybackInfo().PlaybackStatus ==
                      GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            capa = await LerCapaAsync(props.Thumbnail);
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao ler a mídia atual", ex);
        }

        _ui.Invoke(() =>
        {
            sessao.Titulo = titulo;
            sessao.Artista = artista;
            sessao.Tocando = tocando;
            sessao.Capa = capa;
            Mudou?.Invoke();
        });
    }

    private static async Task<BitmapSource?> LerCapaAsync(IRandomAccessStreamReference? miniatura)
    {
        if (miniatura == null) return null;
        try
        {
            using var fluxo = await miniatura.OpenReadAsync();
            using var memoria = new MemoryStream();
            using (var entrada = fluxo.AsStreamForRead())
                await entrada.CopyToAsync(memoria);
            memoria.Position = 0;

            var imagem = new BitmapImage();
            imagem.BeginInit();
            imagem.CacheOption = BitmapCacheOption.OnLoad;
            imagem.DecodePixelWidth = 160; // a capa só aparece pequena
            imagem.StreamSource = memoria;
            imagem.EndInit();
            imagem.Freeze();
            return imagem;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        foreach (var sessao in _todas) Desassinar(sessao);
        _todas.Clear();
    }
}
