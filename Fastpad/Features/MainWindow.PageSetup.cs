using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Fastpad;

public partial class MainWindow
{
    // ── Page Setup Dialog ─────────────────────────────────────────────────────
    private void PageSetup_Click(object sender, RoutedEventArgs e) => ShowPageSetupDialog();

    private void ShowPageSetupDialog()
    {
        // ── trabalha com cópias locais; só aplica ao clicar OK ──────────────
        var   localPaper     = selectedPaper;
        bool  localLandscape = pageLandscape;
        double localLeft     = pageMarginLeft;
        double localRight    = pageMarginRight;
        double localTop      = pageMarginTop;
        double localBottom   = pageMarginBottom;

        var dlg = new Window
        {
            Title  = L("PageSetup_Title"),
            Width  = 590, Height = 490,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = this,
            ResizeMode  = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(dlg);

        // ── Root: left controls | right preview ──────────────────────────────
        var rootGrid = new Grid { Margin = new Thickness(10, 10, 10, 10) };
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ── Left panel ───────────────────────────────────────────────────────
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        Grid.SetColumn(left, 0); Grid.SetRow(left, 0);
        rootGrid.Children.Add(left);

        // ── GroupBox: Papel ───────────────────────────────────────────────────
        var paperBox = new GroupBox
        {
            Header  = L("PageSetup_PaperSection"),
            Padding = new Thickness(8, 4, 8, 8),
            Margin  = new Thickness(0, 0, 0, 8)
        };
        var paperInner = new Grid();
        paperInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        paperInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        paperInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // size
        paperInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });
        paperInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // custom (hidden)

