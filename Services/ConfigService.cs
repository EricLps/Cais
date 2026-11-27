using System.Text.Json;
using Cais.Models;

namespace Cais.Services;

/// <summary>Lê e grava %APPDATA%\Cais\config.json.</summary>
internal sealed class ConfigService
{
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static string Pasta =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cais");

    public static string Arquivo => Path.Combine(Pasta, "config.json");

    public CaisConfig Config { get; private set; } = new();

    public static ConfigService Carregar()
    {
        var servico = new ConfigService();
        try
        {
            if (File.Exists(Arquivo))
            {
                var json = File.ReadAllText(Arquivo);
                servico.Config = JsonSerializer.Deserialize<CaisConfig>(json, Opcoes) ?? new CaisConfig();
            }
            else
            {
                // Primeira execução: já vem com apps comuns que existirem na máquina.
                servico.Config = new CaisConfig { Fixados = PadroesIniciais.Gerar() };
                servico.Salvar();
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao ler config.json; usando padrões", ex);
            servico.Config = new CaisConfig { Fixados = PadroesIniciais.Gerar() };
        }

        return servico;
    }

    public void Salvar()
    {
        try
        {
            Directory.CreateDirectory(Pasta);
            var temporario = Arquivo + ".tmp";
            File.WriteAllText(temporario, JsonSerializer.Serialize(Config, Opcoes));
            File.Move(temporario, Arquivo, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao salvar config.json", ex);
        }
    }
}
