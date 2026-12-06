using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Cais.Services;

/// <summary>
/// Mídia que está tocando no Windows (Spotify, navegador, player...), pelos controles de mídia do sistema:
/// os mesmos que aparecem ao mexer no volume. Permite ler a faixa e controlar play, pausa, próxima e anterior.
/// </summary>
internal sealed class MidiaService : IDisposable
{
    private readonly Dispatcher _ui;
    private GlobalSystemMediaTransportControlsSessionManager? _gerente;
    private GlobalSystemMediaTransportControlsSession? _sessao;

    public bool Disponivel { get; private set; }
    public string Titulo { get; private set; } = "";
    public string Artista { get; private set; } = "";
    public bool Tocando { get; private set; }
    public BitmapSource? Capa { get; private set; }

    /// <summary>A faixa ou o estado mudou (sempre na thread da interface).</summary>
    public event Action? Mudou;

    public MidiaService(Dispatcher ui)
    {
        _ui = ui;
        _ = IniciarAsync();
    }

    private async Task IniciarAsync()
    {
        try
        {
            _gerente = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _gerente.CurrentSessionChanged += (_, _) => TrocarSessao();
            TrocarSessao();
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao iniciar os controles de mídia", ex);
        }
    }

    private void TrocarSessao()
    {
        if (_sessao != null)
        {
            _sessao.MediaPropertiesChanged -= AoMudarPropriedades;
            _sessao.PlaybackInfoChanged -= AoMudarEstado;
        }

        _sessao = _gerente?.GetCurrentSession();
        if (_sessao != null)
        {
            _sessao.MediaPropertiesChanged += AoMudarPropriedades;
            _sessao.PlaybackInfoChanged += AoMudarEstado;
        }
        _ = AtualizarAsync();
    }

    private void AoMudarPropriedades(GlobalSystemMediaTransportControlsSession s, object? _) => _ = AtualizarAsync();
    private void AoMudarEstado(GlobalSystemMediaTransportControlsSession s, object? _) => _ = AtualizarAsync();

    private async Task AtualizarAsync()
    {
        var sessao = _sessao;
        string titulo = "", artista = "";
        bool tocando = false;
        BitmapSource? capa = null;

        try
        {
            if (sessao != null)
            {
                var props = await sessao.TryGetMediaPropertiesAsync();
                titulo = props.Title ?? "";
                artista = props.Artist ?? "";
                tocando = sessao.GetPlaybackInfo().PlaybackStatus ==
                          GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                capa = await LerCapaAsync(props.Thumbnail);
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao ler a mídia atual", ex);
        }

        _ui.Invoke(() =>
        {
            Disponivel = sessao != null && (titulo.Length > 0 || artista.Length > 0);
            Titulo = titulo;
            Artista = artista;
            Tocando = tocando;
            Capa = capa;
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

    public void AlternarPlayPausa() => _ = Comando(s => s.TryTogglePlayPauseAsync());
    public void Proxima() => _ = Comando(s => s.TrySkipNextAsync());
    public void Anterior() => _ = Comando(s => s.TrySkipPreviousAsync());

    private async Task Comando(Func<GlobalSystemMediaTransportControlsSession, Windows.Foundation.IAsyncOperation<bool>> acao)
    {
        try
        {
            if (_sessao != null) await acao(_sessao);
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao enviar comando de mídia", ex);
        }
    }

    public void Dispose()
    {
        if (_sessao != null)
        {
            _sessao.MediaPropertiesChanged -= AoMudarPropriedades;
            _sessao.PlaybackInfoChanged -= AoMudarEstado;
        }
    }
}
