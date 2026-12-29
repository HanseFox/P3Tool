using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using P3Tool.Services;

namespace P3Tool;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        GameTheme.ApplyLastGame();
        base.OnStartup(e);
    }

    static App()
    {
        // Die Sprache muss feststehen, bevor die ersten Texte entstehen.
        AppLanguage.Initialize();
        // Ohne diese Angabe schreibt WPF Zahlen in Tabellen immer in englischer Form.
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));
    }
}
