using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Fastpad;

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

    // Base font size used to compute zoom-scaled size (synced when user changes font)
    private double _baseFontSize = 12.0;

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

    private void UpdateWindowTitle()
    {
        string fileName = string.IsNullOrEmpty(currentFilePath)
            ? Localization("Untitled")
            : Path.GetFileName(currentFilePath);
        Title = isTextChanged
            ? $"{fileName}* - {Localization("AppTitle")}"
            : $"{fileName} - {Localization("AppTitle")}";
    }

    private void MainTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!isTextChanged)
        {
            isTextChanged = true;
            UpdateWindowTitle();
        }
        UpdateStatusBar();
        UpdateLineNumbers();
    }

    // ── OnClosing ────────────────────────────────────────────────────────────
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!PromptSaveIfDirty())
            e.Cancel = true;
        base.OnClosing(e);
    }

}
