using System;
using System.Text;
using System.Windows.Media;

namespace Fastpad;

public enum AppThemeMode { Light, Dark, Custom }

/// <summary>
/// All colour slots that the app can theme.
/// Every property is a plain <see cref="Color"/> so it is trivially
/// serialisable/deserialisable without a JSON library.
/// </summary>
public class AppTheme
{
    public AppThemeMode Mode { get; set; } = AppThemeMode.Light;

    // ── Editor ────────────────────────────────────────────────────────────────
    public Color EditorBackground  { get; set; }
    public Color EditorForeground  { get; set; }
    public Color SelectionBackground { get; set; }
    public Color CaretColor        { get; set; }

    // ── Gutter (line numbers) ────────────────────────────────────────────────
    public Color LineNumberBackground { get; set; }
    public Color LineNumberForeground { get; set; }

    // ── Chrome ────────────────────────────────────────────────────────────────
    public Color WindowBackground  { get; set; }
    public Color StatusBarBackground { get; set; }
    public Color StatusBarForeground { get; set; }
    public Color MenuBackground    { get; set; }
    public Color MenuForeground    { get; set; }
    public Color MenuBorder        { get; set; }

    // ── Convenience brushes (not serialised, built on demand) ─────────────────
    public SolidColorBrush BrEditorBg       => new(EditorBackground);
    public SolidColorBrush BrEditorFg       => new(EditorForeground);
    public SolidColorBrush BrSelection      => new(SelectionBackground);
    public SolidColorBrush BrCaret          => new(CaretColor);
    public SolidColorBrush BrLineNumBg      => new(LineNumberBackground);
    public SolidColorBrush BrLineNumFg      => new(LineNumberForeground);
    public SolidColorBrush BrWindowBg       => new(WindowBackground);
    public SolidColorBrush BrStatusBg       => new(StatusBarBackground);
    public SolidColorBrush BrStatusFg       => new(StatusBarForeground);
    public SolidColorBrush BrMenuBg         => new(MenuBackground);
    public SolidColorBrush BrMenuFg         => new(MenuForeground);
    public SolidColorBrush BrMenuBorder     => new(MenuBorder);

    // ── Presets ───────────────────────────────────────────────────────────────

    public static AppTheme Light => new()
    {
        Mode                 = AppThemeMode.Light,
        EditorBackground     = C("#FFFFFF"),
        EditorForeground     = C("#000000"),
        SelectionBackground  = C("#CCE8FF"),
        CaretColor           = C("#000000"),
        LineNumberBackground = C("#F5F5F5"),
        LineNumberForeground = C("#6E7681"),
        WindowBackground     = C("#FFFFFF"),
        StatusBarBackground  = C("#F0F0F0"),
        StatusBarForeground  = C("#000000"),
        MenuBackground       = C("#FFFFFF"),
        MenuForeground       = C("#000000"),
        MenuBorder           = C("#CCCCCC"),
    };

    public static AppTheme Dark => new()
    {
        Mode                 = AppThemeMode.Dark,
        EditorBackground     = C("#1E1E1E"),
        EditorForeground     = C("#D4D4D4"),
        SelectionBackground  = C("#264F78"),
        CaretColor           = C("#AEAFAD"),
        LineNumberBackground = C("#252526"),
        LineNumberForeground = C("#858585"),
        WindowBackground     = C("#1E1E1E"),
        StatusBarBackground  = C("#007ACC"),
        StatusBarForeground  = C("#FFFFFF"),
        MenuBackground       = C("#2D2D2D"),
        MenuForeground       = C("#CCCCCC"),
        MenuBorder           = C("#3F3F3F"),
    };

