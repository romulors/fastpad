using System;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Fastpad;

public partial class MainWindow
{
    // ── Status Bar ──────────────────────────────────────────────────────────

    /// <summary>Returns the display name for a <see cref="FileEncoding"/> value.</summary>
    private static string EncodingDisplayName(FileEncoding enc) => enc switch
    {
        FileEncoding.UTF8    => "UTF-8",
        FileEncoding.UTF8BOM => "UTF-8 BOM",
        FileEncoding.UTF16LE => "UTF-16 LE",
        FileEncoding.UTF16BE => "UTF-16 BE",
        FileEncoding.ANSI    => "ANSI",
        _                    => "UTF-8"
    };

    /// <summary>Opens a <see cref="ContextMenu"/> positioned above the given element.</summary>
    private static void ShowContextMenuAbove(ContextMenu menu, UIElement target)
    {
        menu.PlacementTarget = target;
        menu.Placement       = PlacementMode.Top;
        menu.IsOpen          = true;
    }

    private void UpdateStatusBar()
    {
        // ── Ln, Col ───────────────────────────────────────────────────────────
        string text     = MainTextBox.Text;
        int caretIndex  = MainTextBox.CaretIndex;
        int lineNumber  = 1;
        int colNumber  = 1;
        for (int i = 0; i < caretIndex && i < text.Length; i++)
        {
            if (text[i] == '\n') { lineNumber++; colNumber = 1; }
            else colNumber++;
        }
        StatusText.Text = $"{Localization("Status_Ln")} {lineNumber}, {Localization("Status_Col")} {colNumber}";

        // ── Zoom ──────────────────────────────────────────────────────────────
        StatusZoom.Text = $"{_zoomPercent}%";

        // ── Line Ending ───────────────────────────────────────────────────────
        StatusLineEnding.Text = _lineEnding switch
        {
            LineEnding.CRLF => Localization("Status_CRLF"),
            LineEnding.LF   => Localization("Status_LF"),
            LineEnding.CR   => Localization("Status_CR"),
            _               => "CRLF"
        };

        // ── Encoding ──────────────────────────────────────────────────────────
        StatusEncoding.Text = EncodingDisplayName(_encoding);
    }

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
        var restoreItem = new MenuItem { Header = Localization("Status_ZoomRestore") };
        restoreItem.Click += (_, _) => ApplyZoom(100);
        menu.Items.Add(restoreItem);

        ShowContextMenuAbove(menu, (UIElement)sender);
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

        AddLE(Localization("Status_CRLF"), LineEnding.CRLF);
        AddLE(Localization("Status_LF"),   LineEnding.LF);
        AddLE(Localization("Status_CR"),   LineEnding.CR);

        ShowContextMenuAbove(menu, (UIElement)sender);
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

        AddEnc(EncodingDisplayName(FileEncoding.UTF8),    FileEncoding.UTF8);
        AddEnc(EncodingDisplayName(FileEncoding.UTF8BOM), FileEncoding.UTF8BOM);
        AddEnc(EncodingDisplayName(FileEncoding.UTF16LE), FileEncoding.UTF16LE);
        AddEnc(EncodingDisplayName(FileEncoding.UTF16BE), FileEncoding.UTF16BE);
        AddEnc(EncodingDisplayName(FileEncoding.ANSI),    FileEncoding.ANSI);

        ShowContextMenuAbove(menu, (UIElement)sender);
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
}
