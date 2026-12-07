using System.Windows;
using System.Windows.Media;

namespace Cais.Models;

/// <summary>Visual da barra e das cápsulas dos widgets.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
internal enum EstiloBarra
{
    /// <summary>Fundo escuro translúcido, o padrão.</summary>
    Escuro,
    /// <summary>Vidro: gradiente translúcido com borda de luz, no espírito do macOS.</summary>
    Vidro,
    /// <summary>Fundo escuro opaco, sem transparência.</summary>
    Solido,
    /// <summary>Gradiente colorido sutil.</summary>
    Aurora
}

/// <summary>Pincéis de um estilo (congelados, prontos para aplicar).</summary>
internal sealed record PincéisDaBarra(Brush Fundo, Brush Borda, Brush Capsula, Brush BordaCapsula);

internal static class EstilosDaBarra
{
    public static string Nome(EstiloBarra estilo) => estilo switch
    {
        EstiloBarra.Vidro => "Vidro",
        EstiloBarra.Solido => "Sólido",
        EstiloBarra.Aurora => "Aurora",
        _ => "Escuro"
    };

    /// <summary>Monta os pincéis do estilo; <paramref name="opacidade"/> (0,3 a 1) regula o quanto a barra é translúcida.</summary>
    public static PincéisDaBarra Criar(EstiloBarra estilo, double opacidade)
    {
        opacidade = Math.Clamp(opacidade, 0.3, 1);
        byte A(double max) => (byte)Math.Round(max * opacidade);
        Brush Cong(Brush b) { b.Freeze(); return b; }

        static Brush Branco(byte a) => new SolidColorBrush(Color.FromArgb(a, 255, 255, 255));

        switch (estilo)
        {
            case EstiloBarra.Vidro:
                // Vidro fosco: claro no alto (reflexo da luz), escuro e profundo embaixo, com aro de luz na borda.
                return new PincéisDaBarra(
                    Cong(Gradiente(90,
                        (Color.FromArgb(A(215), 140, 152, 182), 0), (Color.FromArgb(A(190), 74, 84, 112), 0.35),
                        (Color.FromArgb(A(200), 36, 42, 60), 0.75), (Color.FromArgb(A(225), 22, 26, 38), 1))),
                    Cong(Gradiente(90,
                        (Color.FromArgb(215, 255, 255, 255), 0), (Color.FromArgb(70, 255, 255, 255), 0.18),
                        (Color.FromArgb(28, 255, 255, 255), 0.7), (Color.FromArgb(80, 255, 255, 255), 1))),
                    Cong(Gradiente(90,
                        (Color.FromArgb(64, 255, 255, 255), 0), (Color.FromArgb(30, 255, 255, 255), 0.55),
                        (Color.FromArgb(18, 255, 255, 255), 1))),
                    Cong(Gradiente(90,
                        (Color.FromArgb(120, 255, 255, 255), 0), (Color.FromArgb(24, 255, 255, 255), 1))));
            case EstiloBarra.Solido:
                return new PincéisDaBarra(
                    Cong(new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E))),
                    Cong(Branco(26)),
                    Cong(Branco(20)),
                    Cong(Branco(16)));
            case EstiloBarra.Aurora:
                // Aurora: faixas de cor que se misturam na diagonal (violeta, magenta, azul e verde-água).
                return new PincéisDaBarra(
                    Cong(Gradiente(18,
                        (Color.FromArgb(A(235), 88, 52, 168), 0), (Color.FromArgb(A(235), 156, 62, 150), 0.30),
                        (Color.FromArgb(A(235), 44, 92, 190), 0.65), (Color.FromArgb(A(235), 18, 140, 150), 1))),
                    Cong(Gradiente(90,
                        (Color.FromArgb(150, 255, 255, 255), 0), (Color.FromArgb(40, 255, 255, 255), 0.5),
                        (Color.FromArgb(70, 255, 255, 255), 1))),
                    Cong(Gradiente(90,
                        (Color.FromArgb(58, 255, 255, 255), 0), (Color.FromArgb(26, 255, 255, 255), 1))),
                    Cong(Gradiente(90,
                        (Color.FromArgb(90, 255, 255, 255), 0), (Color.FromArgb(28, 255, 255, 255), 1))));            default:
                return new PincéisDaBarra(
                    Cong(new SolidColorBrush(Color.FromArgb(A(255), 0x18, 0x1A, 0x1F))),
                    Cong(Branco(64)),
                    Cong(Branco(30)),
                    Cong(Branco(22)));
        }
    }

    private static LinearGradientBrush Gradiente(double angulo, params (Color Cor, double Posicao)[] paradas) =>
        new(new GradientStopCollection(paradas.Select(p => new GradientStop(p.Cor, p.Posicao))), angulo);
}


