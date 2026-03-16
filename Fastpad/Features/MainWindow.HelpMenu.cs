using System.Windows;

namespace Fastpad;

public partial class MainWindow
{
    // ── Help Menu ────────────────────────────────────────────────────────────
    private void ViewHelp_Click(object sender, RoutedEventArgs e)
        => ShowMsgDialog(L("Msg_Help"), L("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Information);

    private void About_Click(object sender, RoutedEventArgs e)
        => ShowMsgDialog(L("Msg_About"), L("Menu_About").Replace("_", ""),
               MessageBoxButton.OK, MessageBoxImage.Information);
}
