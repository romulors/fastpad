using System.Windows;

namespace Fastpad;

public partial class MainWindow
{
    // ── Dialog theming (thin wrappers) ───────────────────────────────────────

    /// <summary>
    /// Applies the current theme colours to a dialog Window.
    /// Delegates to <see cref="DialogThemeHelper.ApplyDialogTheme"/>.
    /// </summary>
    private void ApplyDialogTheme(Window dlg)
    {
        DialogThemeHelper.ApplyDialogTheme(dlg, ThemeManager.Current);
    }

    /// <summary>
    /// Themed replacement for MessageBox.Show.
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
        DialogThemeHelper.ApplyDialogTheme(dlg, theme);

        // Icon glyph
        string iconGlyph = image switch
        {
            MessageBoxImage.Warning     => "\u26A0",
            MessageBoxImage.Error       => "\u2716",
            MessageBoxImage.Information => "\u2139",
            MessageBoxImage.Question    => "?",
            _                           => string.Empty
        };

        // Outer layout
        var outerGrid = new System.Windows.Controls.Grid { Margin = new Thickness(20, 16, 20, 16) };
        outerGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
        outerGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(12) });
        outerGrid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });

        // Message row
        var msgRow = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };

        if (!string.IsNullOrEmpty(iconGlyph))
        {
            var iconTb = new System.Windows.Controls.TextBlock
            {
                Text              = iconGlyph,
                FontSize          = 22,
                VerticalAlignment = VerticalAlignment.Top,
                Margin            = new Thickness(0, 0, 12, 0),
                Foreground        = theme.BrMenuFg
            };
            msgRow.Children.Add(iconTb);
        }

        var msgTb = new System.Windows.Controls.TextBlock
        {
            Text          = message,
            TextWrapping  = TextWrapping.Wrap,
            MaxWidth      = 420,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground    = theme.BrMenuFg
        };
        msgRow.Children.Add(msgTb);

        System.Windows.Controls.Grid.SetRow(msgRow, 0);
        outerGrid.Children.Add(msgRow);

        // Button row
        var btnPanel = new System.Windows.Controls.StackPanel
        {
            Orientation         = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var result = MessageBoxResult.None;

        void AddBtn(string label, MessageBoxResult res, bool isDefault = false, bool isCancel = false)
        {
            var btn = new System.Windows.Controls.Button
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
                AddBtn(Localization("Btn_OK"), MessageBoxResult.OK, isDefault: true, isCancel: true);
                result = MessageBoxResult.OK;
                break;
            case MessageBoxButton.OKCancel:
                AddBtn(Localization("Btn_OK"),     MessageBoxResult.OK,     isDefault: true);
                AddBtn(Localization("Btn_Cancel"), MessageBoxResult.Cancel, isCancel: true);
                result = MessageBoxResult.Cancel;
                break;
            case MessageBoxButton.YesNo:
                AddBtn(Localization("Btn_Yes"), MessageBoxResult.Yes, isDefault: true);
                AddBtn(Localization("Btn_No"),  MessageBoxResult.No,  isCancel: true);
                result = MessageBoxResult.No;
                break;
            case MessageBoxButton.YesNoCancel:
                AddBtn(Localization("Btn_Yes"),    MessageBoxResult.Yes,    isDefault: true);
                AddBtn(Localization("Btn_No"),     MessageBoxResult.No);
                AddBtn(Localization("Btn_Cancel"), MessageBoxResult.Cancel, isCancel: true);
                result = MessageBoxResult.Cancel;
                break;
        }

        System.Windows.Controls.Grid.SetRow(btnPanel, 2);
        outerGrid.Children.Add(btnPanel);

        dlg.Content = outerGrid;
        dlg.ShowDialog();
        return result;
    }
}
