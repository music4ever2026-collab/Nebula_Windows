using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
namespace Nebula.Windows;

public sealed partial class MainWindow
{
    // Match the native dark Mini title bar when the platform supports it.
    // Preserve high contrast; do not query Application.Resources on startup.
    private void TryApplyMainTitleBar()
    {
        try
        {
            if(AppWindowTitleBar.IsCustomizationSupported()&&!new global::Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
            {
                var bar=AppWindow.TitleBar;var ink=global::Windows.UI.Color.FromArgb(255,8,11,18);
                var bright=global::Windows.UI.Color.FromArgb(255,105,201,255);
                bar.BackgroundColor=bar.ButtonBackgroundColor=ink;bar.ForegroundColor=bar.ButtonForegroundColor=bright;
                bar.ButtonHoverBackgroundColor=global::Windows.UI.Color.FromArgb(255,21,53,75);
                bar.ButtonHoverForegroundColor=global::Windows.UI.Color.FromArgb(255,255,255,255);
            }
        }
        catch(Exception){}
    }

    private static void ConfigureMarkedList(ListView list)
    {
        list.RequestedTheme=ElementTheme.Dark;
        list.IsMultiSelectCheckBoxEnabled=true;
        // Retain the native item template, focus and selection.
        list.ContainerContentChanging+=(_,args)=>
        {
            if(args.ItemContainer is ListViewItem container)container.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        };
    }

    private static SolidColorBrush RmcBrush(byte r,byte g,byte b)=>new(global::Windows.UI.Color.FromArgb(255,r,g,b));
    private static void StyleRmcDialog(ContentDialog dialog)
    {
        dialog.RequestedTheme=ElementTheme.Dark;
        try
        {
            if(new global::Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)return;
            dialog.Background=RmcBrush(8,11,18);
            dialog.Foreground=RmcBrush(244,251,255);
            dialog.BorderBrush=RmcBrush(25,84,123);
        }
        catch(Exception){} 
    }
}
