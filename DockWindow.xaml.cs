using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Cais.Models;
using Cais.Native;
using Cais.Services;
using Cais.Widgets;

namespace Cais;

public partial class DockWindow : Window
{
    private readonly ConfigService _configService = ConfigService.Carregar();
    private readonly Dictionary<string, SlotApp> _slots = new();
    private List<EntradaDock> _entradas = new();

    private CaisConfig Config => _configService.Config;

    public DockWindow()
    {
        InitializeComponent();

        SourceInitialized += AoInicializarFonte;
        Loaded += AoCarregar;
        SizeChanged += (_, _) => Reposicionar();
        DpiChanged += (_, _) => Reposicionar();
        Closed += AoFechar;
        SystemParameters.StaticPropertyChanged += AoMudarParametroDoSistema;
    }

    // ---------- janela: não pode roubar foco nem aparecer no Alt+Tab ----------

    private void AoInicializarFonte(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var estilo = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        estilo |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(estilo));

        HwndSource.FromHwnd(hwnd)?.AddHook(ProcessarMensagem);
    }

    private static IntPtr ProcessarMensagem(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool tratado)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            tratado = true;
            return new IntPtr(3); // MA_NOACTIVATE: clicar na dock não ativa a janela
        }
        return IntPtr.Zero;
    }

    private void AoCarregar(object sender, RoutedEventArgs e)
    {
        Reconstruir();
        Reposicionar();
    }

    private void AoFechar(object? sender, EventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= AoMudarParametroDoSistema;
    }

    // ---------- posicionamento ----------

    private void AoMudarParametroDoSistema(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "WorkArea" or "PrimaryScreenHeight" or "PrimaryScreenWidth")
            Dispatcher.BeginInvoke(Reposicionar);
    }

    /// <summary>Centraliza embaixo, colada na parte de baixo da área de trabalho.</summary>
    private void Reposicionar()
    {
        if (!IsLoaded || ActualWidth <= 0)
            return;

        if (!NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETWORKAREA, 0, out var area, 0))
            return;

        var dpi = VisualTreeHelper.GetDpi(this);
        Left = ((area.Left + area.Right) / 2.0) / dpi.DpiScaleX - ActualWidth / 2;
        Top = area.Bottom / dpi.DpiScaleY - ActualHeight;
    }

    // ---------- construção da UI ----------

    private static Color CorDeDestaque()
    {
        var c = SystemParameters.WindowGlassColor;
        return Color.FromRgb(c.R, c.G, c.B);
    }

    /// <summary>Monta as entradas e sincroniza os slots na tela.</summary>
    private void Reconstruir()
    {
        _entradas = EntradasService.ConstruirFixados(Config);
        SincronizarSlots();
    }

    private void SincronizarSlots()
    {
        var destaque = CorDeDestaque();
        int tamanho = Config.TamanhoIcone;

        PainelApps.Children.Clear();
        var chavesVivas = new HashSet<string>();

        foreach (var entrada in _entradas)
        {
            chavesVivas.Add(entrada.Chave);
            if (!_slots.TryGetValue(entrada.Chave, out var slot))
            {
                slot = new SlotApp(entrada);
                slot.MouseLeftButtonUp += AoClicarSlot;
                slot.MouseUp += AoSoltarBotaoSlot;
                _slots[entrada.Chave] = slot;
            }

            var caminhoIcone = entrada.CaminhoIcone ?? entrada.AlvoParaAbrir;
            var icone = caminhoIcone != null ? IconeService.Obter(caminhoIcone) : null;
            slot.Atualizar(entrada, tamanho, icone, destaque);
            PainelApps.Children.Add(slot);
        }

        foreach (var chave in _slots.Keys.Where(k => !chavesVivas.Contains(k)).ToList())
            _slots.Remove(chave);
    }

    // ---------- cliques ----------

    private void AoClicarSlot(object sender, MouseButtonEventArgs e)
    {
        if (sender is not SlotApp slot) return;
        bool novaInstancia = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        Acionar(slot, novaInstancia);
        e.Handled = true;
    }

    private void AoSoltarBotaoSlot(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && sender is SlotApp slot)
        {
            Acionar(slot, novaInstancia: true);
            e.Handled = true;
        }
    }

    /// <summary>Clique em um item: abre o app (fases seguintes adicionam alternar/minimizar).</summary>
    private void Acionar(SlotApp slot, bool novaInstancia)
    {
        _ = novaInstancia;
        Abrir(slot);
    }

    private void Abrir(SlotApp slot)
    {
        var alvo = slot.Entrada.AlvoParaAbrir;
        if (alvo == null) return;

        try
        {
            Process.Start(new ProcessStartInfo(alvo) { UseShellExecute = true });
            slot.Pular();
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao abrir '{alvo}'", ex);
        }
    }
}
