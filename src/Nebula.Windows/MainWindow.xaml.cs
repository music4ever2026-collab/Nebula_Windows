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
        AppNavigation.SelectedItem = AppNavigation.MenuItems[0];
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
        // The title is supplied by the active Windows language resource.
        // The dashboard content itself is localized through XAML x:Uid resources.
        if (FindName("PageTitle") is TextBlock title)
        {
            title.Text = _resources.GetString(resourceKey);
        }
    }
}
