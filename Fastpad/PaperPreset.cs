using System.Collections.Generic;

namespace Fastpad;

/// <summary>
/// Representa um tamanho de papel padrão (dimensões em milímetros).
/// </summary>
public class PaperPreset
{
    /// <summary>Nome exibido na lista (ex.: "A4 (210 × 297 mm)").</summary>
    public string DisplayName { get; }

    /// <summary>Largura em modo retrato, em milímetros.</summary>
    public double WidthMm  { get; }

    /// <summary>Altura em modo retrato, em milímetros.</summary>
    public double HeightMm { get; }

    public PaperPreset(string displayName, double widthMm, double heightMm)
    {
        DisplayName = displayName;
        WidthMm     = widthMm;
        HeightMm    = heightMm;
    }

    // Converte mm → WPF device-independent pixels (96 dpi)
    public double WidthPx  => WidthMm  / 25.4 * 96.0;
    public double HeightPx => HeightMm / 25.4 * 96.0;

    public override string ToString() => DisplayName;

    // ── Catálogo de presets ────────────────────────────────────────────────
    public static List<PaperPreset> All { get; } = new List<PaperPreset>
    {
        // Série ISO A
        new("A3 (297 × 420 mm)",   297, 420),
        new("A4 (210 × 297 mm)",   210, 297),   // padrão
        new("A5 (148 × 210 mm)",   148, 210),
        new("A6 (105 × 148 mm)",   105, 148),

        // Série ISO B
        new("B4 (250 × 353 mm)",   250, 353),
        new("B5 (176 × 250 mm)",   176, 250),

        // Formatos norte-americanos
        new("Letter (216 × 279 mm)",    216, 279),
        new("Legal (216 × 356 mm)",     216, 356),
        new("Tabloid (279 × 432 mm)",   279, 432),
        new("Executive (184 × 267 mm)", 184, 267),

        // Envelope / outros
        new("DL Envelope (110 × 220 mm)", 110, 220),
        new("C5 Envelope (162 × 229 mm)", 162, 229),
    };

    /// <summary>Retorna o preset A4, usado como padrão inicial.</summary>
    public static PaperPreset Default => All[1]; // A4
}
