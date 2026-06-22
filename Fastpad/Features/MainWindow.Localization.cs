using System.Windows;

namespace Fastpad;

public partial class MainWindow
{
    // ── Localization ─────────────────────────────────────────────────────────
    private string Localization(string key) => LocalizationManager.Get(key);

    private void ApplyLocalization()
    {
        // File menu
        FileMenu.Header          = Localization("Menu_File");
        MenuNew.Header           = Localization("Menu_New");
        MenuOpen.Header          = Localization("Menu_Open");
        MenuSave.Header          = Localization("Menu_Save");
        MenuSaveAs.Header        = Localization("Menu_SaveAs");
        MenuPageSetup.Header     = Localization("Menu_PageSetup");
        MenuPrintPreview.Header  = Localization("Menu_PrintPreview");
        MenuPrint.Header         = Localization("Menu_Print");
        MenuExit.Header          = Localization("Menu_Exit");

        // Edit menu
        EditMenu.Header          = Localization("Menu_Edit");
        MenuUndo.Header          = Localization("Menu_Undo");
        MenuCut.Header           = Localization("Menu_Cut");
        MenuCopy.Header          = Localization("Menu_Copy");
        MenuPaste.Header         = Localization("Menu_Paste");
        MenuDelete.Header        = Localization("Menu_Delete");
        MenuFind.Header          = Localization("Menu_Find");
        MenuFindNext.Header      = Localization("Menu_FindNext");
        MenuReplace.Header       = Localization("Menu_Replace");
        MenuGoTo.Header          = Localization("Menu_GoTo");
        MenuSelectAll.Header     = Localization("Menu_SelectAll");
        MenuTimeDate.Header      = Localization("Menu_TimeDate");

        // Format menu
        FormatMenu.Header        = Localization("Menu_Format");
        WordWrapMenuItem.Header  = Localization("Menu_WordWrap");
        MenuFont.Header          = Localization("Menu_Font");

        // View menu
        ViewMenu.Header          = Localization("Menu_View");
        StatusBarMenuItem.Header = Localization("Menu_StatusBar");
        ThemeMenu.Header         = Localization("Menu_Theme");
        MenuThemeLight.Header    = Localization("Theme_Light");
        MenuThemeDark.Header     = Localization("Theme_Dark");
        MenuThemeCustomize.Header = Localization("Theme_Customize");

        // Update checkmarks to reflect active theme
        MenuThemeLight.IsChecked = ThemeManager.Current.Mode == AppThemeMode.Light;
        MenuThemeDark.IsChecked  = ThemeManager.Current.Mode == AppThemeMode.Dark;

        // Help menu
        HelpMenu.Header          = Localization("Menu_Help");
        MenuViewHelp.Header      = Localization("Menu_ViewHelp");
        MenuAbout.Header         = Localization("Menu_About");

        // Language menu
        LanguageMenu.Header      = Localization("Menu_Language");

        // Refresh title and status
        UpdateWindowTitle();
        UpdateStatusBar();
    }

    private void LanguagePt_Click(object sender, RoutedEventArgs e)
    {
        LocalizationManager.SetLanguage(AppLanguage.Portuguese);
        ApplyLocalization();
    }

    private void LanguageEn_Click(object sender, RoutedEventArgs e)
    {
        LocalizationManager.SetLanguage(AppLanguage.English);
        ApplyLocalization();
    }

    private void LanguageEs_Click(object sender, RoutedEventArgs e)
    {
        LocalizationManager.SetLanguage(AppLanguage.Spanish);
        ApplyLocalization();
    }
}
