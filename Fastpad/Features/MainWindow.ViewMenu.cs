using System.Windows;

namespace Fastpad;

public partial class MainWindow
{
    // ── View Menu ────────────────────────────────────────────────────────────
    private void StatusBar_Click(object sender, RoutedEventArgs e)
        => StatusBar.Visibility = StatusBarMenuItem.IsChecked ? Visibility.Visible : Visibility.Collapsed;
}
