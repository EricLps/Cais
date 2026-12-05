using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Cais.Models;
using Cais.Services;
using Cais.Widgets;

namespace Cais;

// Menus de contexto: no ícone e na barra.
public partial class DockWindow
{
    private void IniciarMenus()
    {
        var menuBarra = new ContextMenu();
        Barra.ContextMenu = menuBarra;
        Barra.ContextMenuOpening += (_, _) => MontarMenuBarra(menuBarra);
    }

    // ---------- menu do ícone ----------

    private void PrepararMenuDoSlot(SlotApp slot)
    {
        var menu = new ContextMenu();
        slot.ContextMenu = menu;
        slot.ContextMenuOpening += (_, _) => MontarMenuDoSlot(menu, slot);
    }

    private void MontarMenuDoSlot(ContextMenu menu, SlotApp slot)
    {
        menu.Items.Clear();
        var entrada = slot.Entrada;

        var abrir = new MenuItem { Header = entrada.Aberto ? "Nova janela" : "Abrir" };
        abrir.Click += (_, _) => Abrir(slot);
        menu.Items.Add(abrir);

        if (entrada.Fixado)
        {
            var remover = new MenuItem { Header = "Remover da dock" };
            remover.Click += (_, _) => RemoverFixado(entrada.Chave);
            menu.Items.Add(remover);
        }
        else if (entrada.Exe != null)
        {
            var manter = new MenuItem { Header = "Manter na dock" };
            manter.Click += (_, _) => FixarCaminho(entrada.Exe, Config.Fixados.Count);
            menu.Items.Add(manter);
        }

        var caminho = entrada.ArquivoFixado ?? entrada.Exe;
        if (caminho != null)
        {
            var explorador = new MenuItem { Header = "Mostrar no Explorador" };
            explorador.Click += (_, _) => MostrarNoExplorador(caminho);
            menu.Items.Add(explorador);
        }

        if (entrada.Aberto)
        {
            menu.Items.Add(new Separator());
            var janelas = entrada.Janelas.ToList();
            var fechar = new MenuItem { Header = janelas.Count > 1 ? $"Fechar {janelas.Count} janelas" : "Fechar janela" };
            fechar.Click += (_, _) => AtivadorJanelas.Fechar(janelas);
            menu.Items.Add(fechar);
        }
    }

    private static void MostrarNoExplorador(string caminho)
    {
        try
        {
            if (Directory.Exists(caminho))
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{caminho}\"") { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{caminho}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Erro("Falha ao mostrar no Explorador", ex);
        }
    }

    // ---------- menu da barra ----------

    private void MontarMenuBarra(ContextMenu menu)
    {
        menu.Items.Clear();

        var configuracoes = new MenuItem { Header = "Configurações…" };
        configuracoes.Click += (_, _) => AbrirOpcoes();
        menu.Items.Add(configuracoes);
        menu.Items.Add(new Separator());

        var sair = new MenuItem { Header = "Sair" };
        sair.Click += (_, _) => Sair();
        menu.Items.Add(sair);
    }

    private async Task ConfigurarCidadeAsync()
    {
        if (_clima == null) return;

        var cidade = DialogoTexto.Pedir("Cidade do clima", "Digite o nome da cidade (ex.: São Paulo):", Config.Cidade);
        if (string.IsNullOrWhiteSpace(cidade)) return;

        if (await _clima.TrocarCidadeAsync(cidade))
        {
            Config.Cidade = cidade;
            _configService.Salvar();
        }
        else
        {
            MessageBox.Show($"Não foi possível encontrar \"{cidade}\" (ou está sem internet).",
                "Cais — Clima", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void AbrirPastaDeConfiguracoes()
    {
        Directory.CreateDirectory(ConfigService.Pasta);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{ConfigService.Pasta}\"") { UseShellExecute = true });
    }

    private void Sair()
    {
        BarraTarefaService.Restaurar();
        Application.Current.Shutdown();
    }
}
