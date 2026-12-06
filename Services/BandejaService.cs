using System.Windows.Automation;
using Cais.Native;

namespace Cais.Services;

/// <summary>Um ícone da bandeja do Windows, lido pela automação de interface.</summary>
internal sealed record ItemBandeja(string Nome, bool Oculto);

/// <summary>
/// Lê e aciona os ícones da bandeja do Windows 11 pela UI Automation. Não existe API pública para isso:
/// é preciso que a barra do Windows exista (mesmo transparente) e os ícones ocultos exigem abrir o "chevron".
/// Só devolve nomes (a automação não entrega a imagem do ícone) e só aciona o clique esquerdo.
/// </summary>
internal static class BandejaService
{
    private const string ClasseDoExtra = "TopLevelWindowForOverflowXamlIsland";

    /// <summary>Lista os ícones da bandeja: primeiro os visíveis, depois os da janela de ícones ocultos.</summary>
    public static List<ItemBandeja> Listar()
    {
        var itens = new List<ItemBandeja>();
        try
        {
            var barra = Barra();
            if (barra == null) return itens;

            foreach (var botao in Icones(barra))
                itens.Add(new ItemBandeja(Nome(botao), false));

            var chevron = Chevron(barra);
            if (chevron != null && AbrirExtra(chevron) is { } extra)
            {
                foreach (var botao in Icones(extra))
                    itens.Add(new ItemBandeja(Nome(botao), true));
                Invocar(chevron); // fecha de novo
            }
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao ler a bandeja", ex);
        }
        return itens;
    }

    /// <summary>Clica no ícone com esse nome.</summary>
    public static void Acionar(ItemBandeja item)
    {
        try
        {
            var barra = Barra();
            if (barra == null) return;

            if (!item.Oculto)
            {
                var alvo = Icones(barra).FirstOrDefault(b => Nome(b) == item.Nome);
                if (alvo != null) Invocar(alvo);
                return;
            }

            var chevron = Chevron(barra);
            if (chevron == null || AbrirExtra(chevron) is not { } extra) return;
            var oculto = Icones(extra).FirstOrDefault(b => Nome(b) == item.Nome);
            if (oculto != null) Invocar(oculto);
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao acionar '{item.Nome}' na bandeja", ex);
        }
    }

    private static AutomationElement? Barra()
    {
        var janela = NativeMethods.FindWindow("Shell_TrayWnd", null);
        return janela == IntPtr.Zero ? null : AutomationElement.FromHandle(janela);
    }

    private static IEnumerable<AutomationElement> Icones(AutomationElement raiz)
    {
        var condicao = new PropertyCondition(AutomationElement.AutomationIdProperty, "NotifyItemIcon");
        return raiz.FindAll(TreeScope.Descendants, condicao).Cast<AutomationElement>();
    }

    /// <summary>O botão "Mostrar ícones ocultos": o único botão normal da bandeja sem ser um ícone de app.</summary>
    private static AutomationElement? Chevron(AutomationElement barra)
    {
        var condicao = new AndCondition(
            new PropertyCondition(AutomationElement.AutomationIdProperty, "SystemTrayIcon"),
            new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton"));
        return barra.FindFirst(TreeScope.Descendants, condicao);
    }

    /// <summary>Abre a janela de ícones ocultos e espera ela ficar legível.</summary>
    private static AutomationElement? AbrirExtra(AutomationElement chevron)
    {
        Invocar(chevron);
        var condicao = new PropertyCondition(AutomationElement.ClassNameProperty, ClasseDoExtra);
        for (int i = 0; i < 12; i++)
        {
            Thread.Sleep(60);
            var extra = AutomationElement.RootElement.FindFirst(TreeScope.Children, condicao);
            if (extra != null && Icones(extra).Any()) return extra;
        }
        return null;
    }

    private static void Invocar(AutomationElement elemento)
    {
        if (elemento.TryGetCurrentPattern(InvokePattern.Pattern, out var padrao))
            ((InvokePattern)padrao).Invoke();
    }

    /// <summary>O nome vem com a dica na segunda linha e às vezes com espaços na frente.</summary>
    private static string Nome(AutomationElement elemento) =>
        elemento.Current.Name.Split('\n')[0].Trim();
}
