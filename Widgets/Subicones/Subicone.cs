using System.Diagnostics;
using System.Windows;
using Cais.Services;

namespace Cais.Widgets.Subicones;

/// <summary>Um atalho pequeno da barra (microfone, som, rede...). A pessoa escolhe quais aparecem.</summary>
internal abstract class Subicone
{
    public abstract string Id { get; }
    public abstract string Nome { get; }

    /// <summary>Texto da dica (pode mudar com o estado).</summary>
    public virtual string Dica => Nome;

    /// <summary>Se o painel deve fechar depois de acionar (atalhos que abrem outra janela).</summary>
    public virtual bool FechaPainelAoAcionar => false;

    public abstract FrameworkElement CriarIcone(double tamanho);

    /// <summary>Se não for nulo, o subícone abre este painel em vez de executar <see cref="Acionar"/>.</summary>
    public virtual FrameworkElement? CriarPainelProprio(Action fechar) => null;
    public abstract void Acionar();

    /// <summary>O estado mudou: o ícone e a dica devem ser refeitos.</summary>
    public event Action? Mudou;
    protected void Notificar() => Mudou?.Invoke();

    protected static void AbrirConfiguracao(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao abrir '{uri}'", ex);
        }
    }
}

internal sealed class SubiconeBandeja : Subicone
{
    public override string Id => "bandeja";
    public override string Nome => "Bandeja";
    public override string Dica => "Ícones da bandeja do Windows";

    public override FrameworkElement CriarIcone(double tamanho) => IconesSubicones.Bandeja(tamanho);
    public override void Acionar() { }
    public override FrameworkElement? CriarPainelProprio(Action fechar) => PainelBandeja.Criar(fechar);
}

internal sealed class SubiconeMicrofone : Subicone
{
    private readonly MicrofoneService _microfone;

    public SubiconeMicrofone(MicrofoneService microfone)
    {
        _microfone = microfone;
        _microfone.Mudou += Notificar;
    }

    public override string Id => "microfone";
    public override string Nome => "Microfone";
    public override string Dica => !_microfone.Disponivel ? "Microfone indisponível"
        : _microfone.Mudo ? "Microfone mudo — clique para ativar" : "Microfone ligado — clique para silenciar";

    public override FrameworkElement CriarIcone(double tamanho) => IconesSubicones.Microfone(_microfone.Mudo, tamanho);
    public override void Acionar() => _microfone.AlternarMudo();
}

internal sealed class SubiconeSom : Subicone
{
    private readonly VolumeService _volume;

    public SubiconeSom(VolumeService volume)
    {
        _volume = volume;
        _volume.Mudou += Notificar;
    }

    public override string Id => "som";
    public override string Nome => "Som";
    public override string Dica => _volume.Mudo ? "Som mudo — clique para ativar" : "Som ligado — clique para silenciar";

    public override FrameworkElement CriarIcone(double tamanho) => IconesVolume.Criar(_volume.Nivel, _volume.Mudo, tamanho);
    public override void Acionar() => _volume.AlternarMudo();
}

/// <summary>Atalho que abre uma página de configurações do Windows.</summary>
internal sealed class SubiconeConfiguracao : Subicone
{
    private readonly string _uri;
    private readonly Func<double, FrameworkElement> _icone;

    public SubiconeConfiguracao(string id, string nome, string uri, Func<double, FrameworkElement> icone)
    {
        Id = id;
        Nome = nome;
        _uri = uri;
        _icone = icone;
    }

    public override string Id { get; }
    public override string Nome { get; }
    public override bool FechaPainelAoAcionar => true;
    public override string Dica => $"{Nome} — abrir configurações";

    public override FrameworkElement CriarIcone(double tamanho) => _icone(tamanho);
    public override void Acionar() => AbrirConfiguracao(_uri);
}

/// <summary>Todos os subícones disponíveis, na ordem em que aparecem.</summary>
internal sealed class CatalogoSubicones
{
    public IReadOnlyList<Subicone> Todos { get; }

    public CatalogoSubicones(VolumeService volume, MicrofoneService microfone)
    {
        // O modo foco mudou de página nas configurações do Windows 11.
        string foco = Environment.OSVersion.Version.Build >= 22000 ? "ms-settings:quietmomentshome" : "ms-settings:quiethours";

        Todos = new Subicone[]
        {
            new SubiconeMicrofone(microfone),
            new SubiconeSom(volume),
            new SubiconeBandeja(),
            new SubiconeConfiguracao("rede", "Wi-Fi e rede", "ms-settings:network", IconesSubicones.Rede),
            new SubiconeConfiguracao("bluetooth", "Bluetooth", "ms-settings:bluetooth", IconesSubicones.Bluetooth),
            new SubiconeConfiguracao("foco", "Foco", foco, IconesSubicones.Foco),
        };
    }

    /// <summary>Os subícones escolhidos, na ordem do catálogo.</summary>
    public List<Subicone> Escolhidos(IEnumerable<string> ids)
    {
        var conjunto = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        return Todos.Where(s => conjunto.Contains(s.Id)).ToList();
    }
}
