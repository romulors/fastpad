using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace Fastpad;

public partial class MainWindow
{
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

    private void MainTextBox_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange != 0)
            LineNumbersScrollViewer.ScrollToVerticalOffset(MainTextBox.VerticalOffset);
    }
}
