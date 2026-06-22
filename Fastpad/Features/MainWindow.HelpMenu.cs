using System.Windows;

namespace Fastpad;

public partial class MainWindow
{
    // ── Help Menu ────────────────────────────────────────────────────────────
    private void ViewHelp_Click(object sender, RoutedEventArgs e)
        => ShowMsgDialog(Localization("Msg_Help"), Localization("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Information);

    private void About_Click(object sender, RoutedEventArgs e)
        => ShowMsgDialog(Localization("Msg_About"), Localization("Menu_About").Replace("_", ""),
               MessageBoxButton.OK, MessageBoxImage.Information);
}
