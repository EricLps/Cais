using System.Diagnostics;
using System.Windows.Controls;
using Cais.Services;

namespace Cais.Widgets;

/// <summary>Monta o menu de contexto do volume: saídas de áudio, mais configurações, mixer e atalhos.</summary>
internal static class MenuVolume
{
    /// <summary>Menu completo (botão direito no widget de volume).</summary>
    public static void Montar(ItemCollection itens, VolumeService volume, Action abrirConfiguracoes, Action sair)
    {
        itens.Clear();
        PreencherDispositivos(itens, volume);
        itens.Add(new Separator());

        var mais = new MenuItem { Header = "Mais configurações" };
        mais.Items.Add(Item("Configurações de som", () => Abrir("ms-settings:sound")));
        mais.Items.Add(Item("Dispositivos de reprodução", () => PainelDeSom(0)));
        mais.Items.Add(Item("Dispositivos de gravação", () => PainelDeSom(1)));
        mais.Items.Add(Item("Sons", () => PainelDeSom(2)));
        itens.Add(mais);
        itens.Add(new Separator());

        itens.Add(Item("Mixer de volume", () => Abrir("ms-settings:apps-volume")));
        itens.Add(Item("Configurações", abrirConfiguracoes));
        itens.Add(Item("Sair", sair));
    }

    /// <summary>Lista as saídas de áudio; a atual vem marcada e clicar em outra a torna o padrão.</summary>
    public static void PreencherDispositivos(ItemCollection itens, VolumeService volume)
    {
        var dispositivos = volume.ListarDispositivosSaida();
        if (dispositivos.Count == 0)
        {
            itens.Add(new MenuItem { Header = "Nenhuma saída de áudio ativa", IsEnabled = false });
            return;
        }

        foreach (var dispositivo in dispositivos)
        {
            var item = new MenuItem { Header = dispositivo.Nome, IsChecked = dispositivo.Padrao };
            var id = dispositivo.Id;
            item.Click += (_, _) => volume.DefinirDispositivoPadrao(id);
            itens.Add(item);
        }
    }

    private static MenuItem Item(string titulo, Action acao)
    {
        var item = new MenuItem { Header = titulo };
        item.Click += (_, _) => acao();
        return item;
    }

    private static void Abrir(string alvo)
    {
        try
        {
            Process.Start(new ProcessStartInfo(alvo) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Erro($"Falha ao abrir '{alvo}'", ex);
        }
    }

    /// <summary>Abre o painel clássico de som (mmsys.cpl) na aba indicada: 0 reprodução, 1 gravação, 2 sons.</summary>
    private static void PainelDeSom(int aba)
    {
        try
        {
            Process.Start(new ProcessStartInfo("rundll32.exe", $"shell32.dll,Control_RunDLL mmsys.cpl,,{aba}") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao abrir o painel de som", ex);
        }
    }
}
