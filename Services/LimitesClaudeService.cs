using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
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
/// Limites do plano do Claude. A fonte principal é o endpoint de uso da conta (não documentado), consultado com
/// o login do Claude Code (~/.claude/.credentials.json): o token só vive na memória, não é gravado nem logado,
/// e a Cais não o renova (isso quem faz é o Claude Code). Sem token válido, cai para o arquivo que a status line
/// do Claude Code grava (%APPDATA%\Cais\claude-limites.json).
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
    /// <summary>Limites semanais por modelo, quando a conta os informa (ex.: Sonnet).</summary>
    public IReadOnlyList<(string Nome, JanelaDeUso Janela)> PorModelo { get; private set; } = [];
    /// <summary>Por que a consulta à conta não deu certo (null quando deu).</summary>
    public string? Aviso { get; private set; }
    public DateTimeOffset? AtualizadoEm { get; private set; }

    public event Action? Mudou;

    private static readonly string Credenciais = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", ".credentials.json");
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly TimeSpan IntervaloApi = TimeSpan.FromMinutes(3);

    private DateTime _ultimaConsulta = DateTime.MinValue;
    private bool _consultando;
    private bool _daApi;

    public LimitesClaudeService()
    {
        _relogio.Tick += (_, _) =>
        {
            if (DateTime.UtcNow - _ultimaConsulta >= IntervaloApi) _ = ConsultarContaAsync();
            if (!_daApi) Ler();
            else Mudou?.Invoke(); // a contagem regressiva muda mesmo sem dado novo
        };
    }

    public void Ativar(bool ligar)
    {
        if (ligar == _relogio.IsEnabled) return;
        if (ligar)
        {
            _relogio.Start();
            _ultimaConsulta = DateTime.MinValue;
            _ = ConsultarContaAsync();
            Ler();
            return;
        }
        _relogio.Stop();
        Disponivel = false;
        CincoHoras = Semana = null;
        Gasto = null;
        PorModelo = [];
        _daApi = false;
    }

    // ---------- conta (endpoint de uso) ----------

    /// <summary>
    /// Abre o login da conta Claude (o do próprio Claude Code: `claude auth login`, que abre o navegador).
    /// Quando termina, a Cais consulta a conta de novo. A Cais não vê a senha nem o token durante o login.
    /// </summary>
    public void Entrar()
    {
        try
        {
            var processo = Process.Start(new ProcessStartInfo("cmd.exe", "/c claude auth login --claudeai") { UseShellExecute = true });
            if (processo == null) return;
            processo.EnableRaisingEvents = true;
            processo.Exited += (_, _) =>
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => _ = ConsultarContaAsync());
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao abrir o login do Claude", ex);
            Aviso = "Não consegui abrir o login. Instale o Claude Code e tente de novo.";
            Mudou?.Invoke();
        }
    }

    /// <summary>Consulta a conta agora, sem esperar o próximo ciclo.</summary>
    public void Reconsultar() => _ = ConsultarContaAsync();

    private async Task ConsultarContaAsync()
    {
        if (_consultando) return;
        _consultando = true;
        _ultimaConsulta = DateTime.UtcNow;
        try
        {
            string? token = LerToken(out string? problema);
            if (token == null)
            {
                Aviso = problema;
                _daApi = false;
                return;
            }

            using var pedido = new HttpRequestMessage(HttpMethod.Get, "https://api.anthropic.com/api/oauth/usage");
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            pedido.Headers.Add("anthropic-beta", "oauth-2025-04-20");
            pedido.Headers.UserAgent.ParseAdd("Cais");
            using var resposta = await Http.SendAsync(pedido);
            if (!resposta.IsSuccessStatusCode)
            {
                Aviso = resposta.StatusCode == System.Net.HttpStatusCode.Unauthorized
                    ? "O login do Claude Code expirou. Use o Claude Code uma vez (terminal) para renová-lo."
                    : $"A conta não respondeu ({(int)resposta.StatusCode}).";
                _daApi = false;
                return;
            }
            InterpretarConta(await resposta.Content.ReadAsStringAsync());
            Aviso = null;
            _daApi = Disponivel;
            AtualizadoEm = DateTimeOffset.Now;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            Aviso = "Sem conexão com a conta do Claude.";
            _daApi = false;
        }
        finally
        {
            _consultando = false;
            Mudou?.Invoke();
        }
    }

    /// <summary>Lê o token de acesso do Claude Code; só devolve se ainda estiver dentro da validade.</summary>
    private static string? LerToken(out string? problema)
    {
        problema = null;
        try
        {
            if (!File.Exists(Credenciais))
            {
                problema = "Faça login no Claude Code para ver os limites da conta.";
                return null;
            }
            using var documento = JsonDocument.Parse(File.ReadAllText(Credenciais));
            if (!documento.RootElement.TryGetProperty("claudeAiOauth", out var oauth))
            {
                problema = "Faça login com a conta Claude no Claude Code para ver os limites.";
                return null;
            }
            if (oauth.TryGetProperty("expiresAt", out var validade) && validade.TryGetInt64(out var ms)
                && DateTimeOffset.FromUnixTimeMilliseconds(ms) <= DateTimeOffset.Now)
            {
                problema = "O login do Claude Code expirou. Use o Claude Code uma vez (terminal) para renová-lo.";
                return null;
            }
            return oauth.TryGetProperty("accessToken", out var t) ? t.GetString() : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            problema = "Não consegui ler o login do Claude Code.";
            return null;
        }
    }

    /// <summary>Formato: five_hour / seven_day / seven_day_* {utilization (%), resets_at (ISO)} e extra_usage.</summary>
    private void InterpretarConta(string json)
    {
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;
        CincoHoras = LerJanelaConta(raiz, "five_hour");
        Semana = LerJanelaConta(raiz, "seven_day");

        var modelos = new List<(string, JanelaDeUso)>();
        foreach (var propriedade in raiz.EnumerateObject())
        {
            if (!propriedade.Name.StartsWith("seven_day_", StringComparison.Ordinal)) continue;
            if (LerJanelaConta(raiz, propriedade.Name) is { } janela)
                modelos.Add((NomeDoModelo(propriedade.Name["seven_day_".Length..]), janela));
        }
        PorModelo = modelos;

        Gasto = null;
        if (raiz.TryGetProperty("extra_usage", out var extra) && extra.ValueKind == JsonValueKind.Object
            && extra.TryGetProperty("is_enabled", out var ligado) && ligado.ValueKind == JsonValueKind.True)
        {
            double? usado = Numero(extra, "amount_used"), limite = Numero(extra, "limit");
            double pct = Numero(extra, "utilization") ?? (usado != null && limite is > 0 ? usado.Value / limite.Value * 100 : 0);
            Gasto = new GastoClaude(pct, usado, limite, "monthly", DateTimeOffset.MaxValue);
        }
        Disponivel = CincoHoras != null || Semana != null || Gasto != null;
    }

    private static JanelaDeUso? LerJanelaConta(JsonElement raiz, string nome)
    {
        if (!raiz.TryGetProperty(nome, out var janela) || janela.ValueKind != JsonValueKind.Object) return null;
        double? pct = Numero(janela, "utilization");
        if (pct == null) return null;
        var reinicia = janela.TryGetProperty("resets_at", out var r) && r.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(r.GetString(), out var data) ? data : DateTimeOffset.Now.AddHours(5);
        return new JanelaDeUso(pct.Value, reinicia);
    }

    private static string NomeDoModelo(string id) =>
        id.Length == 0 ? id : char.ToUpper(id[0]) + id[1..].Replace('_', ' ');

    // ---------- arquivo da status line (reserva) ----------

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
