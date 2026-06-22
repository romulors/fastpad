using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Fastpad;

public partial class MainWindow
{
    /// <summary>
    /// Creates a standard modal dialog window with CenterOwner placement,
    /// NoResize, SingleBorderWindow, and applies the current dialog theme.
    /// </summary>
    private Window CreateDialogWindow(string title, double width, double height)
    {
        var dlg = new Window
        {
            Title  = title,
            Width  = width, Height = height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner       = this,
            ResizeMode  = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow
        };
        ApplyDialogTheme(dlg);
        return dlg;
    }

    // ── Find Dialog ──────────────────────────────────────────────────────────
    private void ShowFindDialog()
    {
        var dlg = CreateDialogWindow(Localization("Find_Title"), 430, 175);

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
        var lbl = new TextBlock { Text = Localization("Find_Label"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetRow(lbl, 0); Grid.SetColumn(lbl, 0); leftGrid.Children.Add(lbl);
        var findBox = new TextBox { Text = lastFindQuery };
        Grid.SetRow(findBox, 0); Grid.SetColumn(findBox, 1); leftGrid.Children.Add(findBox);

        // Row 2–4: checkboxes
        var cbMatchCase    = new CheckBox { Content = Localization("Find_MatchCase"),    IsChecked = findMatchCase,    Margin = new Thickness(0, 0, 0, 4) };
        var cbWrapAround   = new CheckBox { Content = Localization("Find_WrapAround"),   Margin = new Thickness(0, 0, 0, 4) };
        var cbHighlightAll = new CheckBox { Content = Localization("Find_HighlightAll"), IsChecked = findHighlightAll };
        Grid.SetRow(cbMatchCase,    2); Grid.SetColumnSpan(cbMatchCase,    2); leftGrid.Children.Add(cbMatchCase);
        Grid.SetRow(cbWrapAround,   3); Grid.SetColumnSpan(cbWrapAround,   2); leftGrid.Children.Add(cbWrapAround);
        Grid.SetRow(cbHighlightAll, 4); Grid.SetColumnSpan(cbHighlightAll, 2); leftGrid.Children.Add(cbHighlightAll);

        // ── Right: buttons ────────────────────────────────────────────────────
        var btnStack = new StackPanel { Orientation = Orientation.Vertical };
        Grid.SetColumn(btnStack, 2);
        root.Children.Add(btnStack);

        var btnPad = new Thickness(6, 3, 6, 3);
        var btnNext  = new Button { Content = Localization("Find_Next"),  Padding = btnPad, MinWidth = 110, Margin = new Thickness(0, 0, 0, 4) };
        var btnClose = new Button { Content = Localization("Find_Close"), Padding = btnPad, MinWidth = 110 };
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
                countLabel.Text       = string.Format(Localization("Find_Count"), matches.Count);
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

    /// <summary>
    /// Searches <paramref name="text"/> for <paramref name="query"/> starting after
    /// <paramref name="lastIndex"/>, wrapping around to the beginning if not found.
    /// Returns the index of the next match, or -1 if none.
    /// </summary>
    private static int FindNextIndex(string text, string query, int lastIndex, bool matchCase)
    {
        var comp = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        int start = (lastIndex >= 0) ? lastIndex + query.Length : 0;
        if (start >= text.Length) start = 0;

        int idx = text.IndexOf(query, start, comp);
        if (idx < 0 && start > 0)
            idx = text.IndexOf(query, 0, comp); // wrap around

        return idx;
    }

    private void DoFindNext(string query, bool matchCase)
    {
        int idx = FindNextIndex(MainTextBox.Text, query, lastFindIndex, matchCase);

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
                string.Format(Localization("Find_NotFound"), query),
                Localization("Find_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
            lastFindIndex = -1;
        }
    }

    // ── Replace Dialog ────────────────────────────────────────────────────────
    private void ShowReplaceDialog()
    {
        var dlg = CreateDialogWindow(Localization("Replace_Title"), 430, 215);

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
        var lbl0 = new TextBlock { Text = Localization("Replace_Find"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetRow(lbl0, 0); Grid.SetColumn(lbl0, 0); leftGrid.Children.Add(lbl0);
        var findBox = new TextBox { Text = lastFindQuery };
        Grid.SetRow(findBox, 0); Grid.SetColumn(findBox, 1); leftGrid.Children.Add(findBox);

        // Row 2: Substituir por
        var lbl1 = new TextBlock { Text = Localization("Replace_With"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetRow(lbl1, 2); Grid.SetColumn(lbl1, 0); leftGrid.Children.Add(lbl1);
        var replaceBox = new TextBox();
        Grid.SetRow(replaceBox, 2); Grid.SetColumn(replaceBox, 1); leftGrid.Children.Add(replaceBox);

        // Row 4–5: checkboxes
        var cbMatchCase = new CheckBox { Content = Localization("Find_MatchCase"), IsChecked = findMatchCase, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(cbMatchCase, 4); Grid.SetColumnSpan(cbMatchCase, 2); leftGrid.Children.Add(cbMatchCase);

        var cbWrapAround = new CheckBox { Content = Localization("Find_WrapAround"), Margin = new Thickness(0, 0, 0, 0) };
        Grid.SetRow(cbWrapAround, 5); Grid.SetColumnSpan(cbWrapAround, 2); leftGrid.Children.Add(cbWrapAround);

        // ── Right: vertical stack of buttons ─────────────────────────────────
        var btnStack = new StackPanel { Orientation = Orientation.Vertical };
        Grid.SetColumn(btnStack, 2);
        root.Children.Add(btnStack);

        var btnW  = new Thickness(0, 0, 0, 4);
        var btnPad = new Thickness(6, 3, 6, 3);
        var btnFind       = new Button { Content = Localization("Replace_Next"),       Padding = btnPad, Margin = btnW, MinWidth = 110 };
        var btnReplace    = new Button { Content = Localization("Replace_Replace"),    Padding = btnPad, Margin = btnW, MinWidth = 110 };
        var btnReplaceAll = new Button { Content = Localization("Replace_ReplaceAll"), Padding = btnPad, Margin = btnW, MinWidth = 110 };
        var btnClose      = new Button { Content = Localization("Replace_Close"),      Padding = btnPad, Margin = new Thickness(0), MinWidth = 110 };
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
        int idx = FindNextIndex(MainTextBox.Text, find, lastFindIndex, matchCase);

        if (idx >= 0)
        {
            MainTextBox.Text = MainTextBox.Text.Remove(idx, find.Length).Insert(idx, replace);
            MainTextBox.Focus();
            MainTextBox.Select(idx, replace.Length);
            lastFindIndex = idx;
        }
        else
        {
            ShowMsgDialog(
                string.Format(Localization("Replace_NoMatches"), find),
                Localization("Replace_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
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
                string.Format(Localization("Replace_AllDone"), count),
                Localization("Replace_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            ShowMsgDialog(
                string.Format(Localization("Replace_NoMatches"), find),
                Localization("Replace_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // ── Go To Dialog ──────────────────────────────────────────────────────────
    private void ShowGoToDialog()
    {
        var dlg = CreateDialogWindow(Localization("GoTo_Title"), 260, 120);

        // Layout: outer Grid 2 rows (label+input | buttons)
        var outer = new Grid { Margin = new Thickness(10, 10, 10, 10) };
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) }); // spacer
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Row 0: label + textbox horizontal (like Notepad)
        var inputRow = new StackPanel { Orientation = Orientation.Horizontal };
        inputRow.Children.Add(new TextBlock
        {
            Text              = Localization("GoTo_Label"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin            = new Thickness(0, 0, 8, 0)
        });
        var lineBox = new TextBox { Width = 120 };
        inputRow.Children.Add(lineBox);
        Grid.SetRow(inputRow, 0);
        outer.Children.Add(inputRow);

        // Row 2: buttons right-aligned
        var btnPanel  = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnOk     = new Button { Content = Localization("GoTo_OK"),     Width = 75, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(0, 3, 0, 3) };
        var btnCancel = new Button { Content = Localization("GoTo_Cancel"), Width = 75, Padding = new Thickness(0, 3, 0, 3) };
        btnPanel.Children.Add(btnOk);
        btnPanel.Children.Add(btnCancel);
        Grid.SetRow(btnPanel, 2);
        outer.Children.Add(btnPanel);

        dlg.Content = outer;

        btnOk.Click += (s, e) =>
        {
            if (!int.TryParse(lineBox.Text, out int lineNum) || lineNum < 1)
            {
                ShowMsgDialog(Localization("GoTo_Invalid"), Localization("GoTo_Title"),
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
}
