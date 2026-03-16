using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Fastpad;

public partial class MainWindow
{
    /// <summary>
    /// Applies all colour properties from <paramref name="theme"/> to every
    /// named UI element. Safe to call from any context after InitializeComponent.
    /// </summary>
    private void ApplyTheme(AppTheme theme)
    {
        // ── Title bar (DWM) ───────────────────────────────────────────────
        SetTitleBarDark(theme.Mode == AppThemeMode.Dark);

        // ── Editor ────────────────────────────────────────────────────────
        MainTextBox.Background      = theme.BrEditorBg;
        MainTextBox.Foreground      = theme.BrEditorFg;
        MainTextBox.CaretBrush      = theme.BrCaret;
        MainTextBox.SelectionBrush  = theme.BrSelection;

        // ── Gutter ────────────────────────────────────────────────────────
        LineNumbersScrollViewer.Background = theme.BrLineNumBg;
        LineNumbersTextBlock.Foreground    = theme.BrLineNumFg;

        // ── Window / chrome ───────────────────────────────────────────────
        Background                  = theme.BrWindowBg;
        StatusBar.Background        = theme.BrStatusBg;
        StatusText.Foreground       = theme.BrStatusFg;

        // ── Status bar right-side items ───────────────────────────────────────
        // Separator colour: status foreground at ~30% opacity
        var sepColor = theme.StatusBarForeground;
        sepColor.A = 77; // ~30%
        var sepBrush = new SolidColorBrush(sepColor);
        StatusSep1.Background = sepBrush;
        StatusSep2.Background = sepBrush;
        StatusSep3.Background = sepBrush;
        StatusZoom.Foreground        = theme.BrStatusFg;
        StatusLineEnding.Foreground  = theme.BrStatusFg;
        StatusEncoding.Foreground    = theme.BrStatusFg;

        // ── Menu — inject styles into Application.Resources ───────────────
        ApplyMenuTheme(theme);

        // Update checkmark state in menu
        if (MenuThemeLight != null)
        {
            MenuThemeLight.IsChecked = theme.Mode == AppThemeMode.Light;
            MenuThemeDark.IsChecked  = theme.Mode == AppThemeMode.Dark;
        }
    }

    /// <summary>
    /// Rebuilds full ControlTemplate-based styles for Menu, MenuItem and Separator
    /// so that popup background, borders, hover colours and separators all respect
    /// the active theme. Pure code-behind — no external XAML required.
    /// </summary>
    private void ApplyMenuTheme(AppTheme theme)
    {
        var res      = Application.Current.Resources;
        var bg       = theme.BrMenuBg;
        var fg       = theme.BrMenuFg;
        var bgColor  = theme.MenuBackground;
        var fgColor  = theme.MenuForeground;

        // Hover/highlight brush:
        //   Light themes (bright bg) → Windows-10 blue highlight #CCE8FF
        //   Dark  themes             → bg + 40 on each channel
        bool isLight = (bgColor.R + bgColor.G + bgColor.B) / 3 > 128;
        var hlColor = isLight
            ? Color.FromRgb(0xCC, 0xE8, 0xFF)   // #CCE8FF — Windows 10 menu hover
            : Color.FromArgb(255,
                (byte)Math.Min(255, bgColor.R + 40),
                (byte)Math.Min(255, bgColor.G + 40),
                (byte)Math.Min(255, bgColor.B + 40));
        var hlBrush = new SolidColorBrush(hlColor);

        // Border/separator brush:
        //   Light → #D0D0D0 (visible on white)
        //   Dark  → bg + 25
        var borderColor = isLight
            ? Color.FromRgb(0xD0, 0xD0, 0xD0)
            : Color.FromArgb(255,
                (byte)Math.Min(255, bgColor.R + 25),
                (byte)Math.Min(255, bgColor.G + 25),
                (byte)Math.Min(255, bgColor.B + 25));
        var borderBrush = new SolidColorBrush(borderColor);

        // ── Menu bar style ────────────────────────────────────────────────────
        var menuBarStyle = new Style(typeof(Menu));
        menuBarStyle.Setters.Add(new Setter(Menu.BackgroundProperty, bg));
        menuBarStyle.Setters.Add(new Setter(Menu.ForegroundProperty, fg));
        res[typeof(Menu)] = menuBarStyle;

        // ── Separator style ───────────────────────────────────────────────────
        var sepStyle = new Style(typeof(Separator));
        sepStyle.Setters.Add(new Setter(Separator.BackgroundProperty, borderBrush));
        sepStyle.Setters.Add(new Setter(Separator.HeightProperty, 1.0));
        sepStyle.Setters.Add(new Setter(Separator.MarginProperty, new Thickness(4, 2, 4, 2)));
        res[typeof(Separator)] = sepStyle;

        // ── MenuItem style with full ControlTemplate ──────────────────────────
        // We build one Style that covers both top-level and submenu items by
        // overriding the template for all MenuItem instances.
        var itemStyle = new Style(typeof(MenuItem));
        itemStyle.Setters.Add(new Setter(MenuItem.BackgroundProperty, bg));
        itemStyle.Setters.Add(new Setter(MenuItem.ForegroundProperty, fg));
        itemStyle.Setters.Add(new Setter(MenuItem.BorderThicknessProperty, new Thickness(0)));

        // ControlTemplate for top-level (Header) items
        var topTemplate = BuildTopLevelMenuItemTemplate(bg, fg, hlBrush, borderBrush);
        var subTemplate = BuildSubmenuItemTemplateXaml(bg, fg, hlBrush, borderBrush);

        // Use a DataTrigger-equivalent: trigger on Role property
        // Role == TopLevelHeader or TopLevelItem  → topTemplate
        // Role == SubmenuHeader or SubmenuItem    → subTemplate
        // We apply via triggers on the style
        var triggerTop = new Trigger
        {
            Property = MenuItem.RoleProperty,
            Value    = MenuItemRole.TopLevelHeader
        };
        triggerTop.Setters.Add(new Setter(MenuItem.TemplateProperty, topTemplate));
        itemStyle.Triggers.Add(triggerTop);

        var triggerTopItem = new Trigger
        {
            Property = MenuItem.RoleProperty,
            Value    = MenuItemRole.TopLevelItem
        };
        triggerTopItem.Setters.Add(new Setter(MenuItem.TemplateProperty, topTemplate));
        itemStyle.Triggers.Add(triggerTopItem);

        var triggerSub = new Trigger
        {
            Property = MenuItem.RoleProperty,
            Value    = MenuItemRole.SubmenuHeader
        };
        triggerSub.Setters.Add(new Setter(MenuItem.TemplateProperty, subTemplate));
        itemStyle.Triggers.Add(triggerSub);

        var triggerSubItem = new Trigger
        {
            Property = MenuItem.RoleProperty,
            Value    = MenuItemRole.SubmenuItem
        };
        triggerSubItem.Setters.Add(new Setter(MenuItem.TemplateProperty, subTemplate));
        itemStyle.Triggers.Add(triggerSubItem);

        res[typeof(MenuItem)] = itemStyle;
    }

