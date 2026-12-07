using System.Media;
using System.Windows.Threading;

namespace Cais.Services;

/// <summary>Contagem regressiva compartilhada por todas as barras: escolher a duração, iniciar, pausar e zerar.</summary>
internal sealed class TemporizadorService : IDisposable
{
    private readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private DateTime _fim;

    public TimeSpan Duracao { get; private set; } = TimeSpan.FromMinutes(25);
    public TimeSpan Restante { get; private set; } = TimeSpan.FromMinutes(25);
    public bool Correndo { get; private set; }
    /// <summary>A contagem chegou a zero e ainda não foi reconhecida.</summary>
    public bool Terminou { get; private set; }

    public event Action? Mudou;

    public TemporizadorService()
    {
        _relogio.Tick += (_, _) => Passo();
    }

    public void Escolher(TimeSpan duracao)
    {
        Parar();
        Duracao = Restante = duracao;
        Terminou = false;
        Mudou?.Invoke();
    }

    public void AlternarIniciarPausar()
    {
        if (Terminou)
        {
            Zerar();
            return;
        }
        if (Correndo)
        {
            Restante = _fim - DateTime.Now;
            Parar();
        }
        else
        {
            if (Restante <= TimeSpan.Zero) Restante = Duracao;
            _fim = DateTime.Now + Restante;
            Correndo = true;
            _relogio.Start();
        }
        Mudou?.Invoke();
    }

    public void Zerar()
    {
        Parar();
        Restante = Duracao;
        Terminou = false;
        Mudou?.Invoke();
    }

    private void Parar()
    {
        Correndo = false;
        _relogio.Stop();
    }

    private void Passo()
    {
        var falta = _fim - DateTime.Now;
        if (falta <= TimeSpan.Zero)
        {
            Parar();
            Restante = TimeSpan.Zero;
            Terminou = true;
            SystemSounds.Asterisk.Play();
        }
        else
        {
            Restante = falta;
        }
        Mudou?.Invoke();
    }

    public void Dispose() => _relogio.Stop();
}
