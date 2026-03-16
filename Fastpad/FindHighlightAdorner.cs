using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Fastpad;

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