    // ── Template builders ─────────────────────────────────────────────────────

    /// <summary>Top-level menu item (sits directly in the Menu bar).</summary>
    private static ControlTemplate BuildTopLevelMenuItemTemplate(
        Brush bg, Brush fg, Brush hlBrush, Brush borderBrush)
    {
        var tpl = new ControlTemplate(typeof(MenuItem));

        // Root border
        var rootBorder = new FrameworkElementFactory(typeof(Border), "rootBorder");
        rootBorder.SetValue(Border.BackgroundProperty, bg);
        rootBorder.SetValue(Border.PaddingProperty, new Thickness(6, 2, 6, 2));

        // Content presenter for header text
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        cp.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        // Popup for submenu
        var popup = new FrameworkElementFactory(typeof(Popup), "PART_Popup");
        popup.SetValue(Popup.IsOpenProperty, new TemplateBindingExtension(MenuItem.IsSubmenuOpenProperty));
        popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
        popup.SetValue(Popup.AllowsTransparencyProperty, true);

        var popupBorder = new FrameworkElementFactory(typeof(Border));
        popupBorder.SetValue(Border.BackgroundProperty, bg);
        popupBorder.SetValue(Border.BorderBrushProperty, borderBrush);
        popupBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        popupBorder.SetValue(Grid.IsSharedSizeScopeProperty, true);

        var icp = new FrameworkElementFactory(typeof(ItemsPresenter), "ItemsPresenter");
        popupBorder.AppendChild(icp);
        popup.AppendChild(popupBorder);

        // Grid: column 0 = content, column 1 = popup
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.AppendChild(cp);
        grid.AppendChild(popup);

        rootBorder.AppendChild(grid);
        tpl.VisualTree = rootBorder;

        // Trigger: IsHighlighted / IsMouseOver → highlight bg
        var hlTrigger = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
        hlTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hlBrush, "rootBorder"));
        tpl.Triggers.Add(hlTrigger);

        var subOpenTrigger = new Trigger { Property = MenuItem.IsSubmenuOpenProperty, Value = true };
        subOpenTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hlBrush, "rootBorder"));
        tpl.Triggers.Add(subOpenTrigger);

        return tpl;
    }

    /// <summary>Submenu item (sits inside a popup) — Grid com SharedSizeGroup via XamlReader.Parse.</summary>
    private static ControlTemplate BuildSubmenuItemTemplateXaml(
        Brush bg, Brush fg, Brush hlBrush, Brush borderBrush)
    {
        // Converte SolidColorBrush → string "#RRGGBB" para interpolação no XAML inline
        static string ToHex(Brush b)
        {
            var c = ((SolidColorBrush)b).Color;
            return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        }

        string bgHex = ToHex(bg);
        string fgHex = ToHex(fg);
        string hlHex = ToHex(hlBrush);

        string xaml = $@"
<ControlTemplate TargetType=""MenuItem""
    xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
  <Grid>
    <Border x:Name=""rootBorder"" Background=""{bgHex}"" MinWidth=""260"" Padding=""0,5,4,5"">
      <Grid>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""34""/>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""Auto"" SharedSizeGroup=""GestureCol""/>
          <ColumnDefinition Width=""16""/>
        </Grid.ColumnDefinitions>
        <TextBlock x:Name=""checkGlyph"" Grid.Column=""0"" Text=""&#x2713;""
                   Foreground=""{fgHex}"" FontSize=""12""
                   HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                   Visibility=""Collapsed""/>
        <ContentPresenter Grid.Column=""1"" ContentSource=""Header""
                          RecognizesAccessKey=""True""
                          VerticalAlignment=""Center""/>
        <TextBlock Grid.Column=""2""
                   Text=""{{TemplateBinding InputGestureText}}""
                   Foreground=""{fgHex}"" Opacity=""0.65""
                   Margin=""24,0,0,0"" TextAlignment=""Right""
                   VerticalAlignment=""Center""/>
        <TextBlock x:Name=""arrow"" Grid.Column=""3"" Text=""&#x25B6;""
                   Foreground=""{fgHex}"" FontSize=""9""
                   HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                   Visibility=""Collapsed""/>
      </Grid>
    </Border>
    <Popup x:Name=""PART_Popup"" Placement=""Right"" AllowsTransparency=""True""
           IsOpen=""{{TemplateBinding IsSubmenuOpen}}"" Focusable=""False"">
      <Border Background=""{bgHex}"" BorderBrush=""{ToHex(borderBrush)}"" BorderThickness=""1""
              Grid.IsSharedSizeScope=""True"">
        <ItemsPresenter/>
      </Border>
    </Popup>
  </Grid>
  <ControlTemplate.Triggers>
    <Trigger Property=""IsHighlighted"" Value=""True"">
      <Setter TargetName=""rootBorder"" Property=""Background"" Value=""{hlHex}""/>
    </Trigger>
    <Trigger Property=""IsChecked"" Value=""True"">
      <Setter TargetName=""checkGlyph"" Property=""Visibility"" Value=""Visible""/>
    </Trigger>
    <Trigger Property=""Role"" Value=""SubmenuHeader"">
      <Setter TargetName=""arrow"" Property=""Visibility"" Value=""Visible""/>
    </Trigger>
    <Trigger Property=""IsEnabled"" Value=""False"">
      <Setter TargetName=""rootBorder"" Property=""Opacity"" Value=""0.4""/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>";

        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
    }

    // ── Theme menu handlers ───────────────────────────────────────────────────

    private void ThemeLight_Click(object sender, RoutedEventArgs e)
    {
        ThemeManager.Apply(AppTheme.Light);
    }

    private void ThemeDark_Click(object sender, RoutedEventArgs e)
    {
        ThemeManager.Apply(AppTheme.Dark);
    }

    private void ThemeCustomize_Click(object sender, RoutedEventArgs e)
    {
        ShowThemeEditorDialog();
    }

    private void ShowThemeEditorDialog()
    {
        // Work on a clone so Cancel truly discards all changes
        var working = ThemeManager.Current.Clone();
        working.Mode = AppThemeMode.Custom;

        var dlg = new Window
        {
            Title  = L("ThemeEditor_Title"),
            Width  = 520, Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = this,
            ResizeMode  = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(dlg);

        // ── Outer layout ─────────────────────────────────────────────────────
        var outerStack = new StackPanel { Margin = new Thickness(12) };
        dlg.Content = outerStack;

        // ── Colour rows ──────────────────────────────────────────────────────
        // Each row: label | colour swatch | "…" picker button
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
                Content           = "…",
                Width             = 28,
                Height            = 22,
                Margin            = new Thickness(0, 0, 0, 4),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip           = slot.Label
            };
            pickBtn.Click += (_, _) =>
            {
                Color? picked = ShowColorPickerDialog(slot.Get(working), dlg, ThemeManager.Current);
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

    // ── Inline colour picker ─────────────────────────────────────────────────

    /// <summary>
    /// Shows a small WPF-native colour picker dialog.
    /// Returns the chosen <see cref="Color"/>, or null if cancelled.
    /// </summary>
    private static Color? ShowColorPickerDialog(Color initial, Window owner, AppTheme theme)
    {
        Color current = initial;
        bool confirmed = false;

        var dlg = new Window
        {
            Title               = "Cor",
            Width               = 380, Height = 340,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner               = owner,
            ResizeMode          = ResizeMode.NoResize,
            WindowStyle         = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(dlg, theme);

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

        // ── Swatches grid (8 columns × 5 rows of curated colours) ────────────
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
