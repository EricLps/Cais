using Cais.Native;

namespace Cais.Services;

/// <summary>Um ícone da bandeja do Windows, lido pela automação de interface.</summary>
internal sealed record ItemBandeja(string Nome, bool Oculto);

/// <summary>
/// Lê e aciona os ícones da bandeja do Windows 11 pela UI Automation (COM nativo). Não existe API pública para
/// isso: a barra do Windows precisa existir (mesmo transparente) e os ícones ocultos exigem abrir o "chevron".
/// Só devolve nomes (a automação não entrega a imagem do ícone) e só aciona o clique esquerdo.
/// </summary>
internal static class BandejaService
{
    private const string ClasseDoExtra = "TopLevelWindowForOverflowXamlIsland";

    /// <summary>Um elemento já lido: cada propriedade é uma chamada entre processos, então lê-se uma vez só.</summary>
    private sealed record Leitura(IUIAutomationElement Elemento, string Id, string Classe, string Nome);

    /// <summary>Lista os ícones da bandeja: primeiro os visíveis, depois os da janela de ícones ocultos.</summary>
    public static List<ItemBandeja> Listar()
    {
        var itens = new List<ItemBandeja>();
        try
        {
            var barra = Ler(Barra());
            foreach (var icone in barra.Where(EhIcone))
                itens.Add(new ItemBandeja(icone.Nome, false));

            var chevron = barra.FirstOrDefault(EhChevron);
            if (chevron != null && AbrirExtra(chevron) is { } extra)
            {
                foreach (var icone in extra)
                    itens.Add(new ItemBandeja(icone.Nome, true));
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
            var barra = Ler(Barra());
            if (!item.Oculto)
            {
                var alvo = barra.FirstOrDefault(i => EhIcone(i) && i.Nome == item.Nome);
                if (alvo != null) Invocar(alvo);
                return;
            }

            var chevron = barra.FirstOrDefault(EhChevron);
            if (chevron == null || AbrirExtra(chevron) is not { } extra) return;
            var oculto = extra.FirstOrDefault(i => i.Nome == item.Nome);
            if (oculto != null) Invocar(oculto);
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao acionar '{item.Nome}' na bandeja", ex);
        }
    }

    private static IUIAutomationElement Barra()
    {
        var janela = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (janela == IntPtr.Zero) throw new InvalidOperationException("Barra de tarefas não encontrada");
        return Uia.Automacao.ElementFromHandle(janela);
    }

    private static List<Leitura> Ler(IUIAutomationElement raiz) =>
        Uia.Todos(raiz, Uia.Descendentes)
            .Select(e => new Leitura(e, e.CurrentAutomationId, e.CurrentClassName, Nome(e)))
            .ToList();

    private static bool EhIcone(Leitura e) => e.Id == "NotifyItemIcon";

    /// <summary>O botão "Mostrar ícones ocultos": o único botão normal da bandeja que não é um ícone de app.</summary>
    private static bool EhChevron(Leitura e) => e.Id == "SystemTrayIcon" && e.Classe == "SystemTray.NormalButton";

    /// <summary>Abre a janela de ícones ocultos e devolve o que há nela.</summary>
    private static List<Leitura>? AbrirExtra(Leitura chevron)
    {
        Invocar(chevron);
        for (int i = 0; i < 15; i++)
        {
            Thread.Sleep(60);
            foreach (var janela in Uia.Todos(Uia.Automacao.GetRootElement(), Uia.Filhos))
            {
                if (janela.CurrentClassName != ClasseDoExtra) continue;
                var icones = Ler(janela).Where(EhIcone).ToList();
                if (icones.Count > 0) return icones;
            }
        }
        return null;
    }

    private static void Invocar(Leitura leitura)
    {
        try
        {
            Uia.Invocar(leitura.Elemento);
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao invocar um elemento da bandeja", ex);
        }
    }

    /// <summary>O nome vem com a dica na segunda linha e às vezes com espaços na frente.</summary>
    private static string Nome(IUIAutomationElement elemento) =>
        elemento.CurrentName.Split('\n')[0].Trim();
}
