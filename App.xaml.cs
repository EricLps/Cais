using System.Windows;
using System.Windows.Threading;
using Cais.Services;

namespace Cais;

public partial class App : Application
{
    private static Mutex? _mutexInstanciaUnica;
    private GerenciadorDocks? _gerenciador;

    protected override void OnStartup(StartupEventArgs e)
    {
        // Socorro: "Cais.exe --restaurar-barra" devolve a barra do Windows se a Cais foi encerrada à força.
        if (e.Args.Contains("--restaurar-barra"))
        {
            BarraTarefaService.RestaurarForcado();
            Shutdown();
            return;
        }

        // Só uma instância por usuário.
        _mutexInstanciaUnica = new Mutex(initiallyOwned: true, "Cais.InstanciaUnica.EricLps", out bool primeira);
        if (!primeira)
        {
            Shutdown();
            return;
        }

        base.OnStartup(e);

        // Se o processo terminar de qualquer jeito normal, a barra do Windows volta.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => BarraTarefaService.Restaurar();
        DispatcherUnhandledException += AoErroNaoTratado;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Erro("Exceção não tratada (AppDomain)", args.ExceptionObject as Exception);

        // Cor de destaque do Windows para sliders e indicadores.
        var vidro = SystemParameters.WindowGlassColor;
        Resources["PincelDestaque"] = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(vidro.R, vidro.G, vidro.B));

        _gerenciador = new GerenciadorDocks(Dispatcher);
        _gerenciador.Iniciar();
        MemoriaService.Iniciar();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _gerenciador?.Encerrar();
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

    private static void AoErroNaoTratado(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Erro("Exceção não tratada (Dispatcher)", e.Exception);
        e.Handled = true; // a dock não deve cair por causa de um erro isolado
    }
}
