namespace Cais.Widgets;

/// <summary>
/// Liga o modo "reorganizar widgets": enquanto a página Widgets das configurações está aberta,
/// as cápsulas da barra balançam e podem ser arrastadas para outra posição.
/// </summary>
internal static class ModoEdicaoWidgets
{
    private static bool _ativo;

    public static event Action? Mudou;

    public static bool Ativo
    {
        get => _ativo;
        set
        {
            if (_ativo == value) return;
            _ativo = value;
            Mudou?.Invoke();
        }
    }
}
