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
                return new PincéisDaBarra(
                    Cong(Gradiente(Color.FromArgb(A(215), 78, 86, 108), Color.FromArgb(A(190), 26, 30, 42), 90)),
                    Cong(Gradiente(Color.FromArgb(150, 255, 255, 255), Color.FromArgb(28, 255, 255, 255), 90)),
                    Cong(Gradiente(Color.FromArgb(52, 255, 255, 255), Color.FromArgb(22, 255, 255, 255), 90)),
                    Cong(Gradiente(Color.FromArgb(96, 255, 255, 255), Color.FromArgb(20, 255, 255, 255), 90)));
            case EstiloBarra.Solido:
                return new PincéisDaBarra(
                    Cong(new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E))),
                    Cong(Branco(26)),
                    Cong(Branco(20)),
                    Cong(Branco(16)));
            case EstiloBarra.Aurora:
                return new PincéisDaBarra(
                    Cong(Gradiente(Color.FromArgb(A(235), 70, 44, 120), Color.FromArgb(A(235), 16, 74, 118), 0)),
                    Cong(Branco(70)),
                    Cong(Branco(34)),
                    Cong(Branco(40)));
            default:
                return new PincéisDaBarra(
                    Cong(new SolidColorBrush(Color.FromArgb(A(255), 0x18, 0x1A, 0x1F))),
                    Cong(Branco(64)),
                    Cong(Branco(30)),
                    Cong(Branco(22)));
        }
    }

    private static LinearGradientBrush Gradiente(Color inicio, Color fim, double angulo) =>
        new(inicio, fim, angulo);
}
