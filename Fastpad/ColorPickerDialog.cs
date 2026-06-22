using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Fastpad;

/// <summary>
/// Standalone colour-picker dialog built entirely in WPF code-behind.
/// Returns the chosen <see cref="Color"/>, or null if cancelled.
/// </summary>
internal static class ColorPickerDialog
{
    internal static Color? Show(Color initial, Window owner, AppTheme theme)
    {
        Color current = initial;
        bool confirmed = false;

        var dlg = new Window
        {
            Title                 = "Cor",
            Width                 = 380, Height = 340,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner                 = owner,
            ResizeMode            = ResizeMode.NoResize,
            WindowStyle           = WindowStyle.SingleBorderWindow
        };
        DialogThemeHelper.ApplyDialogTheme(dlg, theme);

        var root = new StackPanel { Margin = new Thickness(10) };
        dlg.Content = root;

        // Declare all variables that UpdateFields() captures BEFORE the swatch
        // loop that first calls UpdateFields(), so the compiler sees them as
        // definitely assigned at the point of capture.
        Border  preview  = null!;
        TextBox hexBox   = null!;
        TextBox rBox     = null!;
        TextBox gBox     = null!;
        TextBox bBox     = null!;
        bool    updating = false;

        void UpdateFields()
        {
            if (updating) return;
            updating = true;
            hexBox.Text = ToHex(current);
            rBox.Text   = current.R.ToString();
            gBox.Text   = current.G.ToString();
            bBox.Text   = current.B.ToString();
            preview.Background = new SolidColorBrush(current);
            updating = false;
        }

        // ── Swatches grid (8 columns x 5 rows of curated colours) ────────────
        var swatchColors = new Color[]
        {
            // VSCode / OpenCode dark palette
            C("#1E1E1E"), C("#252526"), C("#2D2D2D"), C("#3C3C3C"), C("#4E4E4E"),
            C("#007ACC"), C("#264F78"), C("#0E639C"), C("#1177BB"), C("#005F8C"),
            C("#D4D4D4"), C("#858585"), C("#6E7681"), C("#AEAFAD"), C("#CCCCCC"),
            // Warm / accent
            C("#FF0000"), C("#CC6633"), C("#FFCC00"), C("#33AA00"), C("#0066FF"),
            C("#9900CC"), C("#FF66AA"), C("#FF8C00"), C("#00CCAA"), C("#AA00FF"),
            // Neutral spectrum
            C("#000000"), C("#222222"), C("#444444"), C("#888888"), C("#AAAAAA"),
            C("#CCCCCC"), C("#DDDDDD"), C("#EEEEEE"), C("#F5F5F5"), C("#FFFFFF"),
            // Extra blues / greens
            C("#003366"), C("#006633"), C("#663300"), C("#F0F0F0"), C("#E8E8E8"),
        };

        var swatchPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        foreach (var sc in swatchColors)
        {
            var sb = new Border
            {
                Width           = 28,
                Height          = 20,
                Background      = new SolidColorBrush(sc),
                BorderBrush     = Brushes.Gray,
                BorderThickness = new Thickness(1),
                Margin          = new Thickness(1),
                Cursor          = Cursors.Hand
            };
            var captured = sc;
            sb.MouseLeftButtonDown += (_, _) =>
            {
                current = captured;
                UpdateFields();
            };
            swatchPanel.Children.Add(sb);
        }
        root.Children.Add(swatchPanel);

        // ── Live preview ──────────────────────────────────────────────────────
        preview = new Border
        {
            Height          = 28,
            Background      = new SolidColorBrush(current),
            BorderBrush     = Brushes.Gray,
            BorderThickness = new Thickness(1),
            Margin          = new Thickness(0, 0, 0, 8)
        };
        root.Children.Add(preview);

        // ── Hex field ─────────────────────────────────────────────────────────
        var hexRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        hexRow.Children.Add(new TextBlock { Text = "Hex:", Width = 36, VerticalAlignment = VerticalAlignment.Center });
        hexBox = new TextBox { Width = 90, Text = ToHex(current), VerticalAlignment = VerticalAlignment.Center };
        hexRow.Children.Add(hexBox);
        root.Children.Add(hexRow);

        // ── R / G / B fields ──────────────────────────────────────────────────
        var rgbRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        TextBox MakeChannel(string label, byte value)
        {
            rgbRow.Children.Add(new TextBlock { Text = label, Width = 20, VerticalAlignment = VerticalAlignment.Center });
            var tb = new TextBox { Width = 48, Text = value.ToString(), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            rgbRow.Children.Add(tb);
            return tb;
        }
        rBox = MakeChannel("R:", current.R);
        gBox = MakeChannel("G:", current.G);
        bBox = MakeChannel("B:", current.B);
        root.Children.Add(rgbRow);

        // ── OK / Cancel ───────────────────────────────────────────────────────
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnOK     = new Button { Content = "OK",       Padding = new Thickness(16, 3, 16, 3), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var btnCancel = new Button { Content = "Cancelar", Padding = new Thickness(16, 3, 16, 3), IsCancel = true };
        btnRow.Children.Add(btnOK);
        btnRow.Children.Add(btnCancel);
        root.Children.Add(btnRow);

        // ── Wire up field interactions ────────────────────────────────────────

        hexBox.TextChanged += (_, _) =>
        {
            if (updating) return;
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(hexBox.Text);
                current = c;
                updating = true;
                rBox.Text = c.R.ToString(); gBox.Text = c.G.ToString(); bBox.Text = c.B.ToString();
                preview.Background = new SolidColorBrush(c);
                updating = false;
            }
            catch { }
        };

        void OnRgbChanged(object? _, TextChangedEventArgs __)
        {
            if (updating) return;
            if (byte.TryParse(rBox.Text, out byte r) &&
                byte.TryParse(gBox.Text, out byte g) &&
                byte.TryParse(bBox.Text, out byte b))
            {
                current = Color.FromRgb(r, g, b);
                updating = true;
                hexBox.Text = ToHex(current);
                preview.Background = new SolidColorBrush(current);
                updating = false;
            }
        }
        rBox.TextChanged += OnRgbChanged;
        gBox.TextChanged += OnRgbChanged;
        bBox.TextChanged += OnRgbChanged;

        btnOK.Click     += (_, _) => { confirmed = true; dlg.Close(); };
        btnCancel.Click += (_, _) => dlg.Close();

        dlg.ShowDialog();
        return confirmed ? current : null;
    }

    private static Color C(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch { return Colors.Transparent; }
    }

    private static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
