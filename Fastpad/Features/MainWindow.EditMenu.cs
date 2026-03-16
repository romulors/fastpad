using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;

namespace Fastpad;

public partial class MainWindow
{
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
}
