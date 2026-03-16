using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Fastpad;

public partial class MainWindow
{
    // ── Dialog theming ────────────────────────────────────────────────────────

    /// <summary>
    /// Applies the current theme colours to a dialog Window by setting its
    /// Background/Foreground and injecting resource-dictionary styles for all
    /// common control types used inside dialogs.
    /// Must be called after the Window's Content is set so that existing
    /// elements also inherit the brushes via resource lookup.
    /// </summary>
    private void ApplyDialogTheme(Window dlg)
    {
        var theme = ThemeManager.Current;
        ApplyDialogTheme(dlg, theme);
    }

    private static void ApplyDialogTheme(Window dlg, AppTheme theme)
    {
        // Title bar dark mode (DWM) — only possible once the HWND exists, so do it on Loaded
        bool isDark = theme.Mode == AppThemeMode.Dark;

        var winBg  = theme.BrWindowBg;
        var winFg  = theme.BrMenuFg;           // use menu fg for dialog text
        var menuBg = theme.BrMenuBg;
        var menuFg = theme.BrMenuFg;

        // ── Window itself ──────────────────────────────────────────────────────
        dlg.Background = winBg;
        dlg.Foreground = winFg;

        // Apply DWM dark title bar once HWND is available, then force a repaint
        dlg.Loaded += (_, _) =>
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(dlg).Handle;
            if (hwnd == IntPtr.Zero) return;
            int val = isDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int));
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_LEGACY, ref val, sizeof(int));
            // Force non-client area repaint so the title bar colour updates immediately
            SendMessage(hwnd, WM_NCACTIVATE, new IntPtr(1), IntPtr.Zero);
            SendMessage(hwnd, WM_NCACTIVATE, new IntPtr(0), IntPtr.Zero);
            SendMessage(hwnd, WM_NCACTIVATE, new IntPtr(1), IntPtr.Zero);
        };

        // ── Determine accent colours from menu background ──────────────────────
        var bgColor = theme.MenuBackground;
        bool isLight = (bgColor.R + bgColor.G + bgColor.B) / 3 > 128;

        var hlColor = isLight
            ? Color.FromRgb(0xCC, 0xE8, 0xFF)
            : Color.FromArgb(255,
                (byte)Math.Min(255, bgColor.R + 40),
                (byte)Math.Min(255, bgColor.G + 40),
                (byte)Math.Min(255, bgColor.B + 40));
        var hlBrush = new SolidColorBrush(hlColor);

        var borderColor = isLight
            ? Color.FromRgb(0xD0, 0xD0, 0xD0)
            : Color.FromArgb(255,
                (byte)Math.Min(255, bgColor.R + 35),
                (byte)Math.Min(255, bgColor.G + 35),
                (byte)Math.Min(255, bgColor.B + 35));
        var borderBrush = new SolidColorBrush(borderColor);

        // Slightly lighter input background (editor bg at 85% blend toward menu bg)
        var inputBgColor = Color.FromRgb(
            (byte)(theme.EditorBackground.R * 0.85 + bgColor.R * 0.15),
            (byte)(theme.EditorBackground.G * 0.85 + bgColor.G * 0.15),
            (byte)(theme.EditorBackground.B * 0.85 + bgColor.B * 0.15));
        var inputBg = new SolidColorBrush(inputBgColor);
        var inputFg = new SolidColorBrush(theme.EditorForeground);
        var inputBorder = borderBrush;

        var res = dlg.Resources;

        // ── TextBlock ──────────────────────────────────────────────────────────
        var tbStyle = new Style(typeof(TextBlock));
        tbStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, winFg));
        res[typeof(TextBlock)] = tbStyle;

        // ── Label ─────────────────────────────────────────────────────────────
        var lblStyle = new Style(typeof(Label));
        lblStyle.Setters.Add(new Setter(Label.ForegroundProperty, winFg));
        lblStyle.Setters.Add(new Setter(Label.BackgroundProperty, Brushes.Transparent));
        res[typeof(Label)] = lblStyle;

        // ── TextBox ───────────────────────────────────────────────────────────
        var txStyle = new Style(typeof(TextBox));
        txStyle.Setters.Add(new Setter(TextBox.BackgroundProperty, inputBg));
        txStyle.Setters.Add(new Setter(TextBox.ForegroundProperty, inputFg));
        txStyle.Setters.Add(new Setter(TextBox.BorderBrushProperty, inputBorder));
        txStyle.Setters.Add(new Setter(TextBox.BorderThicknessProperty, new Thickness(1)));
        txStyle.Setters.Add(new Setter(TextBox.SelectionBrushProperty, hlBrush));
        txStyle.Setters.Add(new Setter(TextBox.CaretBrushProperty, inputFg));
        res[typeof(TextBox)] = txStyle;

        // ── Button ────────────────────────────────────────────────────────────
        var btnTemplate = BuildDialogButtonTemplate(menuBg, menuFg, hlBrush, borderBrush);
        var btnStyle = new Style(typeof(Button));
        btnStyle.Setters.Add(new Setter(Button.BackgroundProperty, menuBg));
        btnStyle.Setters.Add(new Setter(Button.ForegroundProperty, menuFg));
        btnStyle.Setters.Add(new Setter(Button.BorderBrushProperty, borderBrush));
        btnStyle.Setters.Add(new Setter(Button.BorderThicknessProperty, new Thickness(1)));
        btnStyle.Setters.Add(new Setter(Button.PaddingProperty, new Thickness(8, 3, 8, 3)));
        btnStyle.Setters.Add(new Setter(Button.TemplateProperty, btnTemplate));
        res[typeof(Button)] = btnStyle;

        // ── CheckBox — full ControlTemplate so the box itself is themed ────────
        res[typeof(CheckBox)] = BuildCheckBoxStyle(winFg, inputBg, inputBorder, hlBrush);

        // ── RadioButton — full ControlTemplate so the circle is themed ─────────
        res[typeof(RadioButton)] = BuildRadioButtonStyle(winFg, inputBg, inputBorder, hlBrush);

        // ── ComboBox — full ControlTemplate via XamlReader so popup is themed ──
        res[typeof(ComboBox)]     = BuildComboBoxStyle(inputBg, inputFg, inputBorder, menuBg, menuFg, hlBrush, borderBrush);
        res[typeof(ComboBoxItem)] = BuildComboBoxItemStyle(menuBg, menuFg, hlBrush);

        // ── Separator ─────────────────────────────────────────────────────────
        var sepStyle = new Style(typeof(Separator));
        sepStyle.Setters.Add(new Setter(Separator.BackgroundProperty, borderBrush));
        res[typeof(Separator)] = sepStyle;

        // ── ScrollViewer ──────────────────────────────────────────────────────
        var svStyle = new Style(typeof(ScrollViewer));
        svStyle.Setters.Add(new Setter(ScrollViewer.BackgroundProperty, winBg));
        res[typeof(ScrollViewer)] = svStyle;

        // ── ScrollBar (vertical + horizontal) ────────────────────────────────
        res[typeof(ScrollBar)] = BuildScrollBarStyle(menuBg, menuFg, borderBrush, hlBrush);

        // ── GroupBox — full ControlTemplate so header + border are themed ─────
        res[typeof(GroupBox)] = BuildGroupBoxStyle(winBg, winFg, borderBrush);
    }

    // ── ShowMsgDialog ─────────────────────────────────────────────────────────
    /// <summary>
    /// Themed replacement for MessageBox.Show.
    /// Supports three button layouts:
    ///   • OK only          (buttons = MessageBoxButton.OK)
    ///   • OK / Cancel      (buttons = MessageBoxButton.OKCancel)
    ///   • Yes / No / Cancel (buttons = MessageBoxButton.YesNoCancel)
    /// Returns the button the user clicked as a <see cref="MessageBoxResult"/>.
    /// </summary>
    private MessageBoxResult ShowMsgDialog(
        string message,
        string title,
        MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage  image   = MessageBoxImage.None)
    {
        var theme = ThemeManager.Current;

        var dlg = new Window
        {
            Title                 = title,
            SizeToContent         = SizeToContent.WidthAndHeight,
            MinWidth              = 340,
            MaxWidth              = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner                 = this,
            ResizeMode            = ResizeMode.NoResize,
            WindowStyle           = WindowStyle.SingleBorderWindow,
            ShowInTaskbar         = false
        };
        ApplyDialogTheme(dlg, theme);

        // ── Icon glyph ────────────────────────────────────────────────────────
        string iconGlyph = image switch
        {
            MessageBoxImage.Warning     => "⚠",
            MessageBoxImage.Error       => "✖",
            MessageBoxImage.Information => "ℹ",
            MessageBoxImage.Question    => "?",
            _                           => string.Empty
        };

        // ── Outer layout ──────────────────────────────────────────────────────
        var outerGrid = new Grid { Margin = new Thickness(20, 16, 20, 16) };
        outerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        outerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
        outerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ── Message row ───────────────────────────────────────────────────────
        var msgRow = new StackPanel { Orientation = Orientation.Horizontal };

        if (!string.IsNullOrEmpty(iconGlyph))
        {
            var iconTb = new TextBlock
            {
                Text              = iconGlyph,
                FontSize          = 22,
                VerticalAlignment = VerticalAlignment.Top,
                Margin            = new Thickness(0, 0, 12, 0),
                Foreground        = theme.BrMenuFg
            };
            msgRow.Children.Add(iconTb);
        }

        var msgTb = new TextBlock
        {
            Text          = message,
            TextWrapping  = TextWrapping.Wrap,
            MaxWidth      = 420,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground    = theme.BrMenuFg
        };
        msgRow.Children.Add(msgTb);

        Grid.SetRow(msgRow, 0);
        outerGrid.Children.Add(msgRow);

        // ── Button row ────────────────────────────────────────────────────────
        var btnPanel = new StackPanel
        {
            Orientation         = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var result = MessageBoxResult.None;

        void AddBtn(string label, MessageBoxResult res, bool isDefault = false, bool isCancel = false)
        {
            var btn = new Button
            {
                Content      = label,
                MinWidth     = 80,
                Height       = 26,
                Margin       = new Thickness(6, 0, 0, 0),
                IsDefault    = isDefault,
                IsCancel     = isCancel,
                Tag          = res
            };
            btn.Click += (_, _) => { result = res; dlg.Close(); };
            btnPanel.Children.Add(btn);
        }

        switch (buttons)
        {
            case MessageBoxButton.OK:
                AddBtn(L("Btn_OK"), MessageBoxResult.OK, isDefault: true, isCancel: true);
                result = MessageBoxResult.OK; // default if closed via X
                break;
            case MessageBoxButton.OKCancel:
                AddBtn(L("Btn_OK"),     MessageBoxResult.OK,     isDefault: true);
                AddBtn(L("Btn_Cancel"), MessageBoxResult.Cancel, isCancel: true);
                result = MessageBoxResult.Cancel;
                break;
            case MessageBoxButton.YesNo:
                AddBtn(L("Btn_Yes"), MessageBoxResult.Yes, isDefault: true);
                AddBtn(L("Btn_No"),  MessageBoxResult.No,  isCancel: true);
                result = MessageBoxResult.No;
                break;
            case MessageBoxButton.YesNoCancel:
                AddBtn(L("Btn_Yes"),    MessageBoxResult.Yes,    isDefault: true);
                AddBtn(L("Btn_No"),     MessageBoxResult.No);
                AddBtn(L("Btn_Cancel"), MessageBoxResult.Cancel, isCancel: true);
                result = MessageBoxResult.Cancel;
                break;
        }

        Grid.SetRow(btnPanel, 2);
        outerGrid.Children.Add(btnPanel);

        dlg.Content = outerGrid;
        dlg.ShowDialog();
        return result;
    }

    /// <summary>Builds a themed Style for CheckBox with a custom ControlTemplate.</summary>
    private static Style BuildCheckBoxStyle(Brush fg, Brush boxBg, Brush boxBorder, Brush hlBrush)
    {
        // Outer StackPanel (horizontal: box | content)
        var root = new FrameworkElementFactory(typeof(StackPanel));
        root.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

        // The checkbox square
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.WidthProperty, 13.0);
        bd.SetValue(Border.HeightProperty, 13.0);
        bd.SetValue(Border.MarginProperty, new Thickness(0, 0, 5, 0));
        bd.SetValue(Border.BackgroundProperty, boxBg);
        bd.SetValue(Border.BorderBrushProperty, boxBorder);
        bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        bd.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        // Checkmark path inside the box
        var chk = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path), "chk");
        chk.SetValue(System.Windows.Shapes.Path.DataProperty,
            System.Windows.Media.Geometry.Parse("M1,4 L4,7 L9,1"));
        chk.SetValue(System.Windows.Shapes.Path.StrokeProperty, fg);
        chk.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty, 2.0);
        chk.SetValue(FrameworkElement.WidthProperty, 9.0);
        chk.SetValue(FrameworkElement.HeightProperty, 7.0);
        chk.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        bd.AppendChild(chk);
        root.AppendChild(bd);

        // Label
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        root.AppendChild(cp);

        var tpl = new ControlTemplate(typeof(CheckBox)) { VisualTree = root };

        // IsChecked trigger → show checkmark
        var checkedTrigger = new Trigger { Property = CheckBox.IsCheckedProperty, Value = true };
        checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "chk"));
        tpl.Triggers.Add(checkedTrigger);

        // Hover trigger → highlight box
        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hlBrush, "bd"));
        tpl.Triggers.Add(hoverTrigger);

        var style = new Style(typeof(CheckBox));
        style.Setters.Add(new Setter(CheckBox.ForegroundProperty, fg));
        style.Setters.Add(new Setter(CheckBox.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(CheckBox.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(CheckBox.TemplateProperty, tpl));
        return style;
    }

    /// <summary>Builds a themed Style for RadioButton with a custom ControlTemplate.</summary>
    private static Style BuildRadioButtonStyle(Brush fg, Brush boxBg, Brush boxBorder, Brush hlBrush)
    {
        // Outer StackPanel (horizontal: circle | content)
        var root = new FrameworkElementFactory(typeof(StackPanel));
        root.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

        // Grid holding outer+inner ellipses
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.SetValue(FrameworkElement.WidthProperty, 13.0);
        grid.SetValue(FrameworkElement.HeightProperty, 13.0);
        grid.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 5, 0));
        grid.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        var outer = new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse), "outer");
        outer.SetValue(System.Windows.Shapes.Shape.StrokeProperty, boxBorder);
        outer.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty, 1.0);
        outer.SetValue(System.Windows.Shapes.Shape.FillProperty, boxBg);

        var inner = new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse), "inner");
        inner.SetValue(FrameworkElement.WidthProperty, 5.0);
        inner.SetValue(FrameworkElement.HeightProperty, 5.0);
        inner.SetValue(System.Windows.Shapes.Shape.FillProperty, fg);
        inner.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);

        grid.AppendChild(outer);
        grid.AppendChild(inner);
        root.AppendChild(grid);

        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        root.AppendChild(cp);

        var tpl = new ControlTemplate(typeof(RadioButton)) { VisualTree = root };

        var checkedTrigger = new Trigger { Property = RadioButton.IsCheckedProperty, Value = true };
        checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "inner"));
        tpl.Triggers.Add(checkedTrigger);

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(System.Windows.Shapes.Shape.FillProperty, hlBrush, "outer"));
        tpl.Triggers.Add(hoverTrigger);

        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(RadioButton.ForegroundProperty, fg));
        style.Setters.Add(new Setter(RadioButton.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(RadioButton.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(RadioButton.TemplateProperty, tpl));
        return style;
    }

    /// <summary>Builds a fully themed Style for ComboBox (dropdown arrow + popup background).</summary>
    // Builds a themed Style for ComboBox.
    // Does NOT replace the ControlTemplate — the default WPF template is kept so the
    // dropdown Popup opens correctly. Only visual properties (colours) are overridden.
    // ComboBoxItem gets its own full template so the popup background/foreground are themed.
    private static Style BuildComboBoxStyle(
        Brush inputBg, Brush inputFg, Brush inputBorder,
        Brush menuBg, Brush menuFg, Brush hlBrush, Brush borderBrush)
    {
        var style = new Style(typeof(ComboBox));
        style.Setters.Add(new Setter(ComboBox.BackgroundProperty,      inputBg));
        style.Setters.Add(new Setter(ComboBox.ForegroundProperty,      inputFg));
        style.Setters.Add(new Setter(ComboBox.BorderBrushProperty,     inputBorder));
        style.Setters.Add(new Setter(ComboBox.BorderThicknessProperty, new Thickness(1)));
        return style;
    }

    /// <summary>Builds a themed Style for ComboBoxItem (used inside the dropdown popup).</summary>
    private static Style BuildComboBoxItemStyle(Brush menuBg, Brush menuFg, Brush hlBrush)
    {
        string cBg = BrushToHex(menuBg);
        string cFg = BrushToHex(menuFg);
        string cHl = BrushToHex(hlBrush);

        string xaml = $@"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
       xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
       TargetType=""{{x:Type ComboBoxItem}}"">
  <Setter Property=""Background"" Value=""{cBg}""/>
  <Setter Property=""Foreground"" Value=""{cFg}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""{{x:Type ComboBoxItem}}"">
        <Border x:Name=""bd""
                Background=""{cBg}""
                Padding=""4,2,4,2"">
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsHighlighted"" Value=""True"">
            <Setter TargetName=""bd"" Property=""Background"" Value=""{cHl}""/>
          </Trigger>
          <Trigger Property=""IsSelected"" Value=""True"">
            <Setter TargetName=""bd"" Property=""Background"" Value=""{cHl}""/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
        return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
    }

    // ── ThemeComboBoxDropDown ──────────────────────────────────────────────────
    /// <summary>
    /// Hooks into a ComboBox's DropDownOpened event to apply dark/light theme
    /// colours to the popup chrome and each ComboBoxItem container.
    /// Call once after creating the ComboBox.
    /// </summary>
    private static void ThemeComboBoxDropDown(ComboBox combo)
    {
        combo.DropDownOpened += (_, _) =>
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

            var itemStyle = BuildComboBoxItemStyle(theme.BrMenuBg, theme.BrMenuFg, hlBrush);

            // Apply style to each generated ComboBoxItem container
            for (int i = 0; i < combo.Items.Count; i++)
            {
                var container = combo.ItemContainerGenerator.ContainerFromIndex(i) as ComboBoxItem;
                if (container != null)
                {
                    container.Style = itemStyle;
                }
            }

            // Walk the visual tree to find the popup Border and theme it
            combo.ApplyTemplate();
            var popup = combo.Template?.FindName("PART_Popup", combo)
                        as System.Windows.Controls.Primitives.Popup;
            if (popup?.Child is FrameworkElement popupRoot)
            {
                ThemePopupVisualTree(popupRoot, theme.BrMenuBg, theme.BrMenuBorder);
            }
        };
    }

    /// <summary>Recursively walks the visual tree to set Background/BorderBrush on all Borders.</summary>
    private static void ThemePopupVisualTree(DependencyObject root, Brush bg, Brush border)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Border bd)
            {
                bd.Background  = bg;
                bd.BorderBrush = border;
            }
            ThemePopupVisualTree(child, bg, border);
        }
    }

    /// <summary>Converts a Brush to a #AARRGGBB or #RRGGBB hex string for use in XAML strings.</summary>
    private static string BrushToHex(Brush brush)
    {
        if (brush is SolidColorBrush scb)
        {
            var c = scb.Color;
            return c.A == 255
                ? $"#{c.R:X2}{c.G:X2}{c.B:X2}"
                : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
        }
        return "#FF000000";
    }

    /// <summary>Builds a simple themed ControlTemplate for Button.</summary>
    private static ControlTemplate BuildDialogButtonTemplate(
        Brush bg, Brush fg, Brush hlBrush, Brush borderBrush)
    {
        var tpl = new ControlTemplate(typeof(Button));

        var border = new FrameworkElementFactory(typeof(Border), "bd");
        border.SetValue(Border.BackgroundProperty, bg);
        border.SetValue(Border.BorderBrushProperty, borderBrush);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(cp);
        tpl.VisualTree = border;

        // Hover
        var hlTrigger = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
        hlTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hlBrush, "bd"));
        tpl.Triggers.Add(hlTrigger);

        // Pressed
        var pressedTrigger = new Trigger { Property = Button.IsPressedProperty, Value = true };
        pressedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hlBrush, "bd"));
        pressedTrigger.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "bd"));
        tpl.Triggers.Add(pressedTrigger);

        // Disabled
        var disabledTrigger = new Trigger { Property = Button.IsEnabledProperty, Value = false };
        disabledTrigger.Setters.Add(new Setter(Border.OpacityProperty, 0.4, "bd"));
        tpl.Triggers.Add(disabledTrigger);

        return tpl;
    }

    // ── BuildScrollBarStyle ───────────────────────────────────────────────────
    // ── BuildGroupBoxStyle ────────────────────────────────────────────────────
    // Replaces the default GroupBox template which hardcodes SystemColors,
    // so the header label and border are drawn with the current theme colours.
    // Uses XamlReader.Parse to avoid Binding/RelativeSource namespace issues.
    private static Style BuildGroupBoxStyle(Brush bg, Brush fg, Brush border)
    {
        string cBg     = BrushToHex(bg);
        string cFg     = BrushToHex(fg);
        string cBorder = BrushToHex(border);

        string xaml = $@"
<ControlTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                 xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
                 TargetType=""{{x:Type GroupBox}}"">
  <Grid>
    <Grid.RowDefinitions>
      <RowDefinition Height=""Auto""/>
      <RowDefinition Height=""*""/>
    </Grid.RowDefinitions>
    <Border Grid.Row=""0"" Grid.RowSpan=""2"" Margin=""0,8,0,0""
            BorderBrush=""{cBorder}"" BorderThickness=""1""
            Background=""{cBg}"" SnapsToDevicePixels=""True""/>
    <Border Grid.Row=""0"" Background=""{cBg}"" Margin=""6,0,6,0""
            Padding=""2,0,2,0"" HorizontalAlignment=""Left"" Panel.ZIndex=""1"">
      <ContentPresenter ContentSource=""Header"">
        <ContentPresenter.Resources>
          <Style TargetType=""TextBlock"">
            <Setter Property=""Foreground"" Value=""{cFg}""/>
          </Style>
        </ContentPresenter.Resources>
      </ContentPresenter>
    </Border>
    <ContentPresenter Grid.Row=""1"" Margin=""6,2,6,6""/>
  </Grid>
</ControlTemplate>";

        var ct = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);

        var style = new Style(typeof(GroupBox));
        style.Setters.Add(new Setter(GroupBox.ForegroundProperty, fg));
        style.Setters.Add(new Setter(GroupBox.BackgroundProperty, bg));
        style.Setters.Add(new Setter(GroupBox.BorderBrushProperty, border));
        style.Setters.Add(new Setter(GroupBox.TemplateProperty, ct));
        return style;
    }

    // ── BuildContextMenuStyle ─────────────────────────────────────────────────
    // Replaces the default ContextMenu template which hardcodes SystemColors,
    // ensuring the popup border and background use the current theme colours.
    // Uses XamlReader.Parse to avoid Binding/RelativeSource namespace issues.
    private static Style BuildContextMenuStyle(Brush bg, Brush fg, Brush border)
    {
        string cBg     = BrushToHex(bg);
        string cBorder = BrushToHex(border);
        string xaml = $@"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
       xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
       TargetType=""{{x:Type ContextMenu}}"">
  <Setter Property=""Background"" Value=""{cBg}""/>
  <Setter Property=""BorderBrush"" Value=""{cBorder}""/>
  <Setter Property=""BorderThickness"" Value=""1""/>
  <Setter Property=""Padding"" Value=""2""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""{{x:Type ContextMenu}}"">
        <Border Background=""{cBg}""
                BorderBrush=""{cBorder}""
                BorderThickness=""1""
                SnapsToDevicePixels=""True"">
          <StackPanel IsItemsHost=""True"" KeyboardNavigation.DirectionalNavigation=""Cycle""/>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
        return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
    }

    // ── BuildMenuItemStyle ────────────────────────────────────────────────────
    // Provides a fully themed MenuItem style (normal + hover + checked states).
    private static Style BuildMenuItemStyle(Brush bg, Brush fg, Brush hlBrush, Brush border)
    {
        string cBg     = BrushToHex(bg);
        string cFg     = BrushToHex(fg);
        string cHl     = BrushToHex(hlBrush);
        string cBorder = BrushToHex(border);
        string xaml = $@"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
       xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
       TargetType=""{{x:Type MenuItem}}"">
  <Setter Property=""Background"" Value=""{cBg}""/>
  <Setter Property=""Foreground"" Value=""{cFg}""/>
  <Setter Property=""BorderThickness"" Value=""0""/>
  <Setter Property=""Padding"" Value=""24,4,8,4""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""{{x:Type MenuItem}}"">
        <Border x:Name=""Bd""
                Background=""{cBg}""
                BorderBrush=""Transparent""
                BorderThickness=""0""
                Padding=""{{TemplateBinding Padding}}"">
          <Grid>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width=""16""/>
              <ColumnDefinition Width=""*""/>
            </Grid.ColumnDefinitions>
            <TextBlock x:Name=""Check"" Grid.Column=""0""
                       Text=""✓"" Foreground=""{cFg}""
                       VerticalAlignment=""Center""
                       Visibility=""Collapsed""/>
            <ContentPresenter Grid.Column=""1""
                              ContentSource=""Header""
                              VerticalAlignment=""Center""/>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsHighlighted"" Value=""True"">
            <Setter TargetName=""Bd"" Property=""Background"" Value=""{cHl}""/>
          </Trigger>
          <Trigger Property=""IsChecked"" Value=""True"">
            <Setter TargetName=""Check"" Property=""Visibility"" Value=""Visible""/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
        return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
    }
    // Builds a themed ScrollBar Style using XamlReader.Parse.
    // Track requires IAddChild and cannot be used with FrameworkElementFactory.AppendChild,
    // so XamlReader is the only viable approach here.
    private static Style BuildScrollBarStyle(
        Brush trackBg, Brush thumbFg, Brush borderBrush, Brush hlBrush)
    {
        string cTrack  = BrushToHex(trackBg);
        string cThumb  = BrushToHex(thumbFg);
        string cHl     = BrushToHex(hlBrush);

        string xaml = $@"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
       xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
       TargetType=""{{x:Type ScrollBar}}"">
  <Setter Property=""Background"" Value=""{cTrack}""/>
  <Setter Property=""Width"" Value=""14""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""{{x:Type ScrollBar}}"">
        <Grid>
          <Grid.RowDefinitions>
            <RowDefinition Height=""14""/>
            <RowDefinition Height=""*""/>
            <RowDefinition Height=""14""/>
          </Grid.RowDefinitions>
          <Border Grid.Row=""0"" Background=""{cTrack}"">
            <RepeatButton x:Name=""PART_LineUpButton""
                          Command=""ScrollBar.LineUpCommand""
                          Background=""Transparent"" BorderThickness=""0"">
              <Path Data=""M0,4 L4,0 L8,4 Z"" Fill=""{cThumb}""
                    HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </RepeatButton>
          </Border>
          <Border Grid.Row=""1"" Background=""{cTrack}"">
            <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
              <Track.DecreaseRepeatButton>
                <RepeatButton Command=""ScrollBar.PageUpCommand""
                              Background=""Transparent"" BorderThickness=""0"" Opacity=""0""/>
              </Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton>
                <RepeatButton Command=""ScrollBar.PageDownCommand""
                              Background=""Transparent"" BorderThickness=""0"" Opacity=""0""/>
              </Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType=""{{x:Type Thumb}}"">
                      <Border x:Name=""thumbBd"" Background=""{cThumb}""
                              CornerRadius=""3"" Margin=""2,0,2,0""/>
                      <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                          <Setter TargetName=""thumbBd"" Property=""Background"" Value=""{cHl}""/>
                        </Trigger>
                        <Trigger Property=""IsDragging"" Value=""True"">
                          <Setter TargetName=""thumbBd"" Property=""Background"" Value=""{cHl}""/>
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Border>
          <Border Grid.Row=""2"" Background=""{cTrack}"">
            <RepeatButton x:Name=""PART_LineDownButton""
                          Command=""ScrollBar.LineDownCommand""
                          Background=""Transparent"" BorderThickness=""0"">
              <Path Data=""M0,0 L4,4 L8,0 Z"" Fill=""{cThumb}""
                    HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </RepeatButton>
          </Border>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
  <Style.Triggers>
    <Trigger Property=""Orientation"" Value=""Horizontal"">
      <Setter Property=""Height"" Value=""14""/>
      <Setter Property=""Width"" Value=""NaN""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""{{x:Type ScrollBar}}"">
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width=""14""/>
                <ColumnDefinition Width=""*""/>
                <ColumnDefinition Width=""14""/>
              </Grid.ColumnDefinitions>
              <Border Grid.Column=""0"" Background=""{cTrack}"">
                <RepeatButton x:Name=""PART_LineLeftButton""
                              Command=""ScrollBar.LineLeftCommand""
                              Background=""Transparent"" BorderThickness=""0"">
                  <Path Data=""M4,0 L0,4 L4,8 Z"" Fill=""{cThumb}""
                        HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                </RepeatButton>
              </Border>
              <Border Grid.Column=""1"" Background=""{cTrack}"">
                <Track x:Name=""PART_Track"" Orientation=""Horizontal"">
                  <Track.DecreaseRepeatButton>
                    <RepeatButton Command=""ScrollBar.PageLeftCommand""
                                  Background=""Transparent"" BorderThickness=""0"" Opacity=""0""/>
                  </Track.DecreaseRepeatButton>
                  <Track.IncreaseRepeatButton>
                    <RepeatButton Command=""ScrollBar.PageRightCommand""
                                  Background=""Transparent"" BorderThickness=""0"" Opacity=""0""/>
                  </Track.IncreaseRepeatButton>
                  <Track.Thumb>
                    <Thumb>
                      <Thumb.Template>
                        <ControlTemplate TargetType=""{{x:Type Thumb}}"">
                          <Border x:Name=""thumbBd"" Background=""{cThumb}""
                                  CornerRadius=""3"" Margin=""0,2,0,2""/>
                          <ControlTemplate.Triggers>
                            <Trigger Property=""IsMouseOver"" Value=""True"">
                              <Setter TargetName=""thumbBd"" Property=""Background"" Value=""{cHl}""/>
                            </Trigger>
                            <Trigger Property=""IsDragging"" Value=""True"">
                              <Setter TargetName=""thumbBd"" Property=""Background"" Value=""{cHl}""/>
                            </Trigger>
                          </ControlTemplate.Triggers>
                        </ControlTemplate>
                      </Thumb.Template>
                    </Thumb>
                  </Track.Thumb>
                </Track>
              </Border>
              <Border Grid.Column=""2"" Background=""{cTrack}"">
                <RepeatButton x:Name=""PART_LineRightButton""
                              Command=""ScrollBar.LineRightCommand""
                              Background=""Transparent"" BorderThickness=""0"">
                  <Path Data=""M0,0 L4,4 L0,8 Z"" Fill=""{cThumb}""
                        HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                </RepeatButton>
              </Border>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Trigger>
  </Style.Triggers>
</Style>";

        return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
    }
}
