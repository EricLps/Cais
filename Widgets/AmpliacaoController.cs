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

    private readonly Panel _painel;
    // Mola levemente subamortecida: o ícone passa um pouco do ponto e assenta, como no macOS.
    private const double Rigidez = 420;

    private readonly Dictionary<UIElement, double> _escalas = new();
    private readonly Dictionary<UIElement, double> _velocidades = new();
    private readonly Dictionary<UIElement, TranslateTransform> _deslocamentos = new();
    private double? _mouseX;
    private bool _rodando;
    private bool _ativa;
    private TimeSpan _ultimoQuadro;

    /// <summary>
    /// Quanto a barra deve crescer: (para cima, para os lados), em px, já multiplicado pelas frações
    /// <see cref="ExpansaoVertical"/> e <see cref="ExpansaoLateral"/>.
    /// </summary>
    public event Action<double, double>? ExpansaoMudou;

    /// <summary>0 = a barra não sobe; 1 = sobe exatamente o quanto o ícone ampliado sobe.</summary>
    public double ExpansaoVertical { get; set; } = 1;
    /// <summary>0 = a barra não se alarga; 1 = alarga o quanto os ícones ampliados ocupam a mais.</summary>
    public double ExpansaoLateral { get; set; } = 1;

    /// <summary>Escala do ícone sob o mouse.</summary>
    public double EscalaMaxima { get; set; } = 1.65;
    /// <summary>Alcance do zoom, em larguras de slot.</summary>
    public double AlcanceEmSlots { get; set; } = 2.6;
    /// <summary>Amortecimento da mola (menor = mais balanço).</summary>
    public double Amortecimento { get; set; } = 0.72;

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

        double atrito = 2 * Amortecimento * Math.Sqrt(Rigidez);
        int passos = Math.Max(1, (int)Math.Ceiling(dt / (1.0 / 120)));
        double h = dt / passos;
        if (_escalas.Count > _painel.Children.Count + 4)
        {
            // Esquece slots que já saíram da dock.
            var vivos = _painel.Children.Cast<UIElement>().ToHashSet();
            foreach (var morto in _escalas.Keys.Where(k => !vivos.Contains(k)).ToList())
            {
                _escalas.Remove(morto);
                _velocidades.Remove(morto);
            }
        }
        bool estavel = true;
        double alturaExtra = 0;
        double larguraExtra = 0;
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
            _velocidades.TryGetValue(filho, out double velocidade);
            double nova = atual;
            for (int i = 0; i < passos; i++)
            {
                velocidade += (Rigidez * (alvo - nova) - atrito * velocidade) * h;
                nova += velocidade * h;
            }
            if (Math.Abs(nova - alvo) < 0.002 && Math.Abs(velocidade) < 0.02) { nova = alvo; velocidade = 0; }
            else estavel = false;
            _escalas[filho] = nova;
            _velocidades[filho] = velocidade;

            double extra = largura * (nova - 1);
            totalExtra += extra;
            itens.Add((filho, nova, extra));
        }

        // Mantém o conjunto centralizado: cada item é empurrado pelo que os anteriores cresceram.
        // A barra alarga ExpansaoLateral*total (centrada), então só o que sobra é compensado aqui.
        larguraExtra = Math.Max(0, totalExtra) * ExpansaoLateral;
        double acumulado = -totalExtra / 2 + larguraExtra / 2;
        foreach (var (elemento, escala, extra) in itens)
        {
            double deslocamento = acumulado + extra / 2;
            acumulado += extra;

            if (elemento is SlotApp slot)
            {
                slot.Escala.ScaleX = escala;
                slot.Escala.ScaleY = escala;
                slot.Deslocamento.X = deslocamento;
                // 6 px é a folga entre o topo da área do ícone e a imagem.
                alturaExtra = Math.Max(alturaExtra, (escala - 1) * (slot.ActualHeight - 6));
                // A dica sobe junto com o ícone ampliado, para não ficar por cima dele.
                ToolTipService.SetVerticalOffset(slot, -6 - (slot.Tamanho + 12) * (escala - 1));
            }
            else
            {
                if (!_deslocamentos.TryGetValue(elemento, out var t))
                    _deslocamentos[elemento] = t = new TranslateTransform();
                elemento.RenderTransform = t;
                t.X = deslocamento;
            }
        }

        ExpansaoMudou?.Invoke(alturaExtra * ExpansaoVertical, larguraExtra);

        // Assentou no alvo: desliga o loop (volta a ligar no próximo movimento do mouse).
        if (estavel)
            Parar();
    }
}
