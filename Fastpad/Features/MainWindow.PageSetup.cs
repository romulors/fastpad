using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Fastpad;

public partial class MainWindow
{
    // ── Page Setup Dialog ─────────────────────────────────────────────────────
    private void PageSetup_Click(object sender, RoutedEventArgs e) => ShowPageSetupDialog();

    private void ShowPageSetupDialog()
    {
        var result = PageSetupDialog.Show(
            owner:              this,
            L:                  Localization,
            currentPaper:       selectedPaper,
            currentLandscape:   pageLandscape,
            currentMarginLeft:  pageMarginLeft,
            currentMarginRight: pageMarginRight,
            currentMarginTop:   pageMarginTop,
            currentMarginBottom:pageMarginBottom,
            currentHeader:      pageHeader,
            currentFooter:      pageFooter,
            showTokenHelp:      ShowTokenHelpDialog);

        if (result is null) return;

        selectedPaper    = result.Paper;
        pageLandscape    = result.Landscape;
        pageMarginLeft   = result.MarginLeft;
        pageMarginRight  = result.MarginRight;
        pageMarginTop    = result.MarginTop;
        pageMarginBottom = result.MarginBottom;
        pageHeader       = result.Header;
        pageFooter       = result.Footer;
    }

    // Token-help dialog (small helper, stays in partial class — uses this + Localization)
    private void ShowTokenHelpDialog()
    {
        var help = CreateDialogWindow(Localization("PageSetup_TokenHelp"), 300, 240);

        var stack = new StackPanel { Margin = new Thickness(12) };
        var tokens = new[]
        {
            ("&f", Localization("HF_Token_File_Tip")),
            ("&p", Localization("HF_Token_Page_Tip")),
            ("&P", Localization("HF_Token_Pages_Tip")),
            ("&d", Localization("HF_Token_Date_Tip")),
            ("&t", Localization("HF_Token_Time_Tip")),
            ("&&", Localization("HF_Token_Amp_Tip")),
        };
        foreach (var (tok, desc) in tokens)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            row.Children.Add(new TextBlock { Text = tok, FontFamily = new FontFamily("Consolas"), Width = 30, FontWeight = FontWeights.Bold });
            row.Children.Add(new TextBlock { Text = desc });
            stack.Children.Add(row);
        }
        var btnClose = new Button { Content = Localization("Find_Close"), Width = 75, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(0, 3, 0, 3) };
        btnClose.Click += (_, _) => help.Close();
        stack.Children.Add(btnClose);
        help.Content = stack;
        help.ShowDialog();
    }
}
