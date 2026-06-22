using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Fastpad;

public partial class MainWindow
{
    // ── Format Menu ──────────────────────────────────────────────────────────
    private void WordWrap_Click(object sender, RoutedEventArgs e)
    {
        if (WordWrapMenuItem.IsChecked)
        {
            MainTextBox.TextWrapping                 = TextWrapping.Wrap;
            MainTextBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        }
        else
        {
            MainTextBox.TextWrapping                 = TextWrapping.NoWrap;
            MainTextBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        }
        UpdateLineNumbers();
    }

    private void Font_Click(object sender, RoutedEventArgs e) => ShowFontDialog();

    /// <summary>
    /// Parses a localized style name into FontStyle + FontWeight.
    /// </summary>
    private (FontStyle style, FontWeight weight) ParseFontStyle(string styleName)
    {
        var fs = styleName == Localization("Font_StyleItalic") || styleName == Localization("Font_StyleBoldItalic")
                 ? FontStyles.Italic : FontStyles.Normal;
        var fw = styleName == Localization("Font_StyleBold") || styleName == Localization("Font_StyleBoldItalic")
                 ? FontWeights.Bold : FontWeights.Normal;
        return (fs, fw);
    }

    /// <summary>
    /// Finds a system font family by name (case-insensitive), or returns null.
    /// </summary>
    private static FontFamily? FindFontFamily(string name)
    {
        return Fonts.SystemFontFamilies.FirstOrDefault(f =>
            string.Equals(f.Source, name, StringComparison.OrdinalIgnoreCase));
    }

