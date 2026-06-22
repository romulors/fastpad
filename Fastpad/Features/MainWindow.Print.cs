using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Fastpad;

public partial class MainWindow
{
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

        // ── Colour palette (derived from theme via DialogThemeHelper) ────────
        var menuBg   = theme.BrMenuBg;
        var menuFg   = theme.BrMenuFg;
        var bgColor  = theme.MenuBackground;
        bool isLight = DialogThemeHelper.IsLightColor(bgColor);

        var hlBrush     = new SolidColorBrush(DialogThemeHelper.ComputeHighlightColor(bgColor));
        var borderBrush = new SolidColorBrush(DialogThemeHelper.ComputeBorderColor(bgColor));

        // Slightly darker toolbar background
        var toolbarBg = new SolidColorBrush(isLight
            ? Color.FromRgb(0xE8, 0xE8, 0xE8)
            : Color.FromArgb(255,
                (byte)Math.Max(0, bgColor.R - 10),
                (byte)Math.Max(0, bgColor.G - 10),
                (byte)Math.Max(0, bgColor.B - 10)));

        // Canvas area background (dark surround behind pages)
        var canvasBg = new SolidColorBrush(isLight
            ? Color.FromRgb(0xA0, 0xA0, 0xA0)
            : Color.FromArgb(255,
                (byte)Math.Max(0, bgColor.R - 30),
                (byte)Math.Max(0, bgColor.G - 30),
                (byte)Math.Max(0, bgColor.B - 30)));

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

                // Header & Footer
                string headerText = ExpandHeaderFooter(pageHeader, p + 1, pageCount);
                string footerText = ExpandHeaderFooter(pageFooter, p + 1, pageCount);
                var paperCanvas = new Canvas { Width = pageW * z, Height = pageH * z };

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
                    paperCanvas.Children.Add(htb);
                }

                paperCanvas.Children.Add(cv);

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

                pages[p] = paper;
            }
            return pages;
        }

        // ── Window ────────────────────────────────────────────────────────────
        var previewWin = new Window
        {
            Title  = Localization("Menu_PrintPreview"),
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
            var btnTemplate = DialogThemeHelper.BuildDialogButtonTemplate(menuBg, menuFg, hlBrush, borderBrush);
            btn.Background       = menuBg;
            btn.Foreground       = menuFg;
            btn.BorderBrush      = borderBrush;
            btn.BorderThickness  = new Thickness(1);
            btn.Template         = btnTemplate;
            return btn;
        }

        var btnPrint  = MakeToolBtn(Localization("PrintPreview_Print"), Localization("Menu_Print").Replace("_",""));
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
                pd.PrintDocument(paginator, currentFilePath ?? Localization("Untitled"));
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

    private string ExpandHeaderFooter(string template, int page, int totalPages)
    {
        string fileName = string.IsNullOrEmpty(currentFilePath) ? Localization("Untitled") : Path.GetFileName(currentFilePath);
        return template
            .Replace("&f", fileName)
            .Replace("&F", fileName)
            .Replace("&p", page.ToString())
            .Replace("&P", totalPages.ToString())
            .Replace("&d", DateTime.Now.ToShortDateString())
            .Replace("&t", DateTime.Now.ToShortTimeString());
    }
}
