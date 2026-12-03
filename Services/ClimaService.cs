using System.Globalization;
using System.Text.Json;
using System.Windows.Threading;

namespace Cais.Services;

internal sealed class DiaPrevisao
{
    public DateTime Data { get; set; }
    public int Codigo { get; set; }
    public double Maxima { get; set; }
    public double Minima { get; set; }
}

internal sealed class ClimaDados
{
    public string Cidade { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double Temperatura { get; set; }
    public int CodigoAtual { get; set; }
    public bool EDia { get; set; } = true;
    public List<DiaPrevisao> Dias { get; set; } = new();
    public DateTime AtualizadoEm { get; set; }
}

/// <summary>
/// Clima via Open-Meteo (gratuita, sem chave). Geocodifica a cidade, busca a previsão a cada 30 min
/// e guarda em cache (%APPDATA%\Cais\clima.json) para mostrar o último valor se estiver offline.
/// </summary>
internal sealed class ClimaService : IDisposable
{
    private static readonly HttpClient Http = CriarHttp();
    private static readonly JsonSerializerOptions OpcoesJson = new() { WriteIndented = true };
    private static string ArquivoCache => Path.Combine(ConfigService.Pasta, "clima.json");

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMinutes(30) };
    private string _cidade;
    private int _atualizando;

    public ClimaDados? Atual { get; private set; }
    public event Action? Atualizado;

    public ClimaService(string cidade)
    {
        _cidade = cidade;
        Atual = LerCache();
        _timer.Tick += async (_, _) => await AtualizarAsync();
    }

    public void Iniciar()
    {
        _timer.Start();
        _ = AtualizarAsync();
    }

    /// <summary>Troca a cidade. Devolve falso se a geocodificação não encontrar a cidade.</summary>
    public async Task<bool> TrocarCidadeAsync(string cidade)
    {
        var anterior = _cidade;
        _cidade = cidade;
        bool ok = await AtualizarAsync();
        if (!ok) _cidade = anterior;
        return ok;
    }

    public async Task<bool> AtualizarAsync()
    {
        if (Interlocked.Exchange(ref _atualizando, 1) == 1) return false;
        try
        {
            var coordenadas = await ObterCoordenadasAsync();
            if (coordenadas == null) return false;

            var (lat, lon) = coordenadas.Value;
            var dados = await BuscarPrevisaoAsync(lat, lon);
            dados.Cidade = _cidade;
            dados.Latitude = lat;
            dados.Longitude = lon;
            dados.AtualizadoEm = DateTime.Now;

            Atual = dados;
            SalvarCache(dados);
            Atualizado?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            // Offline ou API fora do ar: mantém o último valor em cache.
            Log.Erro("Falha ao atualizar o clima", ex);
            return false;
        }
        finally
        {
            Interlocked.Exchange(ref _atualizando, 0);
        }
    }

    private async Task<(double Lat, double Lon)?> ObterCoordenadasAsync()
    {
        if (Atual != null && string.Equals(Atual.Cidade, _cidade, StringComparison.OrdinalIgnoreCase))
            return (Atual.Latitude, Atual.Longitude);

        var url = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(_cidade) +
                  "&count=1&language=pt&format=json";
        using var resposta = await Http.GetAsync(url);
        resposta.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());

        if (!json.RootElement.TryGetProperty("results", out var resultados) || resultados.GetArrayLength() == 0)
            return null;

        var primeiro = resultados[0];
        return (primeiro.GetProperty("latitude").GetDouble(), primeiro.GetProperty("longitude").GetDouble());
    }

    private static async Task<ClimaDados> BuscarPrevisaoAsync(double lat, double lon)
    {
        var inv = CultureInfo.InvariantCulture;
        var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat.ToString(inv)}&longitude={lon.ToString(inv)}" +
                  "&current=temperature_2m,weather_code,is_day" +
                  "&daily=weather_code,temperature_2m_max,temperature_2m_min" +
                  "&timezone=auto&forecast_days=4";

        using var resposta = await Http.GetAsync(url);
        resposta.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var raiz = json.RootElement;

        var atual = raiz.GetProperty("current");
        var diario = raiz.GetProperty("daily");
        var datas = diario.GetProperty("time");
        var codigos = diario.GetProperty("weather_code");
        var maximas = diario.GetProperty("temperature_2m_max");
        var minimas = diario.GetProperty("temperature_2m_min");

        var dados = new ClimaDados
        {
            Temperatura = atual.GetProperty("temperature_2m").GetDouble(),
            CodigoAtual = atual.GetProperty("weather_code").GetInt32(),
            EDia = atual.GetProperty("is_day").GetInt32() != 0
        };

        // Índice 0 é hoje; mostramos os 3 dias seguintes.
        for (int i = 1; i < datas.GetArrayLength() && i <= 3; i++)
        {
            dados.Dias.Add(new DiaPrevisao
            {
                Data = DateTime.ParseExact(datas[i].GetString()!, "yyyy-MM-dd", inv),
                Codigo = codigos[i].GetInt32(),
                Maxima = maximas[i].GetDouble(),
                Minima = minimas[i].GetDouble()
            });
        }
        return dados;
    }

    // ---------- cache ----------

    private static ClimaDados? LerCache()
    {
        try
        {
            return File.Exists(ArquivoCache)
                ? JsonSerializer.Deserialize<ClimaDados>(File.ReadAllText(ArquivoCache))
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static void SalvarCache(ClimaDados dados)
    {
        try
        {
            Directory.CreateDirectory(ConfigService.Pasta);
            File.WriteAllText(ArquivoCache, JsonSerializer.Serialize(dados, OpcoesJson));
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao salvar cache do clima", ex);
        }
    }

    private static HttpClient CriarHttp()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Cais-dock/0.1");
        return http;
    }

    public void Dispose() => _timer.Stop();
}