        var lblSize = new TextBlock { Text = L("PageSetup_Size"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(lblSize, 0); Grid.SetColumn(lblSize, 0); paperInner.Children.Add(lblSize);

        // ── Paper size selector: Button + ContextMenu (same pattern as margin presets) ──
        PaperPreset? selectedPaperLocal = PaperPreset.All.Contains(localPaper) ? localPaper : null;
        var customPaperPreset = new PaperPreset(L("PageSetup_CustomSize"), localPaper.WidthMm, localPaper.HeightMm);

        // Forward-declare so lambdas can close over them
        StackPanel customPanel = null!;
        TextBox tbCustomW = null!, tbCustomH = null!;
        RadioButton rbLandscape = null!;
        TextBox tbLeft = null!, tbRight = null!, tbTop = null!, tbBottom = null!;
        Border previewBorder = null!, printAreaBorder = null!;
        TextBlock previewSizeLabel = null!;

        var paperBtn = new Button
        {
            HorizontalAlignment  = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(4, 3, 4, 3),
        };
        var paperMenu = new ContextMenu();
        var paperMenuItems = new Dictionary<PaperPreset, MenuItem>();

        void UpdatePaperButton()
        {
            string label = selectedPaperLocal?.DisplayName ?? customPaperPreset.DisplayName;
            paperBtn.Content = $"{label} ▾";
            foreach (var (pp, mi) in paperMenuItems)
                mi.IsChecked = ReferenceEquals(pp, selectedPaperLocal);
        }

        // Add all standard presets + custom
        var allPaperItems = new List<PaperPreset>(PaperPreset.All) { customPaperPreset };
        foreach (var pp in allPaperItems)
        {
            var mi = new MenuItem { Header = pp.DisplayName, IsCheckable = true };
            PaperPreset captured = pp;
            mi.Click += (_, _) =>
            {
                selectedPaperLocal = PaperPreset.All.Contains(captured) ? captured : null;
                UpdatePaperButton();
                bool isCustom2 = selectedPaperLocal == null;
                customPanel.Visibility = isCustom2 ? Visibility.Visible : Visibility.Collapsed;
                RefreshPreview();
                paperMenu.IsOpen = false;
            };
            paperMenu.Items.Add(mi);
            paperMenuItems[pp] = mi;
        }

        paperBtn.Click += (_, _) =>
        {
            paperMenu.PlacementTarget = paperBtn;
            paperMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            paperMenu.IsOpen = true;
        };

        // Theme the ContextMenu on open (same as margin presets)
        paperMenu.Opened += (_, _) =>
        {
            var theme2 = ThemeManager.Current;
            var bgColor2 = theme2.MenuBackground;
            bool isLight2 = (bgColor2.R + bgColor2.G + bgColor2.B) / 3 > 128;
            var hlColor2 = isLight2
                ? Color.FromRgb(0xCC, 0xE8, 0xFF)
                : Color.FromArgb(255,
                    (byte)Math.Min(255, bgColor2.R + 40),
                    (byte)Math.Min(255, bgColor2.G + 40),
                    (byte)Math.Min(255, bgColor2.B + 40));
            var hlBrush2 = new SolidColorBrush(hlColor2);

            paperMenu.Style = BuildContextMenuStyle(theme2.BrMenuBg, theme2.BrMenuFg, theme2.BrMenuBorder);
            var miStyle2 = BuildMenuItemStyle(theme2.BrMenuBg, theme2.BrMenuFg, hlBrush2, theme2.BrMenuBorder);
            foreach (MenuItem mi in paperMenu.Items)
                mi.Style = miStyle2;
        };

        UpdatePaperButton();
        Grid.SetRow(paperBtn, 0); Grid.SetColumn(paperBtn, 1); paperInner.Children.Add(paperBtn);

        // Custom size row (hidden unless "Personalizado" selected)
        customPanel = new StackPanel { Orientation = Orientation.Horizontal };
        customPanel.Children.Add(new TextBlock { Text = L("PageSetup_Width"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        tbCustomW = new TextBox { Width = 55, Text = localPaper.WidthMm.ToString("F1"), Margin = new Thickness(0, 0, 8, 0) };
        customPanel.Children.Add(tbCustomW);
        customPanel.Children.Add(new TextBlock { Text = L("PageSetup_Height"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        tbCustomH = new TextBox { Width = 55, Text = localPaper.HeightMm.ToString("F1") };
        customPanel.Children.Add(tbCustomH);
        bool isCustom = PaperPreset.All.IndexOf(localPaper) < 0;
        customPanel.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetRow(customPanel, 2); Grid.SetColumn(customPanel, 1); paperInner.Children.Add(customPanel);

        paperBox.Content = paperInner;
        left.Children.Add(paperBox);

        // ── Orientação + Margens lado a lado ─────────────────────────────────
        var midRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        midRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        midRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        midRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // ── GroupBox: Orientação ──────────────────────────────────────────────
        var orientBox = new GroupBox { Header = L("PageSetup_Orientation"), Padding = new Thickness(8, 4, 8, 8) };
        var orientStack = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };
        var rbPortrait  = new RadioButton { GroupName = "Orient", IsChecked = !localLandscape, Margin = new Thickness(0, 0, 0, 6) };
        rbLandscape = new RadioButton { GroupName = "Orient", IsChecked =  localLandscape };
        rbPortrait.Content  = MakeOrientContent(L("PageSetup_Portrait"),  portrait: true);
        rbLandscape.Content = MakeOrientContent(L("PageSetup_Landscape"), portrait: false);
        orientStack.Children.Add(rbPortrait);
        orientStack.Children.Add(rbLandscape);
        orientBox.Content = orientStack;
        Grid.SetColumn(orientBox, 0);
        midRow.Children.Add(orientBox);

        // ── GroupBox: Margens ─────────────────────────────────────────────────
        var marginsBox = new GroupBox { Header = L("PageSetup_Margins"), Padding = new Thickness(8, 4, 8, 8) };
        var marginOuter = new StackPanel();

        // Build preset list (includes "Personalizado" sentinel at the end)
        var presetItems = new List<MarginPreset>();
        foreach (var (key, l, r, t, b) in MarginPreset.Definitions)
            presetItems.Add(new MarginPreset(L(key), l, r, t, b));
        var customPreset = new MarginPreset(L("Margin_Custom"), 0, 0, 0, 0, isCustom: true);
        presetItems.Add(customPreset);

        // ── Preset button (opens ContextMenu drop-down) ───────────────────────
        MarginPreset? FindMatchingPreset(double ml, double mr, double mt, double mb)
        {
            foreach (var mp in presetItems)
            {
                if (!mp.IsCustom &&
                    Math.Abs(mp.Left   - ml) < 0.5 &&
                    Math.Abs(mp.Right  - mr) < 0.5 &&
                    Math.Abs(mp.Top    - mt) < 0.5 &&
                    Math.Abs(mp.Bottom - mb) < 0.5)
                    return mp;
            }
            return customPreset;
        }

        var presetBtn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(8, 3, 8, 3),
            Margin  = new Thickness(0, 0, 0, 6)
        };

        // ContextMenu built once; MenuItems update checkmark on open
        var presetMenu = new ContextMenu();
        var menuItemsByPreset = new Dictionary<MarginPreset, MenuItem>();

        // Forward-declare tbLeft etc. was moved earlier (before paper button loop)
        bool suppressPresetChange = false;

        void ApplyPreset(MarginPreset mp)
        {
            if (mp.IsCustom) return;
            suppressPresetChange = true;
            tbLeft.Text   = mp.Left  .ToString("F0");
            tbRight.Text  = mp.Right .ToString("F0");
            tbTop.Text    = mp.Top   .ToString("F0");
            tbBottom.Text = mp.Bottom.ToString("F0");
            suppressPresetChange = false;
            UpdatePresetButton(mp);
        }

        void UpdatePresetButton(MarginPreset? active)
        {
            string label = active?.Name ?? L("Margin_Custom");
            presetBtn.Content = $"{L("PageSetup_MarginPreset")} {label} ▾";
            foreach (var (mp, mi) in menuItemsByPreset)
                mi.IsChecked = ReferenceEquals(mp, active);
        }

        foreach (var mp in presetItems)
        {
            var mi = new MenuItem { Header = mp.Name, IsCheckable = true };
            MarginPreset captured = mp;
            mi.Click += (_, _) =>
            {
                if (captured.IsCustom) return; // "Personalizado" is read-only — just shows state
                ApplyPreset(captured);
                presetMenu.IsOpen = false;
            };
            presetMenu.Items.Add(mi);
            menuItemsByPreset[mp] = mi;
        }

        presetBtn.Click += (_, _) =>
        {
            presetMenu.PlacementTarget = presetBtn;
            presetMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            presetMenu.IsOpen = true;
        };

        // Apply theme colours to ContextMenu and its items at open time
        presetMenu.Opened += (_, _) =>
        {
            var theme = ThemeManager.Current;
            var bgColor = theme.MenuBackground;
            bool isLight = (bgColor.R + bgColor.G + bgColor.B) / 3 > 128;
            var hlColor = isLight
                ? Color.FromRgb(0xCC, 0xE8, 0xFF)
                : Color.FromArgb(255,
                    (byte)Math.Min(255, bgColor.R + 40),
                    (byte)Math.Min(255, bgColor.G + 40),
                    (byte)Math.Min(255, bgColor.B + 40));
            var hlBrush = new SolidColorBrush(hlColor);

            presetMenu.Style = BuildContextMenuStyle(theme.BrMenuBg, theme.BrMenuFg, theme.BrMenuBorder);
            var miStyle = BuildMenuItemStyle(theme.BrMenuBg, theme.BrMenuFg, hlBrush, theme.BrMenuBorder);
            foreach (MenuItem mi in presetMenu.Items)
                mi.Style = miStyle;
        };

        marginOuter.Children.Add(presetBtn);

        // 4-field grid: Esq/Dir on row 0, Sup/Inf on row 2
        var marginGrid = new Grid();
        marginGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        marginGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
        marginGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        marginGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        marginGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
        marginGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        marginGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) });
        marginGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        TextBox AddMarginField(string label, double value, int row, int lblCol)
        {
            var lbl = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center,
                                       Margin = new Thickness(0, 0, 4, 0) };
            var tb  = new TextBox { Text = value.ToString("F0") };
            Grid.SetRow(lbl, row); Grid.SetColumn(lbl, lblCol);
            Grid.SetRow(tb,  row); Grid.SetColumn(tb,  lblCol + 1);
            marginGrid.Children.Add(lbl);
            marginGrid.Children.Add(tb);
            return tb;
        }

        tbLeft   = AddMarginField(L("PageSetup_Left"),   localLeft,   0, 0);
        tbRight  = AddMarginField(L("PageSetup_Right"),  localRight,  0, 3);
        tbTop    = AddMarginField(L("PageSetup_Top"),    localTop,    2, 0);
        tbBottom = AddMarginField(L("PageSetup_Bottom"), localBottom, 2, 3);
        marginOuter.Children.Add(marginGrid);

        // Initialise button label to current matching preset
        UpdatePresetButton(FindMatchingPreset(localLeft, localRight, localTop, localBottom));

        void OnMarginTextChanged(object? s, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (suppressPresetChange) return;
            double.TryParse(tbLeft.Text,   out double ml);
            double.TryParse(tbRight.Text,  out double mr);
            double.TryParse(tbTop.Text,    out double mt);
            double.TryParse(tbBottom.Text, out double mb);
            UpdatePresetButton(FindMatchingPreset(ml, mr, mt, mb));
        }
        tbLeft.TextChanged   += OnMarginTextChanged;
        tbRight.TextChanged  += OnMarginTextChanged;
        tbTop.TextChanged    += OnMarginTextChanged;
        tbBottom.TextChanged += OnMarginTextChanged;

        marginsBox.Content = marginOuter;
        Grid.SetColumn(marginsBox, 2);
        midRow.Children.Add(marginsBox);
        left.Children.Add(midRow);

        // ── Cabeçalho / Rodapé ────────────────────────────────────────────────
        var hfGrid = new Grid { Margin = new Thickness(0, 0, 0, 0) };
        hfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        hfGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hfGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: header
        hfGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) }); // 1: gap
        hfGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: footer
        hfGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) }); // 3: gap
        hfGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 4: token bar

        var lblHeader = new TextBlock { Text = L("PageSetup_Header"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(lblHeader, 0); Grid.SetColumn(lblHeader, 0); hfGrid.Children.Add(lblHeader);
        var tbHeader = new TextBox { Text = pageHeader };
        Grid.SetRow(tbHeader, 0); Grid.SetColumn(tbHeader, 1); hfGrid.Children.Add(tbHeader);

        var lblFooter = new TextBlock { Text = L("PageSetup_Footer"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(lblFooter, 2); Grid.SetColumn(lblFooter, 0); hfGrid.Children.Add(lblFooter);
        var tbFooter = new TextBox { Text = pageFooter };
        Grid.SetRow(tbFooter, 2); Grid.SetColumn(tbFooter, 1); hfGrid.Children.Add(tbFooter);

        // ── Token insertion bar ───────────────────────────────────────────────
        TextBox lastHfFocused = tbHeader;
        tbHeader.GotFocus += (_, _) => lastHfFocused = tbHeader;
        tbFooter.GotFocus += (_, _) => lastHfFocused = tbFooter;

        var tokenBarPanel = new WrapPanel { Orientation = Orientation.Horizontal };

        (string Code, string LabelKey, string TipKey)[] tokenDefs =
        {
            ("&f", "HF_Token_File",  "HF_Token_File_Tip"),
            ("&p", "HF_Token_Page",  "HF_Token_Page_Tip"),
            ("&P", "HF_Token_Pages", "HF_Token_Pages_Tip"),
            ("&d", "HF_Token_Date",  "HF_Token_Date_Tip"),
            ("&t", "HF_Token_Time",  "HF_Token_Time_Tip"),
        };

        foreach (var (code, labelKey, tipKey) in tokenDefs)
        {
            string capturedCode = code;
            var btn = new Button
            {
                Content = $"{L(labelKey)} ({code})",
                Padding = new Thickness(5, 2, 5, 2),
                Margin  = new Thickness(0, 0, 4, 2),
                ToolTip = new ToolTip { Content = $"{L(tipKey)}\n{L("HF_Preview_Label")}: {code}" }
            };
            btn.Click += (_, _) =>
            {
                int caret = lastHfFocused.CaretIndex;
                lastHfFocused.Text = lastHfFocused.Text.Insert(caret, capturedCode);
                lastHfFocused.CaretIndex = caret + capturedCode.Length;
                lastHfFocused.Focus();
            };
            tokenBarPanel.Children.Add(btn);
        }

        var tokenHelpBtn = new Button
        {
            Content = "?",
            Padding = new Thickness(5, 2, 5, 2),
            Margin  = new Thickness(0, 0, 0, 2),
            ToolTip = new ToolTip { Content = L("PageSetup_TokenHelp") }
        };
        tokenHelpBtn.Click += (_, _) => ShowTokenHelpDialog();
        tokenBarPanel.Children.Add(tokenHelpBtn);

        Grid.SetRow(tokenBarPanel, 4); Grid.SetColumn(tokenBarPanel, 1); hfGrid.Children.Add(tokenBarPanel);
        left.Children.Add(hfGrid);

        // ── Preview (coluna direita) ───────────────────────────────────────────
        previewBorder = new Border
        {
            BorderBrush     = Brushes.Gray,
            BorderThickness = new Thickness(1),
            Background      = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            Width = 90, Height = 127   // A4 aspect ~1:1.414
        };

        // Print area with faint text lines (like Notepad reference)
        var printAreaGrid = new Grid { ClipToBounds = true };
        printAreaBorder = new Border
        {
            Background      = new SolidColorBrush(Color.FromRgb(230, 237, 245)),
            BorderBrush     = new SolidColorBrush(Color.FromRgb(120, 150, 185)),
            BorderThickness = new Thickness(1),
        };
        printAreaGrid.Children.Add(printAreaBorder);

        // Faint text lines inside the print area
        var linesPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(3, 3, 3, 3) };
        for (int i = 0; i < 9; i++)
        {
            linesPanel.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromArgb(120, 80, 110, 150)),
                Margin = new Thickness(0, 0, 0, 3),
                HorizontalAlignment = HorizontalAlignment.Stretch
            });
        }
        printAreaGrid.Children.Add(linesPanel);
        previewBorder.Child = printAreaGrid;

        var previewLabel = new TextBlock
        {
            Text = L("PageSetup_Preview"),
            HorizontalAlignment = HorizontalAlignment.Center,
            FontSize = 10, Margin = new Thickness(0, 0, 0, 4)
        };
        previewSizeLabel = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            FontSize = 9, Margin = new Thickness(0, 4, 0, 0)
        };

        var previewStack = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 0, 0) };
        previewStack.Children.Add(previewLabel);
        previewStack.Children.Add(previewBorder);
        previewStack.Children.Add(previewSizeLabel);
        Grid.SetColumn(previewStack, 2); Grid.SetRow(previewStack, 0);
        rootGrid.Children.Add(previewStack);

        // ── RefreshPreview ────────────────────────────────────────────────────
        void RefreshPreview()
        {
            PaperPreset cur;
            if (selectedPaperLocal != null)
                cur = selectedPaperLocal;
            else
            {
                double.TryParse(tbCustomW.Text, out double cw);
                double.TryParse(tbCustomH.Text, out double ch);
                cur = new PaperPreset("", cw > 0 ? cw : 210, ch > 0 ? ch : 297);
            }

            bool land = rbLandscape.IsChecked == true;
            double pw = land ? cur.HeightMm : cur.WidthMm;
            double ph = land ? cur.WidthMm  : cur.HeightMm;

            const double maxPx = 120;
            double scale = maxPx / Math.Max(pw, ph);
            previewBorder.Width  = pw * scale;
            previewBorder.Height = ph * scale;

            double.TryParse(tbLeft.Text,   out double ml);
            double.TryParse(tbRight.Text,  out double mr);
            double.TryParse(tbTop.Text,    out double mt);
            double.TryParse(tbBottom.Text, out double mb);
            printAreaBorder.Margin = new Thickness(
                ml / pw * (pw * scale), mt / ph * (ph * scale),
                mr / pw * (pw * scale), mb / ph * (ph * scale));

            previewSizeLabel.Text = $"{pw:F0} × {ph:F0} mm";
        }

        rbPortrait.Checked   += (s, e) => RefreshPreview();
        rbLandscape.Checked  += (s, e) => RefreshPreview();
        tbLeft.TextChanged   += (s, e) => RefreshPreview();
        tbRight.TextChanged  += (s, e) => RefreshPreview();
        tbTop.TextChanged    += (s, e) => RefreshPreview();
        tbBottom.TextChanged += (s, e) => RefreshPreview();
        tbCustomW.TextChanged += (s, e) => RefreshPreview();
        tbCustomH.TextChanged += (s, e) => RefreshPreview();

        RefreshPreview();

        // ── Botões OK / Cancelar ──────────────────────────────────────────────
        var btnOk     = new Button { Content = L("PageSetup_OK"),     Width = 75, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(0, 3, 0, 3) };
        var btnCancel = new Button { Content = L("PageSetup_Cancel"), Width = 75, Padding = new Thickness(0, 3, 0, 3) };
        var btnPanel  = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btnPanel.Children.Add(btnOk);
        btnPanel.Children.Add(btnCancel);
        var btnRow = new Border { Padding = new Thickness(0, 8, 0, 0), Child = btnPanel };
        Grid.SetColumn(btnRow, 0); Grid.SetRow(btnRow, 1); Grid.SetColumnSpan(btnRow, 3);
        rootGrid.Children.Add(btnRow);

        dlg.Content = rootGrid;

        btnOk.Click += (s, e) =>
        {
            if (selectedPaperLocal != null)
                selectedPaper = selectedPaperLocal;
            else
            {
                double.TryParse(tbCustomW.Text, out double cw);
                double.TryParse(tbCustomH.Text, out double ch);
                selectedPaper = new PaperPreset(L("PageSetup_CustomSize"),
                    cw > 0 ? cw : 210, ch > 0 ? ch : 297);
            }
            double.TryParse(tbLeft.Text,   out pageMarginLeft);
            double.TryParse(tbRight.Text,  out pageMarginRight);
            double.TryParse(tbTop.Text,    out pageMarginTop);
            double.TryParse(tbBottom.Text, out pageMarginBottom);
            pageLandscape = rbLandscape.IsChecked == true;
            pageHeader    = tbHeader.Text;
            pageFooter    = tbFooter.Text;
            dlg.Close();
        };
        btnCancel.Click += (s, e) => dlg.Close();
        dlg.ShowDialog();
    }

    // Helper: seção com texto em negrito (GroupBox-like header sem borda)
    private static TextBlock MakeSectionBox(string text) => new()
    {
        Text       = text,
        FontWeight = FontWeights.Bold,
        Margin     = new Thickness(0, 0, 0, 2)
    };

    // Diálogo de ajuda para tokens de cabeçalho/rodapé
    private void ShowTokenHelpDialog()
    {
        var help = new Window
        {
            Title  = L("PageSetup_TokenHelp"),
            Width  = 300, Height = 240,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = this,
            ResizeMode  = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(help);

        var stack = new StackPanel { Margin = new Thickness(12) };
        var tokens = new[]
        {
            ("&f", L("HF_Token_File_Tip")),
            ("&p", L("HF_Token_Page_Tip")),
            ("&P", L("HF_Token_Pages_Tip")),
            ("&d", L("HF_Token_Date_Tip")),
            ("&t", L("HF_Token_Time_Tip")),
            ("&&", L("HF_Token_Amp_Tip")),
        };
        foreach (var (tok, desc) in tokens)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            row.Children.Add(new TextBlock { Text = tok, FontFamily = new FontFamily("Consolas"), Width = 30, FontWeight = FontWeights.Bold });
            row.Children.Add(new TextBlock { Text = desc });
            stack.Children.Add(row);
        }
        var btnClose = new Button { Content = L("Find_Close"), Width = 75, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(0, 3, 0, 3) };
        btnClose.Click += (_, _) => help.Close();
        stack.Children.Add(btnClose);
        help.Content = stack;
        help.ShowDialog();
    }


    // Helper: conteúdo visual de botão de orientação (ícone mini + texto)
    private static StackPanel MakeOrientContent(string label, bool portrait)
    {
        double iconW = portrait ? 18 : 26;
        double iconH = portrait ? 26 : 18;
        var icon = new Border
        {
            Width           = iconW, Height          = iconH,
            BorderBrush     = Brushes.DarkGray,
            BorderThickness = new Thickness(1),
            Background      = Brushes.White,
            Margin          = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(icon);
        sp.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        return sp;
    }
}
