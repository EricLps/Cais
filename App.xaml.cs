using System.Windows;

namespace Cais;

public partial class App : Application
{
    private static Mutex? _mutexInstanciaUnica;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Só uma instância por usuário.
        _mutexInstanciaUnica = new Mutex(initiallyOwned: true, "Cais.InstanciaUnica.EricLps", out bool primeira);
        if (!primeira)
        {
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _mutexInstanciaUnica?.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // mutex não pertencia a esta thread (segunda instância): ignora
        }
        _mutexInstanciaUnica?.Dispose();
        base.OnExit(e);
    }
}
