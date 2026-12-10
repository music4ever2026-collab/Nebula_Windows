using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.Windows.Globalization;
namespace Nebula.Windows;
public partial class App : Application
{
    private Window? _window;
    public App()
    {
        var savedLanguage = LanguagePreferenceStore.Load();
        if (savedLanguage is not null)
        {
            ApplicationLanguages.PrimaryLanguageOverride = savedLanguage;
            var culture = CultureInfo.GetCultureInfo(savedLanguage);
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
        InitializeComponent();
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}