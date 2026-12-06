using System.Runtime.InteropServices;

namespace Cais.Native;

// Interop mínimo do COM IUIAutomation. O wrapper gerenciado (System.Windows.Automation) do .NET moderno
// não enxerga a barra de tarefas do Windows 11, mas o COM nativo sim. Só os métodos usados têm assinatura:
// os outros são apenas espaços na tabela virtual, na ordem exata da interface.

[ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")]
internal class CUIAutomation { }

[ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IUIAutomation
{
    void _CompareElements();
    void _CompareRuntimeIds();
    IUIAutomationElement GetRootElement();
    IUIAutomationElement ElementFromHandle(IntPtr hwnd);
    void _ElementFromPoint();
    void _GetFocusedElement();
    void _GetRootElementBuildCache();
    void _ElementFromHandleBuildCache();
    void _ElementFromPointBuildCache();
    void _GetFocusedElementBuildCache();
    void _CreateTreeWalker();
    void _ControlViewWalker();
    void _ContentViewWalker();
    void _RawViewWalker();
    void _RawViewCondition();
    void _ControlViewCondition();
    void _ContentViewCondition();
    void _CreateCacheRequest();
    IUIAutomationCondition CreateTrueCondition();
}

[ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IUIAutomationCondition { }

[ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IUIAutomationElement
{
    void _SetFocus();
    void _GetRuntimeId();
    void _FindFirst();
    IUIAutomationElementArray FindAll(int escopo, IUIAutomationCondition condicao);
    void _FindFirstBuildCache();
    void _FindAllBuildCache();
    void _BuildUpdatedCache();
    void _GetCurrentPropertyValue();
    void _GetCurrentPropertyValueEx();
    void _GetCachedPropertyValue();
    void _GetCachedPropertyValueEx();
    void _GetCurrentPatternAs();
    void _GetCachedPatternAs();
    [return: MarshalAs(UnmanagedType.IUnknown)]
    object GetCurrentPattern(int padrao);
    void _GetCachedPattern();
    void _GetCachedParent();
    void _GetCachedChildren();
    int CurrentProcessId { get; }
    int CurrentControlType { get; }
    string CurrentLocalizedControlType { get; }
    string CurrentName { get; }
    string CurrentAcceleratorKey { get; }
    string CurrentAccessKey { get; }
    bool CurrentHasKeyboardFocus { get; }
    bool CurrentIsKeyboardFocusable { get; }
    bool CurrentIsEnabled { get; }
    string CurrentAutomationId { get; }
    string CurrentClassName { get; }
}

[ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IUIAutomationElementArray
{
    int Length { get; }
    IUIAutomationElement GetElement(int indice);
}

[ComImport, Guid("fb377fbe-8ea6-46d5-9c73-6499642d3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IUIAutomationInvokePattern
{
    void Invoke();
}

internal static class Uia
{
    public const int Filhos = 2;
    public const int Descendentes = 4;
    public const int PadraoInvocar = 10000;

    private static IUIAutomation? _automacao;
    public static IUIAutomation Automacao => _automacao ??= (IUIAutomation)new CUIAutomation();

    public static List<IUIAutomationElement> Todos(IUIAutomationElement raiz, int escopo)
    {
        var lista = new List<IUIAutomationElement>();
        var matriz = raiz.FindAll(escopo, Automacao.CreateTrueCondition());
        for (int i = 0; i < matriz.Length; i++)
            lista.Add(matriz.GetElement(i));
        return lista;
    }

    public static void Invocar(IUIAutomationElement elemento) =>
        ((IUIAutomationInvokePattern)elemento.GetCurrentPattern(PadraoInvocar)).Invoke();
}
