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
    private static readonly (string Nome, int Tamanho)[] Tamanhos =
    {
        ("Pequeno", 44), ("Médio", 56), ("Grande", 68), ("Extra grande", 80)
    };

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

        var opcoes = new MenuItem { Header = "Opções e aparência…" };
        opcoes.Click += (_, _) => AbrirOpcoes();
        menu.Items.Add(opcoes);
        menu.Items.Add(new Separator());

        var ampliacao = new MenuItem { Header = "Ampliação dos ícones", IsCheckable = true, IsChecked = Config.Ampliacao };
        ampliacao.Click += (_, _) =>
        {
            Config.Ampliacao = ampliacao.IsChecked;
            AplicarAparencia();
            _configService.Salvar();
        };
        menu.Items.Add(ampliacao);

        var tamanhos = new MenuItem { Header = "Tamanho dos ícones" };
        foreach (var (nome, tamanho) in Tamanhos)
        {
            var item = new MenuItem { Header = $"{nome} ({tamanho})", IsChecked = Config.TamanhoIcone == tamanho };
            item.Click += (_, _) =>
            {
                Config.TamanhoIcone = tamanho;
                _configService.Salvar();
                Atualizar();
            };
            tamanhos.Items.Add(item);
        }
        menu.Items.Add(tamanhos);
        menu.Items.Add(new Separator());

        var ocultarBarra = new MenuItem
        {
            Header = "Ocultar a barra de tarefas do Windows", IsCheckable = true, IsChecked = Config.OcultarBarraTarefas
        };
        ocultarBarra.Click += (_, _) =>
        {
            Config.OcultarBarraTarefas = ocultarBarra.IsChecked;
            BarraTarefaService.OcultarAutomaticamente(Config.OcultarBarraTarefas);
            _configService.Salvar();
        };
        menu.Items.Add(ocultarBarra);

        var iniciar = new MenuItem { Header = "Iniciar com o Windows", IsCheckable = true, IsChecked = InicioAutomaticoService.Ativo };
        iniciar.Click += (_, _) =>
        {
            try
            {
                InicioAutomaticoService.Definir(iniciar.IsChecked);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao alterar início automático", ex);
            }
        };
        menu.Items.Add(iniciar);
        menu.Items.Add(new Separator());

        var cidade = new MenuItem { Header = "Configurar cidade do clima…" };
        cidade.Click += async (_, _) => await ConfigurarCidadeAsync();
        menu.Items.Add(cidade);

        var pasta = new MenuItem { Header = "Abrir pasta de configurações" };
        pasta.Click += (_, _) => AbrirPastaDeConfiguracoes();
        menu.Items.Add(pasta);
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
