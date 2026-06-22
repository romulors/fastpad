using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        ThemeEditorDialog.Show(this, Localization);
    }

}
