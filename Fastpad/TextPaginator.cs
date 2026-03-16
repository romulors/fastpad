using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Fastpad;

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
