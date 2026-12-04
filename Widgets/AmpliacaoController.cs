using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Cais.Widgets;

/// <summary>
/// Ampliação dos ícones no hover, estilo macOS (curva de cosseno). Opcional.
/// A animação só roda (CompositionTarget.Rendering ligado) enquanto algo estiver se movendo;
/// parada, não consome CPU.
/// </summary>
internal sealed class AmpliacaoController
{
    private const double EscalaMaxima = 1.65;
    private const double AlcanceEmSlots = 2.6;

    private readonly Panel _painel;
    private readonly Dictionary<UIElement, double> _escalas = new();
    private readonly Dictionary<UIElement, TranslateTransform> _deslocamentos = new();
    private double? _mouseX;
    private bool _rodando;
    private bool _ativa;
    private TimeSpan _ultimoQuadro;

    public AmpliacaoController(Panel painel) => _painel = painel;

    public bool Ativa
    {
        get => _ativa;
        set
        {
            _ativa = value;
            if (!value)
            {
                _mouseX = null;
                Iniciar(); // anima de volta ao normal e para sozinho
            }
        }
    }

    public void MouseMoveu(double x)
    {
        if (!_ativa) return;
        _mouseX = x;
        Iniciar();
    }

    public void MouseSaiu()
    {
        _mouseX = null;
        Iniciar();
    }

    private void Iniciar()
    {
        if (_rodando) return;
        _rodando = true;
        _ultimoQuadro = TimeSpan.Zero;
        CompositionTarget.Rendering += AoQuadro;
    }

    private void Parar()
    {
        CompositionTarget.Rendering -= AoQuadro;
        _rodando = false;
    }

    private void AoQuadro(object? sender, EventArgs e)
    {
        var tempo = ((RenderingEventArgs)e).RenderingTime;
        double dt = _ultimoQuadro == TimeSpan.Zero ? 1.0 / 60 : Math.Min(0.1, (tempo - _ultimoQuadro).TotalSeconds);
        _ultimoQuadro = tempo;
        if (dt <= 0) return; // mesmo quadro de render repetido

        double suavizacao = 1 - Math.Exp(-dt * 18);
        bool estavel = true;
        double totalExtra = 0;
        var itens = new List<(UIElement Elemento, double Escala, double Extra)>();

        foreach (UIElement filho in _painel.Children)
        {
            double largura = filho.RenderSize.Width;
            double alvo = 1;
            if (_mouseX is double mx && filho is SlotApp)
            {
                double centro = VisualTreeHelper.GetOffset(filho).X + largura / 2;
                double alcance = AlcanceEmSlots * largura;
                double distancia = Math.Min(Math.Abs(mx - centro), alcance);
                // curva de cosseno: 1 no centro, 0 no limite do alcance
                alvo = 1 + (EscalaMaxima - 1) * 0.5 * (1 + Math.Cos(Math.PI * distancia / alcance));
            }

            _escalas.TryGetValue(filho, out double atual);
            if (atual == 0) atual = 1;
            double nova = atual + (alvo - atual) * suavizacao;
            if (Math.Abs(nova - alvo) < 0.002) nova = alvo; else estavel = false;
            _escalas[filho] = nova;

            double extra = largura * (nova - 1);
            totalExtra += extra;
            itens.Add((filho, nova, extra));
        }

        // Mantém o conjunto centralizado: cada item é empurrado pelo que os anteriores cresceram.
        double acumulado = -totalExtra / 2;
        foreach (var (elemento, escala, extra) in itens)
        {
            double deslocamento = acumulado + extra / 2;
            acumulado += extra;

            if (elemento is SlotApp slot)
            {
                slot.Escala.ScaleX = escala;
                slot.Escala.ScaleY = escala;
                slot.Deslocamento.X = deslocamento;
            }
            else
            {
                if (!_deslocamentos.TryGetValue(elemento, out var t))
                    _deslocamentos[elemento] = t = new TranslateTransform();
                elemento.RenderTransform = t;
                t.X = deslocamento;
            }
        }

        // Assentou no alvo: desliga o loop (volta a ligar no próximo movimento do mouse).
        if (estavel)
            Parar();
    }
}
