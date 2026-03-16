using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Printing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Fastpad;

// Custom routed commands not covered by ApplicationCommands
public static class CustomCommands
{
    public static readonly RoutedCommand GoTo     = new("GoTo",     typeof(CustomCommands));
    public static readonly RoutedCommand FindNext = new("FindNext", typeof(CustomCommands));
    public static readonly RoutedCommand TimeDate = new("TimeDate", typeof(CustomCommands));
}

public enum LineEnding
{
    CRLF,  // Windows \r\n
    LF,    // Unix \n
    CR     // Old Mac \r
}

public enum FileEncoding
{
    UTF8,      // UTF-8 without BOM
    UTF8BOM,   // UTF-8 with BOM
    UTF16LE,   // UTF-16 Little Endian
    UTF16BE,   // UTF-16 Big Endian
    ANSI       // System default (Windows-1252 / regional)
}

public partial class MainWindow : Window
{
    // ── DWM dark title bar ────────────────────────────────────────────────────
    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE        = 20;  // Win10 18985+ / Win11
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_LEGACY = 19;  // older Win10
    private const int WM_NCACTIVATE = 0x0086;

    private void SetTitleBarDark(bool dark)
    {
        if (!IsLoaded) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        int val = dark ? 1 : 0;

        // Try the modern attribute first (Win10 18985+ / Win11); fall back to legacy
        int hr = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int));
        if (hr != 0)
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_LEGACY, ref val, sizeof(int));

        // Force the non-client area to redraw immediately so the change is visible
        // without needing to move/click the window.
        SendMessage(hwnd, WM_NCACTIVATE, new IntPtr(0), IntPtr.Zero);
        SendMessage(hwnd, WM_NCACTIVATE, new IntPtr(1), IntPtr.Zero);
    }

    // ── State ────────────────────────────────────────────────────────────────
    private string  currentFilePath = string.Empty;
    private bool    isTextChanged   = false;
    private string  lastFindQuery   = string.Empty;
    private int     lastFindIndex   = -1;
    private bool    findMatchCase   = false;
    private bool    findHighlightAll = false;
    private FindHighlightAdorner? _findAdorner;

    // Status bar state
    private int     _zoomPercent    = 100;      // 10 – 500 %
    private LineEnding _lineEnding  = LineEnding.CRLF;
    private FileEncoding _encoding  = FileEncoding.UTF8;

    // Print / Page Setup settings
    private PaperPreset selectedPaper    = PaperPreset.Default;  // A4 por padrão
    private bool        pageLandscape    = false;
    private double      pageMarginLeft   = 25.4;   // mm
    private double      pageMarginRight  = 25.4;
    private double      pageMarginTop    = 25.4;
    private double      pageMarginBottom = 25.4;
    private string      pageHeader       = "&f";   // &f = nome do arquivo
    private string      pageFooter       = "Página &p";

    // ── Constructor ──────────────────────────────────────────────────────────
    public MainWindow()
    {
        InitializeComponent();

        // Load and apply theme before first render
        var theme = ThemeManager.Load();
        ThemeManager.Apply(theme, save: false);
        ApplyTheme(theme);

        // Subscribe to future theme changes
        ThemeManager.ThemeChanged += (_, _) => ApplyTheme(ThemeManager.Current);

        // Apply dark title bar once the HWND is created
        Loaded += (_, _) => SetTitleBarDark(ThemeManager.Current.Mode == AppThemeMode.Dark);

        // Ctrl+Scroll → zoom
        MainTextBox.PreviewMouseWheel += MainTextBox_PreviewMouseWheel;

        UpdateLineNumbers();
        UpdateStatusBar();
        ApplyLocalization();
    }

    // ── Localization ─────────────────────────────────────────────────────────
    private string L(string key) => LocalizationManager.Get(key);

    private void ApplyLocalization()
    {
        // File menu
        FileMenu.Header          = L("Menu_File");
        MenuNew.Header           = L("Menu_New");
        MenuOpen.Header          = L("Menu_Open");
        MenuSave.Header          = L("Menu_Save");
        MenuSaveAs.Header        = L("Menu_SaveAs");
        MenuPageSetup.Header     = L("Menu_PageSetup");
        MenuPrintPreview.Header  = L("Menu_PrintPreview");
        MenuPrint.Header         = L("Menu_Print");
        MenuExit.Header          = L("Menu_Exit");

        // Edit menu
        EditMenu.Header          = L("Menu_Edit");
        MenuUndo.Header          = L("Menu_Undo");
        MenuCut.Header           = L("Menu_Cut");
        MenuCopy.Header          = L("Menu_Copy");
        MenuPaste.Header         = L("Menu_Paste");
        MenuDelete.Header        = L("Menu_Delete");
        MenuFind.Header          = L("Menu_Find");
        MenuFindNext.Header      = L("Menu_FindNext");
        MenuReplace.Header       = L("Menu_Replace");
        MenuGoTo.Header          = L("Menu_GoTo");
        MenuSelectAll.Header     = L("Menu_SelectAll");
        MenuTimeDate.Header      = L("Menu_TimeDate");

        // Format menu
        FormatMenu.Header        = L("Menu_Format");
        WordWrapMenuItem.Header  = L("Menu_WordWrap");
        MenuFont.Header          = L("Menu_Font");

        // View menu
        ViewMenu.Header          = L("Menu_View");
        StatusBarMenuItem.Header = L("Menu_StatusBar");
        ThemeMenu.Header         = L("Menu_Theme");
        MenuThemeLight.Header    = L("Theme_Light");
        MenuThemeDark.Header     = L("Theme_Dark");
        MenuThemeCustomize.Header = L("Theme_Customize");

        // Update checkmarks to reflect active theme
        MenuThemeLight.IsChecked = ThemeManager.Current.Mode == AppThemeMode.Light;
        MenuThemeDark.IsChecked  = ThemeManager.Current.Mode == AppThemeMode.Dark;

        // Help menu
        HelpMenu.Header          = L("Menu_Help");
        MenuViewHelp.Header      = L("Menu_ViewHelp");
        MenuAbout.Header         = L("Menu_About");

        // Language menu
        LanguageMenu.Header      = L("Menu_Language");

        // Refresh title and status
        UpdateWindowTitle();
        UpdateStatusText();
    }

    private void LanguagePt_Click(object sender, RoutedEventArgs e)
    {
        LocalizationManager.SetLanguage(AppLanguage.Portuguese);
        ApplyLocalization();
    }

    private void LanguageEn_Click(object sender, RoutedEventArgs e)
    {
        LocalizationManager.SetLanguage(AppLanguage.English);
        ApplyLocalization();
    }

    private void LanguageEs_Click(object sender, RoutedEventArgs e)
    {
        LocalizationManager.SetLanguage(AppLanguage.Spanish);
        ApplyLocalization();
    }

    // ── Theme ─────────────────────────────────────────────────────────────────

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
    private void UpdateWindowTitle()
    {
        string fileName = string.IsNullOrEmpty(currentFilePath)
            ? L("Untitled")
            : Path.GetFileName(currentFilePath);
        Title = isTextChanged
            ? $"{fileName}* - {L("AppTitle")}"
            : $"{fileName} - {L("AppTitle")}";
    }

    // ── Status Bar ───────────────────────────────────────────────────────────

    // Base font size used to compute zoom-scaled size (synced when user changes font)
    private double _baseFontSize = 12.0;

    private void UpdateStatusBar()
    {
        // ── Ln / Col ──────────────────────────────────────────────────────────
        string text = MainTextBox.Text;
        int caretIndex = MainTextBox.CaretIndex;
        int lineNumber = 1;
        int colNumber  = 1;
        for (int i = 0; i < caretIndex && i < text.Length; i++)
        {
            if (text[i] == '\n') { lineNumber++; colNumber = 1; }
            else colNumber++;
        }
        StatusText.Text = $"{L("Status_Ln")} {lineNumber}, {L("Status_Col")} {colNumber}";

        // ── Zoom ──────────────────────────────────────────────────────────────
        StatusZoom.Text = $"{_zoomPercent}%";

        // ── Line Ending ───────────────────────────────────────────────────────
        StatusLineEnding.Text = _lineEnding switch
        {
            LineEnding.CRLF => L("Status_CRLF"),
            LineEnding.LF   => L("Status_LF"),
            LineEnding.CR   => L("Status_CR"),
            _               => "CRLF"
        };

        // ── Encoding ──────────────────────────────────────────────────────────
        StatusEncoding.Text = _encoding switch
        {
            FileEncoding.UTF8    => "UTF-8",
            FileEncoding.UTF8BOM => "UTF-8 BOM",
            FileEncoding.UTF16LE => "UTF-16 LE",
            FileEncoding.UTF16BE => "UTF-16 BE",
            FileEncoding.ANSI    => "ANSI",
            _                    => "UTF-8"
        };
    }

    // Keep old name as a wrapper so existing call-sites keep compiling
    // (will remove after all callers are updated)
    private void UpdateStatusText() => UpdateStatusBar();

    // ── Zoom ─────────────────────────────────────────────────────────────────

    private void MainTextBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        e.Handled = true;
        ApplyZoom(_zoomPercent + (e.Delta > 0 ? 10 : -10));
    }

    private void ApplyZoom(int percent)
    {
        _zoomPercent = Math.Clamp(percent, 10, 500);
        MainTextBox.FontSize = _baseFontSize * _zoomPercent / 100.0;
        LineNumbersTextBlock.FontSize = MainTextBox.FontSize;
        UpdateLineNumbers();
        UpdateStatusBar();
    }

    private void StatusZoom_Click(object sender, MouseButtonEventArgs e)
    {
        var menu = new ContextMenu();
        int[] presets = { 25, 50, 75, 100, 125, 150, 200, 400 };
        foreach (int p in presets)
        {
            int captured = p;
            var item = new MenuItem
            {
                Header    = $"{p}%",
                IsChecked = (_zoomPercent == p)
            };
            item.Click += (_, _) => ApplyZoom(captured);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var restoreItem = new MenuItem { Header = L("Status_ZoomRestore") };
        restoreItem.Click += (_, _) => ApplyZoom(100);
        menu.Items.Add(restoreItem);

        menu.PlacementTarget = (UIElement)sender;
        menu.Placement       = PlacementMode.Top;
        menu.IsOpen          = true;
    }

    // ── Line Ending ──────────────────────────────────────────────────────────

    private void StatusLineEnding_Click(object sender, MouseButtonEventArgs e)
    {
        var menu = new ContextMenu();

        void AddLE(string header, LineEnding le)
        {
            var item = new MenuItem { Header = header, IsChecked = (_lineEnding == le) };
            item.Click += (_, _) =>
            {
                if (_lineEnding == le) return;
                // Convert existing text to the new line ending
                string raw = MainTextBox.Text;
                // Normalise to LF first, then to target
                raw = raw.Replace("\r\n", "\n").Replace("\r", "\n");
                raw = le switch
                {
                    LineEnding.CRLF => raw.Replace("\n", "\r\n"),
                    LineEnding.CR   => raw.Replace("\n", "\r"),
                    _               => raw   // LF — already normalised
                };
                int caret = MainTextBox.CaretIndex;
                MainTextBox.Text = raw;
                MainTextBox.CaretIndex = Math.Min(caret, raw.Length);
                _lineEnding = le;
                UpdateStatusBar();
            };
            menu.Items.Add(item);
        }

        AddLE(L("Status_CRLF"), LineEnding.CRLF);
        AddLE(L("Status_LF"),   LineEnding.LF);
        AddLE(L("Status_CR"),   LineEnding.CR);

        menu.PlacementTarget = (UIElement)sender;
        menu.Placement       = PlacementMode.Top;
        menu.IsOpen          = true;
    }

    // ── Encoding ─────────────────────────────────────────────────────────────

    private void StatusEncoding_Click(object sender, MouseButtonEventArgs e)
    {
        var menu = new ContextMenu();

        void AddEnc(string header, FileEncoding enc)
        {
            var item = new MenuItem { Header = header, IsChecked = (_encoding == enc) };
            item.Click += (_, _) => { _encoding = enc; UpdateStatusBar(); };
            menu.Items.Add(item);
        }

        AddEnc("UTF-8",    FileEncoding.UTF8);
        AddEnc("UTF-8 BOM", FileEncoding.UTF8BOM);
        AddEnc("UTF-16 LE", FileEncoding.UTF16LE);
        AddEnc("UTF-16 BE", FileEncoding.UTF16BE);
        AddEnc("ANSI",     FileEncoding.ANSI);

        menu.PlacementTarget = (UIElement)sender;
        menu.Placement       = PlacementMode.Top;
        menu.IsOpen          = true;
    }

    // ── Encoding/LineEnding detection helpers ─────────────────────────────────

    /// <summary>
    /// Detects encoding from BOM bytes. Returns the detected encoding and strips
    /// the BOM from <paramref name="bytes"/> if present.
    /// </summary>
    private static (FileEncoding enc, Encoding sysEnc) DetectEncoding(ref byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            bytes = bytes[3..];
            return (FileEncoding.UTF8BOM, new UTF8Encoding(false));
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            bytes = bytes[2..];
            return (FileEncoding.UTF16LE, Encoding.Unicode);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            bytes = bytes[2..];
            return (FileEncoding.UTF16BE, Encoding.BigEndianUnicode);
        }
        // Heuristic: if valid UTF-8 assume UTF-8, else ANSI
        try
        {
            new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            return (FileEncoding.UTF8, new UTF8Encoding(false));
        }
        catch
        {
            return (FileEncoding.ANSI, Encoding.Default);
        }
    }

    /// <summary>Detects dominant line ending style in a string.</summary>
    private static LineEnding DetectLineEnding(string text)
    {
        int crlf = 0, lf = 0, cr = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n') { crlf++; i++; }
                else cr++;
            }
            else if (text[i] == '\n') lf++;
        }
        if (crlf >= lf && crlf >= cr) return LineEnding.CRLF;
        if (lf >= cr) return LineEnding.LF;
        return LineEnding.CR;
    }

    /// <summary>Returns the <see cref="Encoding"/> to use when writing a file.</summary>
    private static Encoding GetSaveEncoding(FileEncoding enc) => enc switch
    {
        FileEncoding.UTF8BOM => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
        FileEncoding.UTF16LE => Encoding.Unicode,
        FileEncoding.UTF16BE => Encoding.BigEndianUnicode,
        FileEncoding.ANSI    => Encoding.Default,
        _                    => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
    };

    // ── Line Numbers ─────────────────────────────────────────────────────────
    private void UpdateLineNumbers()
    {
        string text = MainTextBox.Text;

        var lineStarts = new List<int>();
        int pos = 0;
        lineStarts.Add(0);
        while (pos < text.Length)
        {
            int nl = text.IndexOf('\n', pos);
            if (nl < 0) break;
            lineStarts.Add(nl + 1);
            pos = nl + 1;
        }

        var lineLabels = new List<string>();
        for (int i = 0; i < lineStarts.Count; i++)
        {
            int startIndex        = lineStarts[i];
            int endIndexExclusive = (i + 1 < lineStarts.Count) ? lineStarts[i + 1] : text.Length;

            int currentIdx        = startIndex;
            int visualLinesForThis = 0;
            while (currentIdx < endIndexExclusive)
            {
                int visLineIndex = MainTextBox.GetLineIndexFromCharacterIndex(currentIdx);
                int visLineLen   = MainTextBox.GetLineLength(visLineIndex);
                int remaining    = endIndexExclusive - currentIdx;
                int take         = Math.Min(visLineLen, remaining);
                if (take <= 0) break;
                currentIdx += take;
                visualLinesForThis++;
            }
            if (visualLinesForThis <= 0) visualLinesForThis = 1;

            for (int v = 0; v < visualLinesForThis; v++)
                lineLabels.Add(v == 0 ? (i + 1).ToString() : string.Empty);
        }

        var sb = new StringBuilder();
        for (int idx = 0; idx < lineLabels.Count; idx++)
        {
            if (idx > 0) sb.AppendLine();
            sb.Append(lineLabels[idx]);
        }

        LineNumbersTextBlock.Text = sb.ToString();
        LineNumbersScrollViewer.ScrollToVerticalOffset(MainTextBox.VerticalOffset);
    }

    private void MainTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!isTextChanged)
        {
            isTextChanged = true;
            UpdateWindowTitle();
        }
        UpdateStatusText();
        UpdateLineNumbers();
    }

    private void MainTextBox_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange != 0)
            LineNumbersScrollViewer.ScrollToVerticalOffset(MainTextBox.VerticalOffset);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────
    private bool PromptSaveIfDirty()
    {
        if (!isTextChanged) return true;

        string fileName = string.IsNullOrEmpty(currentFilePath)
            ? L("Untitled")
            : Path.GetFileName(currentFilePath);
        var result = ShowMsgDialog(
            string.Format(L("Msg_SaveChanges"), fileName),
            L("AppTitle"),
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Yes)
        {
            Save_Click(this, new RoutedEventArgs());
            return !isTextChanged; // if save was cancelled, stop
        }
        return result == MessageBoxResult.No;
    }

    // ── File Menu ────────────────────────────────────────────────────────────
    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (!PromptSaveIfDirty()) return;
        MainTextBox.Clear();
        currentFilePath = string.Empty;
        isTextChanged   = false;
        lastFindIndex   = -1;
        lastFindQuery   = string.Empty;
        UpdateWindowTitle();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (!PromptSaveIfDirty()) return;

        var dlg = new OpenFileDialog
        {
            Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
            Title  = L("Menu_Open").Replace("_", "").Replace(".", "")
        };

        if (dlg.ShowDialog() == true)
        {
            try
            {
                // Read raw bytes to detect BOM/encoding
                byte[] bytes = File.ReadAllBytes(dlg.FileName);
                var (detectedEnc, sysEnc) = DetectEncoding(ref bytes);
                string content = sysEnc.GetString(bytes);

                _encoding   = detectedEnc;
                _lineEnding = DetectLineEnding(content);

                // Normalise line endings to \n for the TextBox (WPF uses \n internally)
                string normalized = content.Replace("\r\n", "\n").Replace("\r", "\n");

                MainTextBox.Text = normalized;
                currentFilePath  = dlg.FileName;
                isTextChanged    = false;
                lastFindIndex    = -1;
                lastFindQuery    = string.Empty;
                UpdateWindowTitle();
                UpdateStatusBar();
            }
            catch (Exception ex)
            {
                ShowMsgDialog($"Error opening file: {ex.Message}", L("AppTitle"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(currentFilePath))
            SaveAs_Click(sender, e);
        else
            WriteFile(currentFilePath);
    }

    private void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter   = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
            Title    = L("Menu_SaveAs").Replace("_", "").Replace(".", ""),
            FileName = string.IsNullOrEmpty(currentFilePath)
                ? L("Untitled")
                : Path.GetFileNameWithoutExtension(currentFilePath)
        };

        if (dlg.ShowDialog() == true)
            WriteFile(dlg.FileName);
    }

    private void WriteFile(string path)
    {
        try
        {
            // Convert line endings from internal \n to the selected style
            string text = MainTextBox.Text;
            string output = _lineEnding switch
            {
                LineEnding.CRLF => text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n"),
                LineEnding.CR   => text.Replace("\r\n", "\n").Replace("\n", "\r"),
                _               => text.Replace("\r\n", "\n").Replace("\r", "\n")  // LF
            };

            var enc = GetSaveEncoding(_encoding);
            File.WriteAllText(path, output, enc);
            currentFilePath = path;
            isTextChanged   = false;
            UpdateWindowTitle();
        }
        catch (Exception ex)
        {
            ShowMsgDialog($"Error saving file: {ex.Message}", L("AppTitle"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    // ── Edit Menu ────────────────────────────────────────────────────────────
    private void Undo_Click(object sender, RoutedEventArgs e)      => MainTextBox.Undo();
    private void Cut_Click(object sender, RoutedEventArgs e)       => MainTextBox.Cut();
    private void Copy_Click(object sender, RoutedEventArgs e)      => MainTextBox.Copy();
    private void Paste_Click(object sender, RoutedEventArgs e)     => MainTextBox.Paste();
    private void Delete_Click(object sender, RoutedEventArgs e)    => MainTextBox.SelectedText = string.Empty;
    private void SelectAll_Click(object sender, RoutedEventArgs e) => MainTextBox.SelectAll();

    private void Find_Click(object sender, RoutedEventArgs e)    => ShowFindDialog();
    private void Replace_Click(object sender, RoutedEventArgs e) => ShowReplaceDialog();
    private void FindNext_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(lastFindQuery))
            DoFindNext(lastFindQuery, findMatchCase);
        else
            ShowFindDialog();
    }

    private void GoTo_Click(object sender, RoutedEventArgs e)    => ShowGoToDialog();
    private void TimeDate_Click(object sender, RoutedEventArgs e)
    {
        string insert = DateTime.Now.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture);
        int caret = MainTextBox.CaretIndex;
        MainTextBox.Text = MainTextBox.Text.Insert(caret, insert);
        MainTextBox.CaretIndex = caret + insert.Length;
    }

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

    // ── View Menu ────────────────────────────────────────────────────────────
    private void StatusBar_Click(object sender, RoutedEventArgs e)
        => StatusBar.Visibility = StatusBarMenuItem.IsChecked ? Visibility.Visible : Visibility.Collapsed;

    // ── Help Menu ────────────────────────────────────────────────────────────
    private void ViewHelp_Click(object sender, RoutedEventArgs e)
        => ShowMsgDialog(L("Msg_Help"), L("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Information);

    private void About_Click(object sender, RoutedEventArgs e)
        => ShowMsgDialog(L("Msg_About"), L("Menu_About").Replace("_", ""),
               MessageBoxButton.OK, MessageBoxImage.Information);

    // ── OnClosing ────────────────────────────────────────────────────────────
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!PromptSaveIfDirty())
            e.Cancel = true;
        base.OnClosing(e);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // DIALOGS
    // ═══════════════════════════════════════════════════════════════════════

    // ── Find Dialog ──────────────────────────────────────────────────────────
    private void ShowFindDialog()
    {
        var dlg = new Window
        {
            Title  = L("Find_Title"),
            Width  = 430, Height = 175,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = this,
            ResizeMode  = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(dlg);

        // ── Root: left area | right column (buttons) ─────────────────────────
        var root = new Grid { Margin = new Thickness(10, 10, 10, 10) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // ── Left: label+input row, then checkboxes ────────────────────────────
        var leftGrid = new Grid();
        leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(leftGrid, 0);
        root.Children.Add(leftGrid);

        // Row 0: Localizar label + textbox
        var lbl = new TextBlock { Text = L("Find_Label"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetRow(lbl, 0); Grid.SetColumn(lbl, 0); leftGrid.Children.Add(lbl);
        var findBox = new TextBox { Text = lastFindQuery };
        Grid.SetRow(findBox, 0); Grid.SetColumn(findBox, 1); leftGrid.Children.Add(findBox);

        // Row 2–4: checkboxes
        var cbMatchCase    = new CheckBox { Content = L("Find_MatchCase"),    IsChecked = findMatchCase,    Margin = new Thickness(0, 0, 0, 4) };
        var cbWrapAround   = new CheckBox { Content = L("Find_WrapAround"),   Margin = new Thickness(0, 0, 0, 4) };
        var cbHighlightAll = new CheckBox { Content = L("Find_HighlightAll"), IsChecked = findHighlightAll };
        Grid.SetRow(cbMatchCase,    2); Grid.SetColumnSpan(cbMatchCase,    2); leftGrid.Children.Add(cbMatchCase);
        Grid.SetRow(cbWrapAround,   3); Grid.SetColumnSpan(cbWrapAround,   2); leftGrid.Children.Add(cbWrapAround);
        Grid.SetRow(cbHighlightAll, 4); Grid.SetColumnSpan(cbHighlightAll, 2); leftGrid.Children.Add(cbHighlightAll);

        // ── Right: buttons ────────────────────────────────────────────────────
        var btnStack = new StackPanel { Orientation = Orientation.Vertical };
        Grid.SetColumn(btnStack, 2);
        root.Children.Add(btnStack);

        var btnPad = new Thickness(6, 3, 6, 3);
        var btnNext  = new Button { Content = L("Find_Next"),  Padding = btnPad, MinWidth = 110, Margin = new Thickness(0, 0, 0, 4) };
        var btnClose = new Button { Content = L("Find_Close"), Padding = btnPad, MinWidth = 110 };
        btnStack.Children.Add(btnNext);
        btnStack.Children.Add(btnClose);

        // count label (below the checkboxes, spans full width)
        var countLabel = new TextBlock
        {
            Foreground = Brushes.Gray,
            FontSize   = 11,
            Margin     = new Thickness(0, 6, 0, 0),
            Visibility = Visibility.Collapsed
        };
        Grid.SetRow(countLabel, 4); Grid.SetColumn(countLabel, 0); Grid.SetColumnSpan(countLabel, 3);
        // Add a 5th row for it
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(countLabel, 5); leftGrid.Children.Add(countLabel);

        dlg.Content = root;

        // ── local helper: refresh adorner + count label ───────────────────
        void RefreshHighlights()
        {
            string q       = findBox.Text;
            bool   mc      = cbMatchCase.IsChecked == true;
            bool   hlAll   = cbHighlightAll.IsChecked == true;
            findHighlightAll = hlAll;

            if (hlAll && !string.IsNullOrEmpty(q))
            {
                var matches = FindAllMatches(q, mc);
                int cur = matches.FindIndex(m => m.start == lastFindIndex);
                RefreshHighlightAdorner(q, mc, cur);
                countLabel.Text       = string.Format(L("Find_Count"), matches.Count);
                countLabel.Visibility = Visibility.Visible;
            }
            else
            {
                RefreshHighlightAdorner("", mc, -1); // clears adorner
                countLabel.Visibility = Visibility.Collapsed;
            }
        }

        // Re-draw whenever user types or toggles checkboxes
        findBox.TextChanged          += (_, _) => RefreshHighlights();
        cbMatchCase.Checked          += (_, _) => RefreshHighlights();
        cbMatchCase.Unchecked        += (_, _) => RefreshHighlights();
        cbHighlightAll.Checked       += (_, _) => RefreshHighlights();
        cbHighlightAll.Unchecked     += (_, _) => RefreshHighlights();

        // Also refresh adorner when the editor text changes (e.g. typing while dialog is open)
        TextChangedEventHandler onEditorChanged = (_, _) => RefreshHighlights();
        MainTextBox.TextChanged += onEditorChanged;

        // Seed initial state
        RefreshHighlights();

        btnNext.Click += (s, e) =>
        {
            string q = findBox.Text;
            if (string.IsNullOrEmpty(q)) return;
            lastFindQuery    = q;
            findMatchCase    = cbMatchCase.IsChecked == true;
            findHighlightAll = cbHighlightAll.IsChecked == true;
            DoFindNext(q, findMatchCase);
            RefreshHighlights(); // update current-match highlight
        };

        btnClose.Click += (s, e) => dlg.Close();

        dlg.Closed += (_, _) =>
        {
            MainTextBox.TextChanged -= onEditorChanged;
            // If highlight-all is off, clear adorner on close;
            // if on, leave it active so the user can still see all matches.
            if (!findHighlightAll)
                RefreshHighlightAdorner("", false, -1);
        };

        dlg.ShowDialog();
    }

    private void DoFindNext(string query, bool matchCase)
    {
        string text = MainTextBox.Text;
        var comp = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        int start = (lastFindIndex >= 0) ? lastFindIndex + query.Length : 0;
        if (start >= text.Length) start = 0;

        int idx = text.IndexOf(query, start, comp);
        if (idx < 0 && start > 0)
            idx = text.IndexOf(query, 0, comp); // wrap around

        if (idx >= 0)
        {
            MainTextBox.Focus();
            MainTextBox.Select(idx, query.Length);
            MainTextBox.ScrollToLine(MainTextBox.GetLineIndexFromCharacterIndex(idx));
            lastFindIndex = idx;

            // Update adorner current-match without full recompute
            if (_findAdorner != null)
            {
                var matches = FindAllMatches(query, matchCase);
                int cur = matches.FindIndex(m => m.start == idx);
                _findAdorner.SetCurrentMatch(cur);
            }
        }
        else
        {
            ShowMsgDialog(
                string.Format(L("Find_NotFound"), query),
                L("Find_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
            lastFindIndex = -1;
        }
    }

    // ── Replace Dialog ────────────────────────────────────────────────────────
    private void ShowReplaceDialog()
    {
        var dlg = new Window
        {
            Title  = L("Replace_Title"),
            Width  = 430, Height = 215,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = this,
            ResizeMode  = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(dlg);

        // ── Root: left area (labels+inputs+checkboxes) | right column (buttons)
        var root = new Grid { Margin = new Thickness(10, 10, 10, 10) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // left
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });                    // gap
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });                      // buttons

        // ── Left: inner grid with label col + input col ───────────────────────
        var leftGrid = new Grid();
        leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(leftGrid, 0);
        root.Children.Add(leftGrid);

        // Row 0: Localizar
        var lbl0 = new TextBlock { Text = L("Replace_Find"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetRow(lbl0, 0); Grid.SetColumn(lbl0, 0); leftGrid.Children.Add(lbl0);
        var findBox = new TextBox { Text = lastFindQuery };
        Grid.SetRow(findBox, 0); Grid.SetColumn(findBox, 1); leftGrid.Children.Add(findBox);

        // Row 2: Substituir por
        var lbl1 = new TextBlock { Text = L("Replace_With"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetRow(lbl1, 2); Grid.SetColumn(lbl1, 0); leftGrid.Children.Add(lbl1);
        var replaceBox = new TextBox();
        Grid.SetRow(replaceBox, 2); Grid.SetColumn(replaceBox, 1); leftGrid.Children.Add(replaceBox);

        // Row 4–5: checkboxes
        var cbMatchCase = new CheckBox { Content = L("Find_MatchCase"), IsChecked = findMatchCase, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(cbMatchCase, 4); Grid.SetColumnSpan(cbMatchCase, 2); leftGrid.Children.Add(cbMatchCase);

        var cbWrapAround = new CheckBox { Content = L("Find_WrapAround"), Margin = new Thickness(0, 0, 0, 0) };
        Grid.SetRow(cbWrapAround, 5); Grid.SetColumnSpan(cbWrapAround, 2); leftGrid.Children.Add(cbWrapAround);

        // ── Right: vertical stack of buttons ─────────────────────────────────
        var btnStack = new StackPanel { Orientation = Orientation.Vertical };
        Grid.SetColumn(btnStack, 2);
        root.Children.Add(btnStack);

        var btnW  = new Thickness(0, 0, 0, 4);
        var btnPad = new Thickness(6, 3, 6, 3);
        var btnFind       = new Button { Content = L("Replace_Next"),       Padding = btnPad, Margin = btnW, MinWidth = 110 };
        var btnReplace    = new Button { Content = L("Replace_Replace"),    Padding = btnPad, Margin = btnW, MinWidth = 110 };
        var btnReplaceAll = new Button { Content = L("Replace_ReplaceAll"), Padding = btnPad, Margin = btnW, MinWidth = 110 };
        var btnClose      = new Button { Content = L("Replace_Close"),      Padding = btnPad, Margin = new Thickness(0), MinWidth = 110 };
        btnStack.Children.Add(btnFind);
        btnStack.Children.Add(btnReplace);
        btnStack.Children.Add(btnReplaceAll);
        btnStack.Children.Add(btnClose);

        dlg.Content = root;

        btnFind.Click += (s, e) =>
        {
            string q = findBox.Text;
            if (string.IsNullOrEmpty(q)) return;
            lastFindQuery = q;
            findMatchCase = cbMatchCase.IsChecked == true;
            DoFindNext(q, findMatchCase);
        };
        btnReplace.Click += (s, e) =>
        {
            string find = findBox.Text;
            string repl = replaceBox.Text;
            if (string.IsNullOrEmpty(find)) return;
            findMatchCase = cbMatchCase.IsChecked == true;
            DoReplaceNext(find, repl, findMatchCase);
        };
        btnReplaceAll.Click += (s, e) =>
        {
            string find = findBox.Text;
            string repl = replaceBox.Text;
            if (string.IsNullOrEmpty(find)) return;
            findMatchCase = cbMatchCase.IsChecked == true;
            DoReplaceAll(find, repl, findMatchCase);
        };
        btnClose.Click += (s, e) => dlg.Close();
        dlg.ShowDialog();
    }

    private void DoReplaceNext(string find, string replace, bool matchCase)
    {
        string text = MainTextBox.Text;
        var comp = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        int start = (lastFindIndex >= 0) ? lastFindIndex + find.Length : 0;
        if (start >= text.Length) start = 0;

        int idx = text.IndexOf(find, start, comp);
        if (idx < 0 && start > 0)
            idx = text.IndexOf(find, 0, comp);

        if (idx >= 0)
        {
            MainTextBox.Text   = text.Remove(idx, find.Length).Insert(idx, replace);
            MainTextBox.Focus();
            MainTextBox.Select(idx, replace.Length);
            lastFindIndex = idx;
        }
        else
        {
            ShowMsgDialog(
                string.Format(L("Replace_NoMatches"), find),
                L("Replace_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
            lastFindIndex = -1;
        }
    }

    private void DoReplaceAll(string find, string replace, bool matchCase)
    {
        var comp    = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        string text = MainTextBox.Text;
        int count   = 0;
        int start   = 0;
        var sb      = new StringBuilder();
        while (true)
        {
            int idx = text.IndexOf(find, start, comp);
            if (idx < 0) { sb.Append(text, start, text.Length - start); break; }
            sb.Append(text, start, idx - start);
            sb.Append(replace);
            count++;
            start = idx + find.Length;
        }
        if (count > 0)
        {
            MainTextBox.Text = sb.ToString();
            lastFindIndex    = -1;
            ShowMsgDialog(
                string.Format(L("Replace_AllDone"), count),
                L("Replace_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            ShowMsgDialog(
                string.Format(L("Replace_NoMatches"), find),
                L("Replace_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // ── Go To Dialog ──────────────────────────────────────────────────────────
    private void ShowGoToDialog()
    {
        var dlg = new Window
        {
            Title = L("GoTo_Title"),
            Width = 260, Height = 120,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(dlg);

        // Layout: outer Grid 2 rows (label+input | buttons)
        var outer = new Grid { Margin = new Thickness(10, 10, 10, 10) };
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) }); // spacer
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Row 0: label + textbox horizontal (like Notepad)
        var inputRow = new StackPanel { Orientation = Orientation.Horizontal };
        inputRow.Children.Add(new TextBlock
        {
            Text              = L("GoTo_Label"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin            = new Thickness(0, 0, 8, 0)
        });
        var lineBox = new TextBox { Width = 120 };
        inputRow.Children.Add(lineBox);
        Grid.SetRow(inputRow, 0);
        outer.Children.Add(inputRow);

        // Row 2: buttons right-aligned
        var btnPanel  = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnOk     = new Button { Content = L("GoTo_OK"),     Width = 75, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(0, 3, 0, 3) };
        var btnCancel = new Button { Content = L("GoTo_Cancel"), Width = 75, Padding = new Thickness(0, 3, 0, 3) };
        btnPanel.Children.Add(btnOk);
        btnPanel.Children.Add(btnCancel);
        Grid.SetRow(btnPanel, 2);
        outer.Children.Add(btnPanel);

        dlg.Content = outer;

        btnOk.Click += (s, e) =>
        {
            if (!int.TryParse(lineBox.Text, out int lineNum) || lineNum < 1)
            {
                ShowMsgDialog(L("GoTo_Invalid"), L("GoTo_Title"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            string text = MainTextBox.Text;
            string[] lines = text.Split('\n');
            if (lineNum > lines.Length) lineNum = lines.Length;

            int charIndex = 0;
            for (int i = 0; i < lineNum - 1; i++)
                charIndex += lines[i].Length + 1; // +1 for '\n'

            MainTextBox.Focus();
            MainTextBox.CaretIndex = charIndex;
            MainTextBox.ScrollToLine(lineNum - 1);
            dlg.Close();
        };
        btnCancel.Click += (s, e) => dlg.Close();
        dlg.ShowDialog();
    }

    // ── Font Dialog ───────────────────────────────────────────────────────────
    private void ShowFontDialog()
    {
        var dlg = new Window
        {
            Title  = L("Font_Title"),
            Width  = 450, Height = 380,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = this,
            ResizeMode  = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(dlg);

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
            var lbl = new TextBlock { Text = L(labelKey), Margin = new Thickness(0, 0, 0, 2) };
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
            L("Font_StyleRegular"),
            L("Font_StyleItalic"),
            L("Font_StyleBold"),
            L("Font_StyleBoldItalic")
        };
        string currentStyleName = (MainTextBox.FontStyle == FontStyles.Italic && MainTextBox.FontWeight == FontWeights.Bold)
            ? L("Font_StyleBoldItalic")
            : MainTextBox.FontWeight == FontWeights.Bold ? L("Font_StyleBold")
            : MainTextBox.FontStyle == FontStyles.Italic ? L("Font_StyleItalic")
            : L("Font_StyleRegular");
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
        var sampleGroupLabel = new TextBlock { Text = L("Font_SampleLabel"), Margin = new Thickness(0, 0, 0, 2) };
        var sampleText = new TextBlock
        {
            Text              = L("Font_SampleText"),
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
        scriptStack.Children.Add(new TextBlock { Text = L("Font_Script"), Margin = new Thickness(0, 0, 0, 2) });
        var scriptCombo = new ComboBox();
        scriptCombo.Items.Add(L("Font_ScriptWestern"));
        scriptCombo.SelectedIndex = 0;
        ThemeComboBoxDropDown(scriptCombo);
        scriptStack.Children.Add(scriptCombo);
        Grid.SetColumn(scriptStack, 2);
        midGrid.Children.Add(scriptStack);

        // ── Row 4: OK / Cancel ────────────────────────────────────────────────
        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnOk     = new Button { Content = L("Font_OK"),     Width = 75, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(0, 3, 0, 3) };
        var btnCancel = new Button { Content = L("Font_Cancel"), Width = 75, Padding = new Thickness(0, 3, 0, 3) };
        btnPanel.Children.Add(btnOk);
        btnPanel.Children.Add(btnCancel);
        Grid.SetRow(btnPanel, 4);
        outer.Children.Add(btnPanel);

        dlg.Content = outer;

        // ── Live preview sync ─────────────────────────────────────────────────
        void SyncPreview()
        {
            string famName = fontTextBox.Text;
            var fam = Fonts.SystemFontFamilies.FirstOrDefault(f =>
                string.Equals(f.Source, famName, StringComparison.OrdinalIgnoreCase))
                ?? sampleText.FontFamily;

            double sz = double.TryParse(sizeTextBox.Text, out double ps) && ps > 0 ? ps : sampleText.FontSize;

            string styleName = styleTextBox.Text;
            var fs  = styleName == L("Font_StyleItalic") || styleName == L("Font_StyleBoldItalic")
                      ? FontStyles.Italic : FontStyles.Normal;
            var fw  = styleName == L("Font_StyleBold") || styleName == L("Font_StyleBoldItalic")
                      ? FontWeights.Bold : FontWeights.Normal;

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
            string famName = fontTextBox.Text;
            var fam = Fonts.SystemFontFamilies.FirstOrDefault(f =>
                string.Equals(f.Source, famName, StringComparison.OrdinalIgnoreCase));
            if (fam != null) MainTextBox.FontFamily = fam;

            if (double.TryParse(sizeTextBox.Text, out double sz) && sz > 0)
            {
                _baseFontSize        = sz;
                _zoomPercent         = 100;
                MainTextBox.FontSize = sz;
            }

            string styleName = styleTextBox.Text;
            MainTextBox.FontStyle  = styleName == L("Font_StyleItalic") || styleName == L("Font_StyleBoldItalic")
                                     ? FontStyles.Italic : FontStyles.Normal;
            MainTextBox.FontWeight = styleName == L("Font_StyleBold") || styleName == L("Font_StyleBoldItalic")
                                     ? FontWeights.Bold : FontWeights.Normal;

            LineNumbersTextBlock.FontFamily = MainTextBox.FontFamily;
            LineNumbersTextBlock.FontSize   = MainTextBox.FontSize;
            UpdateLineNumbers();
            UpdateStatusBar();
            dlg.Close();
        };
        btnCancel.Click += (s, e) => dlg.Close();
        dlg.ShowDialog();
    }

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

    // ── Print ─────────────────────────────────────────────────────────────────
    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var pd = new PrintDialog();
        if (pd.ShowDialog() != true) return;

        var paginator = BuildPaginator(pd.PrintableAreaWidth, pd.PrintableAreaHeight);
        pd.PrintDocument(paginator, Title);
    }

    // ── Print Preview ─────────────────────────────────────────────────────────
    private void PrintPreview_Click(object sender, RoutedEventArgs e)
    {
        var theme = ThemeManager.Current;
        bool isDark = theme.Mode == AppThemeMode.Dark;

        // ── Colour palette (same logic as ApplyDialogTheme) ──────────────────
        var winBg    = theme.BrWindowBg;
        var winFg    = theme.BrMenuFg;
        var menuBg   = theme.BrMenuBg;
        var menuFg   = theme.BrMenuFg;
        var bgColor  = theme.MenuBackground;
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

        // Slightly darker toolbar background
        var toolbarBgColor = isLight
            ? Color.FromRgb(0xE8, 0xE8, 0xE8)
            : Color.FromArgb(255,
                (byte)Math.Max(0, bgColor.R - 10),
                (byte)Math.Max(0, bgColor.G - 10),
                (byte)Math.Max(0, bgColor.B - 10));
        var toolbarBg = new SolidColorBrush(toolbarBgColor);

        // Canvas area background (dark surround behind pages)
        var canvasBgColor = isLight
            ? Color.FromRgb(0xA0, 0xA0, 0xA0)
            : Color.FromArgb(255,
                (byte)Math.Max(0, bgColor.R - 30),
                (byte)Math.Max(0, bgColor.G - 30),
                (byte)Math.Max(0, bgColor.B - 30));
        var canvasBg = new SolidColorBrush(canvasBgColor);

        // ── Page geometry ─────────────────────────────────────────────────────
        double pageW = pageLandscape ? selectedPaper.HeightPx : selectedPaper.WidthPx;
        double pageH = pageLandscape ? selectedPaper.WidthPx  : selectedPaper.HeightPx;

        double mLeft   = pageMarginLeft   / 25.4 * 96;
        double mRight  = pageMarginRight  / 25.4 * 96;
        double mTop    = pageMarginTop    / 25.4 * 96;
        double mBottom = pageMarginBottom / 25.4 * 96;

        double printW = pageW - mLeft - mRight;
        double printH = pageH - mTop  - mBottom;

        string text = MainTextBox.Text;
        string[] logicalLines = text.Split('\n');
        var typeface = new Typeface(MainTextBox.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        double fontSize = MainTextBox.FontSize;
        double lineH = fontSize * 1.4;

        // Build all visual lines (word-wrapped)
        var allLines = new List<string>();
        foreach (var line in logicalLines)
        {
            if (MeasureString(line, typeface, fontSize) <= printW)
            {
                allLines.Add(line);
            }
            else
            {
                var words = line.Split(' ');
                var current = new StringBuilder();
                foreach (var word in words)
                {
                    string candidate = current.Length == 0 ? word : current + " " + word;
                    if (MeasureString(candidate, typeface, fontSize) <= printW)
                    {
                        current.Clear();
                        current.Append(candidate);
                    }
                    else
                    {
                        if (current.Length > 0) { allLines.Add(current.ToString()); current.Clear(); }
                        current.Append(word);
                    }
                }
                allLines.Add(current.ToString());
            }
        }

        int linesPerPage = Math.Max(1, (int)(printH / lineH));
        int pageCount    = Math.Max(1, (int)Math.Ceiling((double)allLines.Count / linesPerPage));

        // ── Build page visuals (Border = white paper shadow) ─────────────────
        // zoom is a scale factor applied to each page visual
        double zoom = 1.0;
        const double PAGE_MARGIN = 16; // spacing between pages in the scroll area

        // Helper: build all page Border visuals at a given zoom
        Border[] BuildPageVisuals(double z)
        {
            var pages = new Border[pageCount];
            for (int p = 0; p < pageCount; p++)
            {
                // White paper
                var paper = new Border
                {
                    Width           = pageW * z,
                    Height          = pageH * z,
                    Background      = Brushes.White,
                    BorderBrush     = new SolidColorBrush(Color.FromRgb(0x80, 0x80, 0x80)),
                    BorderThickness = new Thickness(1),
                    Effect          = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color     = Colors.Black,
                        Opacity   = 0.4,
                        BlurRadius = 6,
                        ShadowDepth = 3
                    }
                };

                // Canvas for content, scaled
                var cv = new Canvas
                {
                    Width  = printW * z,
                    Height = printH * z,
                };
                Canvas.SetLeft(cv, mLeft * z);
                Canvas.SetTop(cv,  mTop  * z);

                int lineStart = p * linesPerPage;
                int lineEnd   = Math.Min(lineStart + linesPerPage, allLines.Count);
                double y = 0;
                for (int li = lineStart; li < lineEnd; li++)
                {
                    var tb = new TextBlock
                    {
                        Text       = allLines[li],
                        FontFamily = MainTextBox.FontFamily,
                        FontSize   = fontSize * z,
                        Foreground = Brushes.Black
                    };
                    Canvas.SetLeft(tb, 0);
                    Canvas.SetTop(tb, y);
                    cv.Children.Add(tb);
                    y += lineH * z;
                }

                // Header
                string headerText = ExpandHeaderFooter(pageHeader, p + 1, pageCount);
                if (!string.IsNullOrEmpty(headerText))
                {
                    var htb = new TextBlock
                    {
                        Text       = headerText,
                        FontFamily = MainTextBox.FontFamily,
                        FontSize   = fontSize * 0.85 * z,
                        Foreground = Brushes.Gray
                    };
                    Canvas.SetLeft(htb, mLeft * z);
                    Canvas.SetTop(htb,  mTop  * 0.4 * z);
                    var paperCanvas = new Canvas { Width = pageW * z, Height = pageH * z };
                    paperCanvas.Children.Add(htb);
                    paperCanvas.Children.Add(cv);

                    // Footer
                    string footerText = ExpandHeaderFooter(pageFooter, p + 1, pageCount);
                    if (!string.IsNullOrEmpty(footerText))
                    {
                        var ftb = new TextBlock
                        {
                            Text       = footerText,
                            FontFamily = MainTextBox.FontFamily,
                            FontSize   = fontSize * 0.85 * z,
                            Foreground = Brushes.Gray
                        };
                        Canvas.SetLeft(ftb, mLeft * z);
                        Canvas.SetTop(ftb,  (mTop + printH + mBottom * 0.4) * z);
                        paperCanvas.Children.Add(ftb);
                    }

                    paper.Child = paperCanvas;
                }
                else
                {
                    // Footer only (no header)
                    var paperCanvas = new Canvas { Width = pageW * z, Height = pageH * z };
                    paperCanvas.Children.Add(cv);

                    string footerText = ExpandHeaderFooter(pageFooter, p + 1, pageCount);
                    if (!string.IsNullOrEmpty(footerText))
                    {
                        var ftb = new TextBlock
                        {
                            Text       = footerText,
                            FontFamily = MainTextBox.FontFamily,
                            FontSize   = fontSize * 0.85 * z,
                            Foreground = Brushes.Gray
                        };
                        Canvas.SetLeft(ftb, mLeft * z);
                        Canvas.SetTop(ftb,  (mTop + printH + mBottom * 0.4) * z);
                        paperCanvas.Children.Add(ftb);
                    }

                    paper.Child = paperCanvas;
                }

                pages[p] = paper;
            }
            return pages;
        }

        // ── Window ────────────────────────────────────────────────────────────
        var previewWin = new Window
        {
            Title  = L("Menu_PrintPreview"),
            Width  = 780, Height = 700,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = this,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(previewWin);

        // ── Root layout: toolbar row + content ────────────────────────────────
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // toolbar
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // content
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // statusbar

        // ── Toolbar ───────────────────────────────────────────────────────────
        var toolbarBorder = new Border
        {
            Background      = toolbarBg,
            BorderBrush     = borderBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding         = new Thickness(4, 3, 4, 3)
        };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal };
        toolbarBorder.Child = toolbar;
        Grid.SetRow(toolbarBorder, 0);
        root.Children.Add(toolbarBorder);

        // Helper: create a small toolbar button
        Button MakeToolBtn(string label, string tooltip)
        {
            var btn = new Button
            {
                Content = label,
                ToolTip = tooltip,
                Margin  = new Thickness(2, 0, 2, 0),
                Padding = new Thickness(8, 3, 8, 3),
                MinWidth = 30
            };
            // Apply theme colours manually (toolbar buttons share menuBg palette)
            var btnTemplate = BuildDialogButtonTemplate(menuBg, menuFg, hlBrush, borderBrush);
            btn.Background       = menuBg;
            btn.Foreground       = menuFg;
            btn.BorderBrush      = borderBrush;
            btn.BorderThickness  = new Thickness(1);
            btn.Template         = btnTemplate;
            return btn;
        }

        var btnPrint  = MakeToolBtn(L("PrintPreview_Print"), L("Menu_Print").Replace("_",""));
        var btnZoomIn = MakeToolBtn("+",  "Zoom in");
        var btnZoomOut= MakeToolBtn("−",  "Zoom out");
        var btnFit    = MakeToolBtn("⊡",  "Fit page");

        // Separator
        var sep = new Border
        {
            Width = 1, Background = borderBrush,
            Margin = new Thickness(4, 2, 4, 2)
        };

        // Page indicator label
        var pageLabel = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin  = new Thickness(8, 0, 4, 0),
            Foreground = menuFg
        };
        void UpdatePageLabel() =>
            pageLabel.Text = pageCount == 1
                ? $"1 / 1"
                : $"1–{pageCount} / {pageCount}";
        UpdatePageLabel();

        toolbar.Children.Add(btnPrint);
        toolbar.Children.Add(sep);
        toolbar.Children.Add(btnZoomOut);
        toolbar.Children.Add(btnZoomIn);
        toolbar.Children.Add(btnFit);
        toolbar.Children.Add(pageLabel);

        // ── Scroll area ───────────────────────────────────────────────────────
        var scrollViewer = new ScrollViewer
        {
            Background              = canvasBg,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility   = ScrollBarVisibility.Auto,
        };
        // Style the scrollviewer scrollbars to match theme
        scrollViewer.Resources[typeof(ScrollViewer)] = new Style(typeof(ScrollViewer));

        var pagesPanel = new StackPanel
        {
            Orientation         = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin              = new Thickness(PAGE_MARGIN)
        };
        scrollViewer.Content = pagesPanel;
        Grid.SetRow(scrollViewer, 1);
        root.Children.Add(scrollViewer);

        // ── Status bar ────────────────────────────────────────────────────────
        var statusBorder = new Border
        {
            Background      = toolbarBg,
            BorderBrush     = borderBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding         = new Thickness(8, 2, 8, 2)
        };
        var statusLabel = new TextBlock { Foreground = menuFg };
        void UpdateStatus()
        {
            double pct = Math.Round(zoom * 100);
            statusLabel.Text = $"{pct}%   |   {pageCount} {(pageCount == 1 ? "página" : "páginas")}";
        }
        statusBorder.Child = statusLabel;
        Grid.SetRow(statusBorder, 2);
        root.Children.Add(statusBorder);

        // ── Populate pages ────────────────────────────────────────────────────
        void RebuildPages()
        {
            pagesPanel.Children.Clear();
            var pages = BuildPageVisuals(zoom);
            foreach (var pg in pages)
            {
                pg.Margin = new Thickness(0, 0, 0, PAGE_MARGIN);
                pagesPanel.Children.Add(pg);
            }
            UpdateStatus();
        }
        RebuildPages();

        // ── Button actions ────────────────────────────────────────────────────
        btnZoomIn.Click += (_, _) =>
        {
            zoom = Math.Min(zoom + 0.15, 3.0);
            RebuildPages();
        };
        btnZoomOut.Click += (_, _) =>
        {
            zoom = Math.Max(zoom - 0.15, 0.2);
            RebuildPages();
        };
        btnFit.Click += (_, _) =>
        {
            // Fit the page width to the scroll area viewport
            previewWin.UpdateLayout();
            double availW = scrollViewer.ViewportWidth - PAGE_MARGIN * 2 - 2;
            if (availW > 10) zoom = availW / pageW;
            zoom = Math.Max(0.1, Math.Min(zoom, 3.0));
            RebuildPages();
        };
        btnPrint.Click += (_, _) =>
        {
            var pd = new System.Windows.Controls.PrintDialog();
            if (pd.ShowDialog() == true)
            {
                double areaW = pd.PrintableAreaWidth;
                double areaH = pd.PrintableAreaHeight;
                var paginator = BuildPaginator(areaW, areaH);
                pd.PrintDocument(paginator, currentFilePath ?? L("Untitled"));
            }
        };

        previewWin.Content = root;
        previewWin.ShowDialog();
    }

    // Build a DocumentPaginator for actual printing
    private TextPaginator BuildPaginator(double areaW, double areaH)
    {
        double mLeft   = pageMarginLeft   / 25.4 * 96;
        double mRight  = pageMarginRight  / 25.4 * 96;
        double mTop    = pageMarginTop    / 25.4 * 96;
        double mBottom = pageMarginBottom / 25.4 * 96;
        double printW  = areaW - mLeft - mRight;
        double printH  = areaH - mTop  - mBottom;

        return new TextPaginator(
            MainTextBox.Text,
            MainTextBox.FontFamily,
            MainTextBox.FontSize,
            new Size(areaW, areaH),
            new Thickness(mLeft, mTop, mRight, mBottom),
            pageHeader, pageFooter);
    }

    private static double MeasureString(string text, Typeface typeface, double fontSize)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            typeface, fontSize, Brushes.Black, VisualTreeHelper.GetDpi(Application.Current.MainWindow).PixelsPerDip);
        return ft.Width;
    }

    // ── Find highlight helpers ────────────────────────────────────────────────

    /// <summary>
    /// Returns all match positions for <paramref name="query"/> in the editor text.
    /// </summary>
    private List<(int start, int length)> FindAllMatches(string query, bool matchCase)
    {
        var result = new List<(int, int)>();
        if (string.IsNullOrEmpty(query)) return result;
        var text = MainTextBox.Text;
        var comp = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        int idx = 0;
        while ((idx = text.IndexOf(query, idx, comp)) >= 0)
        {
            result.Add((idx, query.Length));
            idx += query.Length;
        }
        return result;
    }

    /// <summary>
    /// Installs (or refreshes) the highlight adorner with all occurrences of
    /// <paramref name="query"/>. Pass <paramref name="query"/> = "" to clear.
    /// </summary>
    private void RefreshHighlightAdorner(string query, bool matchCase, int currentMatchIndex)
    {
        var layer = AdornerLayer.GetAdornerLayer(MainTextBox);
        if (layer == null) return;

        if (string.IsNullOrEmpty(query) || !findHighlightAll)
        {
            // Remove adorner if present
            if (_findAdorner != null)
            {
                layer.Remove(_findAdorner);
                _findAdorner = null;
            }
            return;
        }

        // Create adorner on first use
        if (_findAdorner == null)
        {
            _findAdorner = new FindHighlightAdorner(MainTextBox);
            layer.Add(_findAdorner);
        }

        var matches = FindAllMatches(query, matchCase);
        _findAdorner.SetMatches(matches, currentMatchIndex);
    }

    /// <summary>
    /// Updates only the current-match index on the existing adorner (cheap repaint).
    /// </summary>
    private void UpdateHighlightCurrent(int currentMatchIndex)
    {
        _findAdorner?.SetCurrentMatch(currentMatchIndex);
    }

    private string ExpandHeaderFooter(string template, int page, int totalPages)
    {
        string fileName = string.IsNullOrEmpty(currentFilePath) ? L("Untitled") : Path.GetFileName(currentFilePath);
        return template
            .Replace("&f", fileName)
            .Replace("&F", fileName)
            .Replace("&p", page.ToString())
            .Replace("&P", totalPages.ToString())
            .Replace("&d", DateTime.Now.ToShortDateString())
            .Replace("&t", DateTime.Now.ToShortTimeString());
    }
}

// ── FindHighlightAdorner ──────────────────────────────────────────────────────
// Draws semi-transparent highlight rectangles over every occurrence of a search
// string directly on top of the TextBox, using GetRectFromCharacterIndex().
public class FindHighlightAdorner : Adorner
{
    private readonly TextBox _textBox;
    private List<(int start, int length)> _matches = new();

    // Colours
    private static readonly Brush OtherBrush   = new SolidColorBrush(Color.FromArgb(80,  255, 198,   0)); // amber
    private static readonly Brush CurrentBrush = new SolidColorBrush(Color.FromArgb(160,  50, 150, 255)); // blue

    static FindHighlightAdorner()
    {
        OtherBrush.Freeze();
        CurrentBrush.Freeze();
    }

    // Index into _matches that is the "current" hit (-1 = none highlighted as current)
    public int CurrentMatchIndex { get; private set; } = -1;

    public FindHighlightAdorner(TextBox textBox) : base(textBox)
    {
        _textBox = textBox;
        IsHitTestVisible = false; // adorner must never swallow mouse/keyboard events
    }

    /// <summary>Recompute the list of all matches and repaint.</summary>
    public void SetMatches(List<(int start, int length)> matches, int currentIndex)
    {
        _matches = matches;
        CurrentMatchIndex = currentIndex;
        InvalidateVisual();
    }

    /// <summary>Update only the highlighted "current" match and repaint.</summary>
    public void SetCurrentMatch(int currentIndex)
    {
        CurrentMatchIndex = currentIndex;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_matches.Count == 0) return;

        // The TextBox may have an internal scroll offset; we must account for it.
        // GetRectFromCharacterIndex already returns coords in the TextBox's own
        // coordinate space, so we just clip to the TextBox bounds.
        var clip = new Rect(0, 0, _textBox.ActualWidth, _textBox.ActualHeight);
        dc.PushClip(new RectangleGeometry(clip));

        for (int i = 0; i < _matches.Count; i++)
        {
            var (start, len) = _matches[i];
            if (len == 0) continue;

            Rect r1 = _textBox.GetRectFromCharacterIndex(start);
            Rect r2 = _textBox.GetRectFromCharacterIndex(start + len);

            // Single-line match — simple rectangle
            if (Math.Abs(r1.Top - r2.Top) < 2)
            {
                var rect = new Rect(r1.Left, r1.Top, Math.Max(r2.Left - r1.Left, 2), r1.Height);
                dc.DrawRectangle(i == CurrentMatchIndex ? CurrentBrush : OtherBrush, null, rect);
            }
            else
            {
                // Multi-line: just highlight start character position with a narrow rect
                var rect = new Rect(r1.Left, r1.Top, Math.Max(r2.Left - r1.Left + _textBox.ActualWidth, 4), r1.Height);
                dc.DrawRectangle(i == CurrentMatchIndex ? CurrentBrush : OtherBrush, null,
                    new Rect(r1.Left, r1.Top, _textBox.ActualWidth - r1.Left, r1.Height));
            }
        }

        dc.Pop();
    }
}

// ── TextPaginator ─────────────────────────────────────────────────────────────
public class TextPaginator : DocumentPaginator
{
    private readonly string       _text;
    private readonly FontFamily   _fontFamily;
    private readonly double       _fontSize;
    private readonly Size         _pageSize;
    private readonly Thickness    _margins;
    private readonly string       _header;
    private readonly string       _footer;
    private readonly List<string> _allLines;
    private readonly int          _linesPerPage;
    private readonly int          _pageCount;

    public TextPaginator(string text, FontFamily fontFamily, double fontSize,
        Size pageSize, Thickness margins, string header, string footer)
    {
        _text       = text;
        _fontFamily = fontFamily;
        _fontSize   = fontSize;
        _pageSize   = pageSize;
        _margins    = margins;
        _header     = header;
        _footer     = footer;

        double printW = pageSize.Width  - margins.Left - margins.Right;
        double printH = pageSize.Height - margins.Top  - margins.Bottom;
        double lineH  = fontSize * 1.4;
        var typeface  = new Typeface(fontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        _allLines = new List<string>();
        foreach (var line in text.Split('\n'))
        {
            double lineWidth = MeasureString(line, typeface, fontSize);
            if (lineWidth <= printW)
            {
                _allLines.Add(line);
            }
            else
            {
                var words   = line.Split(' ');
                var current = new StringBuilder();
                foreach (var word in words)
                {
                    string candidate = current.Length == 0 ? word : current + " " + word;
                    if (MeasureString(candidate, typeface, fontSize) <= printW)
                    {
                        current.Clear();
                        current.Append(candidate);
                    }
                    else
                    {
                        if (current.Length > 0) { _allLines.Add(current.ToString()); current.Clear(); }
                        current.Append(word);
                    }
                }
                _allLines.Add(current.ToString());
            }
        }

        _linesPerPage = Math.Max(1, (int)(printH / lineH));
        _pageCount    = Math.Max(1, (int)Math.Ceiling((double)_allLines.Count / _linesPerPage));
    }

    public override bool   IsPageCountValid => true;
    public override int    PageCount        => _pageCount;
    public override Size   PageSize         { get => _pageSize; set { } }
    public override IDocumentPaginatorSource Source => null!;

    public override DocumentPage GetPage(int pageNumber)
    {
        double printW = _pageSize.Width  - _margins.Left - _margins.Right;
        double lineH  = _fontSize * 1.4;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            // White background
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, _pageSize.Width, _pageSize.Height));

            var typeface = new Typeface(_fontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            double dpi   = 96;

            int lineStart = pageNumber * _linesPerPage;
            int lineEnd   = Math.Min(lineStart + _linesPerPage, _allLines.Count);
            double y      = _margins.Top;

            for (int li = lineStart; li < lineEnd; li++)
            {
                if (!string.IsNullOrEmpty(_allLines[li]))
                {
                    var ft = new FormattedText(
                        _allLines[li], CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        typeface, _fontSize, Brushes.Black, dpi);
                    dc.DrawText(ft, new Point(_margins.Left, y));
                }
                y += lineH;
            }

            // Header
            string headerText = ExpandHF(_header, pageNumber + 1, _pageCount);
            if (!string.IsNullOrEmpty(headerText))
            {
                var ft = new FormattedText(headerText, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    typeface, _fontSize * 0.85, Brushes.Gray, dpi);
                dc.DrawText(ft, new Point(_margins.Left, _margins.Top * 0.35));
            }

            // Footer
            string footerText = ExpandHF(_footer, pageNumber + 1, _pageCount);
            if (!string.IsNullOrEmpty(footerText))
            {
                var ft = new FormattedText(footerText, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    typeface, _fontSize * 0.85, Brushes.Gray, dpi);
                dc.DrawText(ft, new Point(_margins.Left, _pageSize.Height - _margins.Bottom * 0.65));
            }
        }

        return new DocumentPage(visual, _pageSize,
            new Rect(0, 0, _pageSize.Width, _pageSize.Height),
            new Rect(_margins.Left, _margins.Top, printW,
                _pageSize.Height - _margins.Top - _margins.Bottom));
    }

    private static string ExpandHF(string template, int page, int total)
    {
        return template
            .Replace("&f", "")
            .Replace("&F", "")
            .Replace("&p", page.ToString())
            .Replace("&P", total.ToString())
            .Replace("&d", DateTime.Now.ToShortDateString())
            .Replace("&t", DateTime.Now.ToShortTimeString());
    }

    private static double MeasureString(string text, Typeface typeface, double fontSize)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            typeface, fontSize, Brushes.Black, 96);
        return ft.Width;
    }
}
