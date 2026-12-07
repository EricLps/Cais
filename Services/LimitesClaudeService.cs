using System.Text.Json;
using System.Windows.Threading;

namespace Cais.Services;

/// <summary>Uma janela de limite do plano (5 horas, semana...): quanto já foi usado e quando reinicia.</summary>
internal sealed record JanelaDeUso(double Percentual, DateTimeOffset Reinicia)
{
    public bool JaReiniciou => Reinicia <= DateTimeOffset.Now;
    public TimeSpan Falta => Reinicia - DateTimeOffset.Now;
}

/// <summary>Limite de gasto em dólar (contas com gateway ou limite de gasto).</summary>
internal sealed record GastoClaude(double Percentual, double? Usado, double? Limite, string Periodo, DateTimeOffset Reinicia);

/// <summary>
/// Limites do plano do Claude, lidos do arquivo que a status line do Claude Code grava
/// (~/.claude/cais-statusline.ps1 → %APPDATA%\Cais\claude-limites.json). A Cais não fala com a Anthropic
/// nem lê credenciais: só mostra o último valor que o Claude Code entregou.
/// </summary>
internal sealed class LimitesClaudeService : IDisposable
{
    private static readonly string Arquivo = Path.Combine(ConfigService.Pasta, "claude-limites.json");

    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(30) };
    private DateTime _ultimaLeitura;

    public bool Disponivel { get; private set; }
    public JanelaDeUso? CincoHoras { get; private set; }
    public JanelaDeUso? Semana { get; private set; }
    public GastoClaude? Gasto { get; private set; }
    public string? Modelo { get; private set; }
    public DateTimeOffset? AtualizadoEm { get; private set; }

    public event Action? Mudou;

    public LimitesClaudeService()
    {
        _relogio.Tick += (_, _) => Ler();
    }

    public void Ativar(bool ligar)
    {
        if (ligar == _relogio.IsEnabled) return;
        if (ligar)
        {
            _relogio.Start();
            Ler();
            return;
        }
        _relogio.Stop();
        Disponivel = false;
        CincoHoras = Semana = null;
        Gasto = null;
    }

    private void Ler()
    {
        try
        {
            if (File.Exists(Arquivo))
            {
                var escrita = File.GetLastWriteTimeUtc(Arquivo);
                if (escrita != _ultimaLeitura)
                {
                    _ultimaLeitura = escrita;
                    Interpretar(File.ReadAllText(Arquivo));
                }
            }
            else
            {
                Disponivel = false;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            // arquivo sendo escrito no momento: tenta de novo no próximo ciclo
        }
        Mudou?.Invoke(); // a contagem regressiva muda mesmo sem arquivo novo
    }

    private void Interpretar(string json)
    {
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;

        Modelo = raiz.TryGetProperty("modelo", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
        AtualizadoEm = raiz.TryGetProperty("atualizadoEm", out var a) && a.TryGetInt64(out var segundos)
            ? DateTimeOffset.FromUnixTimeSeconds(segundos) : null;

        CincoHoras = Semana = null;
        Gasto = null;
        if (raiz.TryGetProperty("rate_limits", out var limites) && limites.ValueKind == JsonValueKind.Object)
        {
            CincoHoras = LerJanela(limites, "five_hour");
            Semana = LerJanela(limites, "seven_day");
            if (limites.TryGetProperty("spend_limit", out var gasto) && gasto.ValueKind == JsonValueKind.Object)
            {
                var janela = LerJanela(limites, "spend_limit");
                if (janela != null)
                    Gasto = new GastoClaude(janela.Percentual, Numero(gasto, "used_usd"), Numero(gasto, "limit_usd"),
                        gasto.TryGetProperty("period", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "",
                        janela.Reinicia);
            }
        }
        Disponivel = CincoHoras != null || Semana != null || Gasto != null;
    }

    private static JanelaDeUso? LerJanela(JsonElement limites, string nome)
    {
        if (!limites.TryGetProperty(nome, out var janela) || janela.ValueKind != JsonValueKind.Object) return null;
        double? pct = Numero(janela, "used_percentage");
        double? reinicia = Numero(janela, "resets_at");
        if (pct == null || reinicia == null) return null;
        return new JanelaDeUso(pct.Value, DateTimeOffset.FromUnixTimeSeconds((long)reinicia.Value));
    }

    private static double? Numero(JsonElement objeto, string nome) =>
        objeto.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    public void Dispose() => _relogio.Stop();
}