    private void ShowFontDialog()
    {
        var dlg = CreateDialogWindow(Localization("Font_Title"), 450, 380);

        // ── Outer grid: top section (3 list columns) | middle (sample+script) | buttons ──
        var outer = new Grid { Margin = new Thickness(10, 10, 10, 10) };
        outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // lists
        outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });                    // gap
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                      // sample+script
        outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });                   // gap
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                      // buttons

        // ── Row 0: three columns — Font | Style | Size ────────────────────────
        var topGrid = new Grid();
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) }); // Font
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) }); // Style
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Size
        topGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // label + textbox
        topGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });
        topGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // listbox
        Grid.SetRow(topGrid, 0);
        outer.Children.Add(topGrid);

        // Helper: make a label + editable textbox + listbox column
        (TextBox inputBox, ListBox listBox) MakeColumn(string labelKey, int col, IEnumerable<object> items, object selected)
        {
            var lbl = new TextBlock { Text = Localization(labelKey), Margin = new Thickness(0, 0, 0, 2) };
            Grid.SetRow(lbl, 0); Grid.SetColumn(lbl, col); topGrid.Children.Add(lbl);

            var tb = new TextBox { Margin = new Thickness(0, 0, 0, 0) };
            Grid.SetRow(tb, 0); Grid.SetColumn(tb, col);
            // textbox sits below label: use VerticalAlignment Bottom in row0 height=Auto
            // Actually place textbox in its own sub-row by wrapping in a StackPanel
            var colStack = new StackPanel();
            colStack.Children.Add(lbl);
            colStack.Children.Add(tb);
            Grid.SetRow(colStack, 0); Grid.SetColumn(colStack, col);
            topGrid.Children.Add(colStack);

            var lb = new ListBox
            {
                DisplayMemberPath = null,
                SelectionMode = SelectionMode.Single
            };
            foreach (var item in items) lb.Items.Add(item);
            if (selected != null)
            {
                lb.SelectedItem = selected;
                lb.ScrollIntoView(selected);
            }
            Grid.SetRow(lb, 2); Grid.SetColumn(lb, col);
            topGrid.Children.Add(lb);

            return (tb, lb);
        }

        // Font column
        var sortedFonts = Fonts.SystemFontFamilies
            .OrderBy(f => f.Source)
            .ToList();
        var (fontTextBox, fontListBox) = MakeColumn("Font_Family", 0,
            sortedFonts.Select(f => (object)f.Source),
            MainTextBox.FontFamily.Source);
        fontTextBox.Text = MainTextBox.FontFamily.Source;

        // Style column
        var styles = new[] {
            Localization("Font_StyleRegular"),
            Localization("Font_StyleItalic"),
            Localization("Font_StyleBold"),
            Localization("Font_StyleBoldItalic")
        };
        string currentStyleName = (MainTextBox.FontStyle == FontStyles.Italic && MainTextBox.FontWeight == FontWeights.Bold)
            ? Localization("Font_StyleBoldItalic")
            : MainTextBox.FontWeight == FontWeights.Bold ? Localization("Font_StyleBold")
            : MainTextBox.FontStyle == FontStyles.Italic ? Localization("Font_StyleItalic")
            : Localization("Font_StyleRegular");
        var (styleTextBox, styleListBox) = MakeColumn("Font_Style", 2,
            styles.Select(s => (object)s),
            currentStyleName);
        styleTextBox.Text = currentStyleName;

        // Size column
        var sizes = new[] { 8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28, 36, 48, 72 };
        int currentSize = (int)Math.Round(MainTextBox.FontSize);
        var (sizeTextBox, sizeListBox) = MakeColumn("Font_Size", 4,
            sizes.Select(s => (object)s.ToString()),
            sizes.Contains(currentSize) ? (object)currentSize.ToString() : null!);
        sizeTextBox.Text = currentSize.ToString();

        // ── Row 2: Sample area + Script ───────────────────────────────────────
        var midGrid = new Grid();
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        Grid.SetRow(midGrid, 2);
        outer.Children.Add(midGrid);

        // Sample box
        var sampleBorder = new Border
        {
            BorderThickness = new Thickness(1),
            Padding         = new Thickness(4),
            MinHeight       = 60
        };
        // border brush bound to theme — set via style later; use a Group box effect
        var sampleGroupLabel = new TextBlock { Text = Localization("Font_SampleLabel"), Margin = new Thickness(0, 0, 0, 2) };
        var sampleText = new TextBlock
        {
            Text              = Localization("Font_SampleText"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment   = VerticalAlignment.Center,
            FontFamily        = MainTextBox.FontFamily,
            FontSize          = MainTextBox.FontSize,
            FontStyle         = MainTextBox.FontStyle,
            FontWeight        = MainTextBox.FontWeight
        };
        sampleBorder.Child = sampleText;
        var sampleStack = new StackPanel();
        sampleStack.Children.Add(sampleGroupLabel);
        sampleStack.Children.Add(sampleBorder);
        Grid.SetColumn(sampleStack, 0);
        midGrid.Children.Add(sampleStack);

        // Script ComboBox
        var scriptStack = new StackPanel();
        scriptStack.Children.Add(new TextBlock { Text = Localization("Font_Script"), Margin = new Thickness(0, 0, 0, 2) });
        var scriptCombo = new ComboBox();
        scriptCombo.Items.Add(Localization("Font_ScriptWestern"));
        scriptCombo.SelectedIndex = 0;
        DialogThemeHelper.ThemeComboBoxDropDown(scriptCombo);
        scriptStack.Children.Add(scriptCombo);
        Grid.SetColumn(scriptStack, 2);
        midGrid.Children.Add(scriptStack);

        // ── Row 4: OK / Cancel ────────────────────────────────────────────────
        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnOk     = new Button { Content = Localization("Font_OK"),     Width = 75, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(0, 3, 0, 3) };
        var btnCancel = new Button { Content = Localization("Font_Cancel"), Width = 75, Padding = new Thickness(0, 3, 0, 3) };
        btnPanel.Children.Add(btnOk);
        btnPanel.Children.Add(btnCancel);
        Grid.SetRow(btnPanel, 4);
        outer.Children.Add(btnPanel);

        dlg.Content = outer;

        // ── Live preview sync ─────────────────────────────────────────────────
        void SyncPreview()
        {
            var fam = FindFontFamily(fontTextBox.Text) ?? sampleText.FontFamily;
            double sz = double.TryParse(sizeTextBox.Text, out double ps) && ps > 0 ? ps : sampleText.FontSize;
            var (fs, fw) = ParseFontStyle(styleTextBox.Text);

            sampleText.FontFamily = fam;
            sampleText.FontSize   = sz;
            sampleText.FontStyle  = fs;
            sampleText.FontWeight = fw;
        }

        // Sync textbox <-> listbox (font)
        fontListBox.SelectionChanged += (_, _) =>
        {
            if (fontListBox.SelectedItem is string s) { fontTextBox.Text = s; SyncPreview(); }
        };
        fontTextBox.TextChanged += (_, _) =>
        {
            var match = fontListBox.Items.Cast<string>()
                .FirstOrDefault(s => s.StartsWith(fontTextBox.Text, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                fontListBox.SelectedItem = match;
                fontListBox.ScrollIntoView(match);
            }
            SyncPreview();
        };

        styleListBox.SelectionChanged += (_, _) =>
        {
            if (styleListBox.SelectedItem is string s) { styleTextBox.Text = s; SyncPreview(); }
        };
        styleTextBox.TextChanged += (_, _) => SyncPreview();

        sizeListBox.SelectionChanged += (_, _) =>
        {
            if (sizeListBox.SelectedItem is string s) { sizeTextBox.Text = s; SyncPreview(); }
        };
        sizeTextBox.TextChanged += (_, _) => SyncPreview();

        SyncPreview();

        btnOk.Click += (s, e) =>
        {
            var fam = FindFontFamily(fontTextBox.Text);
            if (fam != null) MainTextBox.FontFamily = fam;

            if (double.TryParse(sizeTextBox.Text, out double sz) && sz > 0)
            {
                _baseFontSize        = sz;
                _zoomPercent         = 100;
                MainTextBox.FontSize = sz;
            }

            var (fs, fw) = ParseFontStyle(styleTextBox.Text);
            MainTextBox.FontStyle  = fs;
            MainTextBox.FontWeight = fw;

            LineNumbersTextBlock.FontFamily = MainTextBox.FontFamily;
            LineNumbersTextBlock.FontSize   = MainTextBox.FontSize;
            UpdateLineNumbers();
            UpdateStatusBar();
            dlg.Close();
        };
        btnCancel.Click += (s, e) => dlg.Close();
        dlg.ShowDialog();
    }
}
