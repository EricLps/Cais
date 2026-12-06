using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Cais.Models;
using Cais.Native;
using Cais.Services;
using Cais.Widgets;

namespace Cais;

// Arrastar e soltar: fixar (do Explorer), reordenar e remover (arrastando pra longe da barra).
public partial class DockWindow
{
    private const string FormatoSlot = "Cais.Slot";

    private readonly Border _marcadorDrop = new()
    {
        Width = 3,
        CornerRadius = new CornerRadius(1.5),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Bottom,
        IsHitTestVisible = false,
        Visibility = Visibility.Collapsed
    };

    private Point? _inicioArraste;
    private SlotApp? _slotPressionado;

    private void IniciarArrastar()
    {
        Raiz.Children.Add(_marcadorDrop);
        DragEnter += AoArrastarSobre;
        DragOver += AoArrastarSobre;
        DragLeave += (_, _) => EsconderMarcador();
        Drop += AoSoltar;
    }

    // ---------- iniciar o arraste de um ícone fixado ----------

    private void AoPressionarSlot(object sender, MouseButtonEventArgs e)
    {
        if (sender is SlotApp slot && slot.Entrada.Fixado)
        {
            _slotPressionado = slot;
            _inicioArraste = e.GetPosition(this);
        }
    }

    private void AoMoverSlot(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _slotPressionado == null || _inicioArraste is not Point inicio)
            return;

        var atual = e.GetPosition(this);
        if (Math.Abs(atual.X - inicio.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(atual.Y - inicio.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var slot = _slotPressionado;
        _slotPressionado = null;
        _inicioArraste = null;
        ExecutarArraste(slot);
    }

    private void ExecutarArraste(SlotApp slot)
    {
        var chave = slot.Entrada.Chave;
        slot.Opacity = 0.35;
        DragDropEffects efeito;
        try
        {
            efeito = DragDrop.DoDragDrop(slot, new DataObject(FormatoSlot, chave), DragDropEffects.Move);
        }
        finally
        {
            slot.Opacity = 1;
            EsconderMarcador();
        }

        // Soltou fora da dock, bem acima da barra: remove (como no macOS).
        if (efeito == DragDropEffects.None && NativeMethods.GetCursorPos(out var cursor))
        {
            double escala = VisualTreeHelper.GetDpi(this).DpiScaleY;
            double topoBarra = Barra.PointToScreen(new Point(0, 0)).Y;
            if (cursor.Y < topoBarra - 40 * escala)
                RemoverFixado(chave);
        }
    }

    // ---------- alvo do arraste ----------

    private void AoArrastarSobre(object sender, DragEventArgs e)
    {
        bool interno = e.Data.GetDataPresent(FormatoSlot);
        bool arquivos = e.Data.GetDataPresent(DataFormats.FileDrop);

        e.Effects = interno ? DragDropEffects.Move : arquivos ? DragDropEffects.Link : DragDropEffects.None;
        if (interno || arquivos)
            MostrarMarcador(IndiceDeInsercao(e.GetPosition(PainelApps).X));
        e.Handled = true;
    }

    private void AoSoltar(object sender, DragEventArgs e)
    {
        int indice = IndiceDeInsercao(e.GetPosition(PainelApps).X);
        EsconderMarcador();

        if (e.Data.GetDataPresent(FormatoSlot) && e.Data.GetData(FormatoSlot) is string chave)
        {
            ReordenarFixado(chave, indice);
            e.Effects = DragDropEffects.Move;
        }
        else if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] caminhos)
        {
            int posicaoConfig = IndiceNaConfig(indice);
            foreach (var caminho in caminhos)
            {
                if (FixarCaminho(caminho, posicaoConfig))
                    posicaoConfig++;
            }
            e.Effects = DragDropEffects.Link;
        }
        e.Handled = true;
    }

    /// <summary>Posição (entre os fixados) onde o item cairia, conforme o X do mouse no painel.</summary>
    private int IndiceDeInsercao(double x)
    {
        for (int i = 0; i < _fixados.Count; i++)
        {
            if (!_slots.TryGetValue(_fixados[i].Chave, out var slot)) continue;
            double centro = slot.TranslatePoint(new Point(slot.ActualWidth / 2, 0), PainelApps).X;
            if (x < centro) return i;
        }
        return _fixados.Count;
    }

    /// <summary>Converte um índice entre os fixados visíveis para o índice na lista da configuração.</summary>
    private int IndiceNaConfig(int indiceVisivel)
    {
        if (indiceVisivel >= _fixados.Count)
            return Config.Fixados.Count;

        int naConfig = Config.Fixados.FindIndex(i => ChaveDoItem(i) == _fixados[indiceVisivel].Chave);
        return naConfig < 0 ? Config.Fixados.Count : naConfig;
    }

    private static string ChaveDoItem(ItemFixado item) => "fix:" + item.Caminho.ToLowerInvariant();

    // ---------- marcador de posição ----------

    private void MostrarMarcador(int indice)
    {
        if (_fixados.Count == 0 || !_slots.TryGetValue(_fixados[0].Chave, out var primeiro))
            return;

        double x;
        double altura = primeiro.Tamanho + 12;
        if (indice < _fixados.Count && _slots.TryGetValue(_fixados[indice].Chave, out var alvo))
            x = alvo.TranslatePoint(new Point(0, 0), Raiz).X;
        else if (_slots.TryGetValue(_fixados[^1].Chave, out var ultimo))
            x = ultimo.TranslatePoint(new Point(ultimo.ActualWidth, 0), Raiz).X;
        else
            return;

        _marcadorDrop.Background = new SolidColorBrush(CorDeDestaque());
        _marcadorDrop.Height = altura;
        // 8 (margem da barra) + 1 (borda) + 8 (padding) + 10 (linha do indicador) = 27
        _marcadorDrop.Margin = new Thickness(x - 1.5, 0, 0, 27);
        _marcadorDrop.Visibility = Visibility.Visible;
    }

    private void EsconderMarcador() => _marcadorDrop.Visibility = Visibility.Collapsed;

    // ---------- alterações na lista de fixados ----------

    private bool FixarCaminho(string caminho, int posicaoConfig)
    {
        bool valido = Directory.Exists(caminho) ||
            (File.Exists(caminho) && (caminho.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                                      caminho.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)));
        if (!valido) return false;

        if (Config.Fixados.Any(i => string.Equals(i.Caminho, caminho, StringComparison.OrdinalIgnoreCase)))
            return false;

        posicaoConfig = Math.Clamp(posicaoConfig, 0, Config.Fixados.Count);
        Config.Fixados.Insert(posicaoConfig, new ItemFixado { Caminho = caminho });
        _configService.Salvar();
        _gerenciador.Atualizar();
        return true;
    }

    private void ReordenarFixado(string chave, int indiceVisivel)
    {
        int origem = Config.Fixados.FindIndex(i => ChaveDoItem(i) == chave);
        if (origem < 0) return;

        int destino = IndiceNaConfig(indiceVisivel);
        var item = Config.Fixados[origem];
        Config.Fixados.RemoveAt(origem);
        if (origem < destino) destino--;
        Config.Fixados.Insert(Math.Clamp(destino, 0, Config.Fixados.Count), item);

        _configService.Salvar();
        _gerenciador.Atualizar();
    }

    private void RemoverFixado(string chave)
    {
        if (Config.Fixados.RemoveAll(i => ChaveDoItem(i) == chave) == 0) return;
        _configService.Salvar();
        _gerenciador.Atualizar();
    }
}
