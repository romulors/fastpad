using System.Collections.Generic;

namespace Fastpad;

/// <summary>
/// Representa um preset de margem de impressão (valores em milímetros).
/// </summary>
public class MarginPreset
{
    public string Name   { get; }
    public double Left   { get; }
    public double Right  { get; }
    public double Top    { get; }
    public double Bottom { get; }

    /// <summary>
    /// Se true, este preset é o marcador "Personalizado" e não
    /// deve sobrescrever os campos ao ser selecionado via código.
    /// </summary>
    public bool IsCustom { get; }

    public MarginPreset(string name, double left, double right, double top, double bottom, bool isCustom = false)
    {
        Name     = name;
        Left     = left;
        Right    = right;
        Top      = top;
        Bottom   = bottom;
        IsCustom = isCustom;
    }

    public override string ToString() => Name;

    // ── Catálogo ──────────────────────────────────────────────────────────
    // Chaves usadas pelo LocalizationManager; os objetos são construídos
    // em runtime com os nomes já traduzidos.

    /// <summary>Descrição dos presets (chave de localização, L, R, T, B em mm).</summary>
    public static IReadOnlyList<(string Key, double L, double R, double T, double B)> Definitions { get; } =
        new List<(string, double, double, double, double)>
        {
            // Nome            Esq    Dir    Sup    Inf
            ("Margin_None",     0.0,   0.0,   0.0,   0.0),   // Sem margens
            ("Margin_Narrow",  12.7,  12.7,  12.7,  12.7),   // 1,27 cm
            ("Margin_Normal",  25.4,  25.4,  25.4,  25.4),   // 2,54 cm em todos os lados
            ("Margin_Moderate",19.05, 19.05, 25.4,  25.4),   // 1,91 cm E/D, 2,54 cm S/I
            ("Margin_Wide",    50.8,  50.8,  25.4,  25.4),   // 5,08 cm E/D, 2,54 cm S/I
            ("Margin_Mirrored",31.75, 25.4,  25.4,  25.4),   // Espelhada: interno 3,17, externo 2,54
        };
}
