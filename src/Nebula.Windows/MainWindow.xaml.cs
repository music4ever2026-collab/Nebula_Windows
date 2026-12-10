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
        ShowPage("home");
    }

    private void AppNavigation_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string page)
        {
            ShowPage(page);
        }
    }

    private void ShowPage(string page)
    {
        var isSettings = page == "settings";
        HomeContent.Visibility = isSettings ? Visibility.Collapsed : Visibility.Visible;
        SettingsContent.Visibility = isSettings ? Visibility.Visible : Visibility.Collapsed;

        var resourceKey = page switch
        {
            "home" => "PageHome",
            "live" => "PageLive",
            "radio" => "PageRadio",
            "music" => "PageMusic",
            "browser" => "PageBrowser",
            "settings" => "PageSettings",
            _ => "PageDefault"
        };

        PageTitle.Text = _resources.GetString(resourceKey);
    }
}
