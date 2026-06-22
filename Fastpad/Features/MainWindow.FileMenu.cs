using System;
using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace Fastpad;

public partial class MainWindow
{
    // ── Helpers ──────────────────────────────────────────────────────────────
    private bool PromptSaveIfDirty()
    {
        if (!isTextChanged) return true;

        string fileName = string.IsNullOrEmpty(currentFilePath)
            ? Localization("Untitled")
            : Path.GetFileName(currentFilePath);
        var result = ShowMsgDialog(
            string.Format(Localization("Msg_SaveChanges"), fileName),
            Localization("AppTitle"),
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
            Title  = Localization("Menu_Open").Replace("_", "").Replace(".", "")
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
                ShowMsgDialog($"Error opening file: {ex.Message}", Localization("AppTitle"),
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
            Title    = Localization("Menu_SaveAs").Replace("_", "").Replace(".", ""),
            FileName = string.IsNullOrEmpty(currentFilePath)
                ? Localization("Untitled")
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
            ShowMsgDialog($"Error saving file: {ex.Message}", Localization("AppTitle"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
