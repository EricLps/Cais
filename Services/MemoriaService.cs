using System.Windows.Threading;
using Cais.Native;

namespace Cais.Services;

/// <summary>
/// Devolve ao Windows as páginas de memória que o app não está usando. Depois de iniciar (e de tempos em tempos)
/// o runtime e o WPF deixam centenas de páginas residentes que raramente voltam a ser lidas; elas retornam
/// sozinhas se forem necessárias. É isso que o Gerenciador de Tarefas mostra como "memória" do app.
/// </summary>
internal static class MemoriaService
{
    private static readonly DispatcherTimer Periodico = new() { Interval = TimeSpan.FromMinutes(2) };
    private static readonly DispatcherTimer Unico = new() { Interval = TimeSpan.FromSeconds(5) };

    public static void Iniciar()
    {
        Periodico.Tick += (_, _) => Compactar();
        Periodico.Start();

        Unico.Tick += (_, _) =>
        {
            Unico.Stop();
            Compactar();
        };
        Unico.Start();
    }

    /// <summary>Agenda uma compactação curta (ex.: depois de fechar o mixer).</summary>
    public static void Agendar()
    {
        Unico.Stop();
        Unico.Start();
    }

    private static void Compactar()
    {
        GC.Collect(2, GCCollectionMode.Optimized, blocking: false);
        NativeMethods.EmptyWorkingSet(NativeMethods.GetCurrentProcess());
    }
}