    // ── Cloning ───────────────────────────────────────────────────────────────
    public AppTheme Clone() => new()
    {
        Mode                 = Mode,
        EditorBackground     = EditorBackground,
        EditorForeground     = EditorForeground,
        SelectionBackground  = SelectionBackground,
        CaretColor           = CaretColor,
        LineNumberBackground = LineNumberBackground,
        LineNumberForeground = LineNumberForeground,
        WindowBackground     = WindowBackground,
        StatusBarBackground  = StatusBarBackground,
        StatusBarForeground  = StatusBarForeground,
        MenuBackground       = MenuBackground,
        MenuForeground       = MenuForeground,
        MenuBorder           = MenuBorder,
    };

    // ── JSON serialisation (manual — no external dependency) ──────────────────
    public string ToJson()
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine($"  \"Mode\": \"{Mode}\",");
        sb.AppendLine($"  \"EditorBackground\": \"{Hex(EditorBackground)}\",");
        sb.AppendLine($"  \"EditorForeground\": \"{Hex(EditorForeground)}\",");
        sb.AppendLine($"  \"SelectionBackground\": \"{Hex(SelectionBackground)}\",");
        sb.AppendLine($"  \"CaretColor\": \"{Hex(CaretColor)}\",");
        sb.AppendLine($"  \"LineNumberBackground\": \"{Hex(LineNumberBackground)}\",");
        sb.AppendLine($"  \"LineNumberForeground\": \"{Hex(LineNumberForeground)}\",");
        sb.AppendLine($"  \"WindowBackground\": \"{Hex(WindowBackground)}\",");
        sb.AppendLine($"  \"StatusBarBackground\": \"{Hex(StatusBarBackground)}\",");
        sb.AppendLine($"  \"StatusBarForeground\": \"{Hex(StatusBarForeground)}\",");
        sb.AppendLine($"  \"MenuBackground\": \"{Hex(MenuBackground)}\",");
        sb.AppendLine($"  \"MenuForeground\": \"{Hex(MenuForeground)}\",");
        sb.AppendLine($"  \"MenuBorder\": \"{Hex(MenuBorder)}\"");
        sb.AppendLine("}");
        return sb.ToString();
    }

    public static AppTheme FromJson(string json)
    {
        var t = new AppTheme();
        foreach (var raw in json.Split('\n'))
        {
            var line = raw.Trim().TrimEnd(',');
            if (!line.Contains(':')) continue;
            int colon = line.IndexOf(':');
            string key = line[..colon].Trim().Trim('"');
            string val = line[(colon + 1)..].Trim().Trim('"');
            switch (key)
            {
                case "Mode":
                    t.Mode = Enum.TryParse<AppThemeMode>(val, out var m) ? m : AppThemeMode.Custom;
                    break;
                case "EditorBackground":     t.EditorBackground     = C(val); break;
                case "EditorForeground":     t.EditorForeground     = C(val); break;
                case "SelectionBackground":  t.SelectionBackground  = C(val); break;
                case "CaretColor":           t.CaretColor           = C(val); break;
                case "LineNumberBackground": t.LineNumberBackground = C(val); break;
                case "LineNumberForeground": t.LineNumberForeground = C(val); break;
                case "WindowBackground":     t.WindowBackground     = C(val); break;
                case "StatusBarBackground":  t.StatusBarBackground  = C(val); break;
                case "StatusBarForeground":  t.StatusBarForeground  = C(val); break;
                case "MenuBackground":       t.MenuBackground       = C(val); break;
                case "MenuForeground":       t.MenuForeground       = C(val); break;
                case "MenuBorder":           t.MenuBorder           = C(val); break;
            }
        }
        // Backward-compat: derive MenuBorder from MenuBackground if not present in JSON
        if (t.MenuBorder == Colors.Transparent)
            t.MenuBorder = Lighten(t.MenuBackground, 0.15f);
        return t;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static Color C(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch { return Colors.Transparent; }
    }

    private static string Hex(Color c) =>
        $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>Blends colour toward white by <paramref name="amount"/> (0–1).</summary>
    private static Color Lighten(Color c, float amount)
    {
        byte Blend(byte ch) => (byte)(ch + (255 - ch) * amount);
        return Color.FromRgb(Blend(c.R), Blend(c.G), Blend(c.B));
    }
}
