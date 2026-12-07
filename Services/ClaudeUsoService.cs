using System.Text.Json;
using System.Windows.Threading;

namespace Cais.Services;

/// <summary>
/// Quanto o Claude Code gastou nesta máquina, somando os tokens dos registros locais (~/.claude/projects).
/// Não é a cota do plano (ela não existe localmente): é o consumo que este computador gerou.
/// Lê só o que foi acrescentado aos arquivos desde a última leitura e guarda apenas totais por hora.
/// </summary>
internal sealed class ClaudeUsoService : IDisposable
{
    private sealed class EstadoDoArquivo
    {
        public long Posicao;
        public string UltimoId = "";
        public long UltimoTotal;
        public DateTime UltimaHora;
    }

    private static readonly string Pasta = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");

    private readonly Dispatcher _ui;
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(60) };
    private readonly Dictionary<string, EstadoDoArquivo> _arquivos = new();
    private readonly Dictionary<DateTime, long> _porHora = new();
    private bool _lendo;

    public bool Disponivel { get; private set; }
    public long Ultimas5Horas { get; private set; }
    public long Hoje { get; private set; }
    public long Ultimos7Dias { get; private set; }

    public event Action? Mudou;

    public ClaudeUsoService(Dispatcher ui)
    {
        _ui = ui;
        _relogio.Tick += (_, _) => _ = LerAsync();
    }

    /// <summary>Só lê os registros enquanto o widget está ligado; desligado, esquece tudo para não gastar memória.</summary>
    public void Ativar(bool ligar)
    {
        if (ligar == _relogio.IsEnabled) return;
        if (ligar)
        {
            _relogio.Start();
            _ = LerAsync();
            return;
        }

        _relogio.Stop();
        _arquivos.Clear();
        _porHora.Clear();
        Ultimas5Horas = Hoje = Ultimos7Dias = 0;
        Disponivel = false;
    }

    private async Task LerAsync()
    {
        if (_lendo) return;
        _lendo = true;
        try
        {
            await Task.Run(LerNovidades);
            _ui.Invoke(() =>
            {
                Recalcular();
                Mudou?.Invoke();
            });
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao ler o uso do Claude", ex);
        }
        finally
        {
            _lendo = false;
        }
    }

    private void Recalcular()
    {
        var agora = DateTime.Now;
        var hojeInicio = agora.Date;
        Ultimas5Horas = Hoje = Ultimos7Dias = 0;
        foreach (var (hora, total) in _porHora)
        {
            if (hora > agora.AddHours(-5)) Ultimas5Horas += total;
            if (hora >= hojeInicio) Hoje += total;
            if (hora > agora.AddDays(-7)) Ultimos7Dias += total;
        }
        // Descarta o que passou de 7 dias.
        foreach (var velha in _porHora.Keys.Where(h => h < agora.AddDays(-8)).ToList())
            _porHora.Remove(velha);
        Disponivel = Directory.Exists(Pasta);
    }

    private void LerNovidades()
    {
        if (!Directory.Exists(Pasta)) return;
        var limite = DateTime.Now.AddDays(-8);

        foreach (var caminho in Directory.EnumerateFiles(Pasta, "*.jsonl", SearchOption.AllDirectories))
        {
            var info = new FileInfo(caminho);
            if (info.LastWriteTime < limite) continue;

            if (!_arquivos.TryGetValue(caminho, out var estado))
                _arquivos[caminho] = estado = new EstadoDoArquivo();
            if (info.Length < estado.Posicao) estado.Posicao = 0; // arquivo recriado
            if (info.Length == estado.Posicao) continue;

            using var fluxo = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            fluxo.Seek(estado.Posicao, SeekOrigin.Begin);
            using var leitor = new StreamReader(fluxo);
            string? linha;
            long lido = estado.Posicao;
            while ((linha = leitor.ReadLine()) != null)
            {
                // Linha ainda incompleta (o Claude está escrevendo): lê na próxima vez.
                if (!linha.EndsWith('}')) break;
                lido += System.Text.Encoding.UTF8.GetByteCount(linha) + 1;
                if (linha.Contains("\"usage\"")) Processar(linha, estado);
            }
            estado.Posicao = Math.Min(lido, info.Length);
        }
    }

    private void Processar(string linha, EstadoDoArquivo estado)
    {
        try
        {
            using var documento = JsonDocument.Parse(linha);
            var raiz = documento.RootElement;
            if (!raiz.TryGetProperty("message", out var mensagem) ||
                !mensagem.TryGetProperty("usage", out var uso) ||
                !raiz.TryGetProperty("timestamp", out var carimbo) ||
                !DateTime.TryParse(carimbo.GetString(), null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var utc))
                return;

            long Valor(string nome) => uso.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;
            long total = Valor("input_tokens") + Valor("output_tokens") + Valor("cache_creation_input_tokens");
            string id = mensagem.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "";
            var hora = utc.ToLocalTime();
            hora = new DateTime(hora.Year, hora.Month, hora.Day, hora.Hour, 0, 0);

            // A mesma mensagem aparece em linhas seguidas enquanto é transmitida: vale a última.
            if (id.Length > 0 && id == estado.UltimoId)
                _porHora[estado.UltimaHora] = _porHora.GetValueOrDefault(estado.UltimaHora) - estado.UltimoTotal;

            _porHora[hora] = _porHora.GetValueOrDefault(hora) + total;
            estado.UltimoId = id;
            estado.UltimoTotal = total;
            estado.UltimaHora = hora;
        }
        catch (JsonException)
        {
            // linha que não é JSON válido: ignora
        }
    }

    public void Dispose() => _relogio.Stop();
}
