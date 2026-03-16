using System.Windows;

namespace Fastpad;

public partial class MainWindow
{
    // ── Localization ─────────────────────────────────────────────────────────
    private string L(string key) => LocalizationManager.Get(key);

    private void ApplyLocalization()
    {
        // File menu
        FileMenu.Header          = L("Menu_File");
        MenuNew.Header           = L("Menu_New");
        MenuOpen.Header          = L("Menu_Open");
        MenuSave.Header          = L("Menu_Save");
        MenuSaveAs.Header        = L("Menu_SaveAs");
        MenuPageSetup.Header     = L("Menu_PageSetup");
        MenuPrintPreview.Header  = L("Menu_PrintPreview");
        MenuPrint.Header         = L("Menu_Print");
        MenuExit.Header          = L("Menu_Exit");

        // Edit menu
        EditMenu.Header          = L("Menu_Edit");
        MenuUndo.Header          = L("Menu_Undo");
        MenuCut.Header           = L("Menu_Cut");
        MenuCopy.Header          = L("Menu_Copy");
        MenuPaste.Header         = L("Menu_Paste");
        MenuDelete.Header        = L("Menu_Delete");
        MenuFind.Header          = L("Menu_Find");
        MenuFindNext.Header      = L("Menu_FindNext");
        MenuReplace.Header       = L("Menu_Replace");
        MenuGoTo.Header          = L("Menu_GoTo");
        MenuSelectAll.Header     = L("Menu_SelectAll");
        MenuTimeDate.Header      = L("Menu_TimeDate");

        // Format menu
        FormatMenu.Header        = L("Menu_Format");
        WordWrapMenuItem.Header  = L("Menu_WordWrap");
        MenuFont.Header          = L("Menu_Font");

        // View menu
        ViewMenu.Header          = L("Menu_View");
        StatusBarMenuItem.Header = L("Menu_StatusBar");
        ThemeMenu.Header         = L("Menu_Theme");
        MenuThemeLight.Header    = L("Theme_Light");
        MenuThemeDark.Header     = L("Theme_Dark");
        MenuThemeCustomize.Header = L("Theme_Customize");

        // Update checkmarks to reflect active theme
        MenuThemeLight.IsChecked = ThemeManager.Current.Mode == AppThemeMode.Light;
        MenuThemeDark.IsChecked  = ThemeManager.Current.Mode == AppThemeMode.Dark;

        // Help menu
        HelpMenu.Header          = L("Menu_Help");
        MenuViewHelp.Header      = L("Menu_ViewHelp");
        MenuAbout.Header         = L("Menu_About");

        // Language menu
        LanguageMenu.Header      = L("Menu_Language");

        // Refresh title and status
        UpdateWindowTitle();
        UpdateStatusText();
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
