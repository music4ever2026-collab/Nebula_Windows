using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.ApplicationModel.Resources;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private readonly ResourceLoader _resources = new();

    public MainWindow()
    {
        InitializeComponent();

        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        RootLayout.FlowDirection = language is "ar" or "fa"
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;

        AppNavigation.SelectedItem = AppNavigation.MenuItems[0];
        SetPageTitle("PageHome");
    }

    private void AppNavigation_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            SetPageTitle("PageSettings");
            return;
        }

        if (args.SelectedItemContainer?.Tag is string page)
        {
            var resourceKey = page switch
            {
                "home" => "PageHome",
                "live" => "PageLive",
                "radio" => "PageRadio",
                "music" => "PageMusic",
                "browser" => "PageBrowser",
                _ => "PageDefault"
            };

            SetPageTitle(resourceKey);
        }
    }

    private void SetPageTitle(string resourceKey)
    {
        PageTitle.Text = _resources.GetString(resourceKey);
    }
}
