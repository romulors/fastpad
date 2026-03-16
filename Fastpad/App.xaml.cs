using System.Windows;

namespace Fastpad;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Load (or detect from Windows) the theme before the first window opens.
        // MainWindow will read ThemeManager.Current in its constructor and call
        // ApplyTheme(), so we just need the value to be in place here.
        var theme = ThemeManager.Load();
        ThemeManager.Apply(theme, save: false);
    }
}

