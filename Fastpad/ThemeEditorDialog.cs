using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Fastpad;

/// <summary>
/// Standalone theme-editor dialog that lets the user customise every colour
/// slot in an <see cref="AppTheme"/>. Pure WPF code-behind.
/// </summary>
internal static class ThemeEditorDialog
{
    /// <summary>
    /// Shows the theme editor as a modal dialog.
    /// </summary>
    /// <param name="owner">Owner window (used for centering and dialog theming).</param>
    /// <param name="L">Localization lookup function.</param>
    internal static void Show(Window owner, Func<string, string> L)
    {
        // Work on a clone so Cancel truly discards all changes
        var working = ThemeManager.Current.Clone();
        working.Mode = AppThemeMode.Custom;

        var dlg = new Window
        {
            Title  = L("ThemeEditor_Title"),
            Width  = 520, Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = owner,
            ResizeMode  = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        DialogThemeHelper.ApplyDialogTheme(dlg, ThemeManager.Current);

        // ── Outer layout ─────────────────────────────────────────────────────
        var outerStack = new StackPanel { Margin = new Thickness(12) };
        dlg.Content = outerStack;

        // ── Colour rows ──────────────────────────────────────────────────────
        // Each row: label | colour swatch | "..." picker button
        var rowGrid = new Grid();
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });

        // (label key, property getter, property setter)
        var slots = new (string Label,
                         Func<AppTheme, Color> Get,
                         Action<AppTheme, Color> Set)[]
        {
            (L("ThemeEditor_EditorBg"),  t => t.EditorBackground,     (t,c) => t.EditorBackground     = c),
            (L("ThemeEditor_EditorFg"),  t => t.EditorForeground,     (t,c) => t.EditorForeground     = c),
            (L("ThemeEditor_Selection"), t => t.SelectionBackground,  (t,c) => t.SelectionBackground  = c),
            (L("ThemeEditor_Caret"),     t => t.CaretColor,           (t,c) => t.CaretColor           = c),
            (L("ThemeEditor_LineNumBg"), t => t.LineNumberBackground, (t,c) => t.LineNumberBackground = c),
            (L("ThemeEditor_LineNumFg"), t => t.LineNumberForeground, (t,c) => t.LineNumberForeground = c),
            (L("ThemeEditor_WindowBg"),  t => t.WindowBackground,     (t,c) => t.WindowBackground     = c),
            (L("ThemeEditor_StatusBg"),  t => t.StatusBarBackground,  (t,c) => t.StatusBarBackground  = c),
            (L("ThemeEditor_StatusFg"),  t => t.StatusBarForeground,  (t,c) => t.StatusBarForeground  = c),
            (L("ThemeEditor_MenuBg"),    t => t.MenuBackground,       (t,c) => t.MenuBackground       = c),
            (L("ThemeEditor_MenuFg"),    t => t.MenuForeground,       (t,c) => t.MenuForeground       = c),
        };

        // Swatch references so we can repaint them after a pick
        var swatches = new Border[slots.Length];

        for (int row = 0; row < slots.Length; row++)
        {
            rowGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var slot   = slots[row];
            int rowIdx = row; // closure capture

            // Label
            var lbl = new TextBlock
            {
                Text              = slot.Label,
                VerticalAlignment = VerticalAlignment.Center,
                Margin            = new Thickness(0, 0, 8, 4)
            };
            Grid.SetRow(lbl, row); Grid.SetColumn(lbl, 0);
            rowGrid.Children.Add(lbl);

            // Colour swatch
            var swatch = new Border
            {
                Width           = 36,
                Height          = 22,
                BorderThickness = new Thickness(1),
                BorderBrush     = Brushes.Gray,
                Background      = new SolidColorBrush(slot.Get(working)),
                Margin          = new Thickness(0, 0, 4, 4),
                VerticalAlignment = VerticalAlignment.Center
            };
            swatches[row] = swatch;
            Grid.SetRow(swatch, row); Grid.SetColumn(swatch, 1);
            rowGrid.Children.Add(swatch);

            // Pick button
            var pickBtn = new Button
            {
                Content           = "...",
                Width             = 28,
                Height            = 22,
                Margin            = new Thickness(0, 0, 0, 4),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip           = slot.Label
            };
            pickBtn.Click += (_, _) =>
            {
                Color? picked = ColorPickerDialog.Show(slot.Get(working), dlg, ThemeManager.Current);
                if (picked is Color c)
                {
                    slot.Set(working, c);
                    swatches[rowIdx].Background = new SolidColorBrush(c);
                }
            };
            Grid.SetRow(pickBtn, row); Grid.SetColumn(pickBtn, 2);
            rowGrid.Children.Add(pickBtn);
        }

        outerStack.Children.Add(rowGrid);

        // ── Reset buttons ─────────────────────────────────────────────────────
        var resetPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var btnResetLight = new Button { Content = L("ThemeEditor_ResetLight"), Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 8, 0) };
        var btnResetDark  = new Button { Content = L("ThemeEditor_ResetDark"),  Padding = new Thickness(10, 3, 10, 3) };
        resetPanel.Children.Add(btnResetLight);
        resetPanel.Children.Add(btnResetDark);
        outerStack.Children.Add(resetPanel);

        btnResetLight.Click += (_, _) =>
        {
            var preset = AppTheme.Light;
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].Set(working, slots[i].Get(preset));
                swatches[i].Background = new SolidColorBrush(slots[i].Get(working));
            }
        };
        btnResetDark.Click += (_, _) =>
        {
            var preset = AppTheme.Dark;
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].Set(working, slots[i].Get(preset));
                swatches[i].Background = new SolidColorBrush(slots[i].Get(working));
            }
        };

        // ── OK / Cancel ───────────────────────────────────────────────────────
        var btnPanel = new StackPanel
        {
            Orientation         = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin              = new Thickness(0, 12, 0, 0)
        };
        var btnOK     = new Button { Content = L("ThemeEditor_OK"),     Padding = new Thickness(20, 4, 20, 4), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var btnCancel = new Button { Content = L("ThemeEditor_Cancel"), Padding = new Thickness(20, 4, 20, 4), IsCancel = true };
        btnPanel.Children.Add(btnOK);
        btnPanel.Children.Add(btnCancel);
        outerStack.Children.Add(btnPanel);

        btnOK.Click     += (_, _) => { ThemeManager.Apply(working); dlg.DialogResult = true; };
        btnCancel.Click += (_, _) => { dlg.DialogResult = false; };

        dlg.ShowDialog();
    }
}
