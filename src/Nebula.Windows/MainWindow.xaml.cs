using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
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
            PageTitle.Text = "Einstellungen";
            return;
        }

        if (args.SelectedItemContainer?.Tag is string page)
        {
            PageTitle.Text = page switch
            {
                "home" => "Willkommen bei NEBULA",
                "live" => "Live TV",
                "radio" => "Radio",
                "music" => "Musik",
                "browser" => "Browser",
                _ => "NEBULA"
            };
        }
    }
}
