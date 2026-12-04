using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Cais.Widgets;

/// <summary>Diálogo simples e escuro para pedir um texto (cidade, atalho...).</summary>
internal sealed class DialogoTexto : Window
{
    private readonly TextBox _caixa = new() { Padding = new Thickness(6, 4, 6, 4), FontSize = 14, MinWidth = 300 };

    private DialogoTexto(string titulo, string instrucao, string valorInicial)
    {
        Title = titulo;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(32, 32, 36));
        Foreground = Brushes.White;

        var ok = new Button { Content = "OK", IsDefault = true, Width = 80, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(0, 4, 0, 4) };
        var cancelar = new Button { Content = "Cancelar", IsCancel = true, Width = 80, Padding = new Thickness(0, 4, 0, 4) };
        ok.Click += (_, _) => DialogResult = true;

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        botoes.Children.Add(ok);
        botoes.Children.Add(cancelar);

        var raiz = new StackPanel { Margin = new Thickness(18) };
        raiz.Children.Add(new TextBlock { Text = instrucao, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap, MaxWidth = 380 });
        raiz.Children.Add(_caixa);
        raiz.Children.Add(botoes);
        Content = raiz;

        _caixa.Text = valorInicial;
        Loaded += (_, _) =>
        {
            Activate();
            _caixa.Focus();
            _caixa.SelectAll();
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) DialogResult = false; };
    }

    /// <summary>Mostra o diálogo. Devolve o texto digitado ou nulo se cancelado.</summary>
    public static string? Pedir(string titulo, string instrucao, string valorInicial)
    {
        var dialogo = new DialogoTexto(titulo, instrucao, valorInicial);
        return dialogo.ShowDialog() == true ? dialogo._caixa.Text.Trim() : null;
    }
}
