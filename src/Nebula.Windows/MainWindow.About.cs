using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private bool _aboutOpen;
    private async void About_Click(object sender,RoutedEventArgs e)
    {
        if(_aboutOpen||_liveClosing)return;
        _aboutOpen=true;
        try
        {
            var panel=new StackPanel{Spacing=10};
            // Reuse the exact Android artwork, decoded only while this dialog is requested.
            try
            {
                string icon=AppBrand.PathFor("NEBULA.png");
                if(File.Exists(icon))
                    panel.Children.Add(new Image{Width=112,Height=112,Stretch=Stretch.Uniform,
                        HorizontalAlignment=HorizontalAlignment.Center,Source=new BitmapImage(new Uri(icon)){DecodePixelWidth=128}});
            }
            catch(Exception){}
            panel.Children.Add(new TextBlock{Text=_resources.GetString("PageDefault"),FontSize=26,FontWeight=Microsoft.UI.Text.FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center});
            panel.Children.Add(new TextBlock{Text=_resources.GetString("AboutTagline"),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center});
            string version=Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
                ??Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)??"—";
            string developer="Andre Schlüter"; // same public credit as NEBULA2026
            void Row(string key,string value)=>panel.Children.Add(new TextBlock{Text=_resources.GetString(key)+": "+value,TextWrapping=TextWrapping.Wrap,IsTextSelectionEnabled=true});
            Row("AboutVersion",version);
            Row("AboutArchitecture",RuntimeInformation.ProcessArchitecture.ToString());
#if NEBULA_PERSONAL
            Row("AboutEdition",PT(Nebula.Windows.Personal.PersonalLabel.Edition));
#else
            Row("AboutEdition",_resources.GetString("AboutDevelopmentEdition"));
#endif
            Row("AboutDeveloper",developer);
            panel.Children.Add(new TextBlock{Text=_resources.GetString("AboutThanks"),TextWrapping=TextWrapping.Wrap,FontSize=17});
            string[] libraries=[".NET / Windows App SDK / WinUI 3","Microsoft WebView2","NAudio","SharpZipLib","SharpCompress","HtmlAgilityPack"];
            panel.Children.Add(new TextBlock{Text=string.Join("\n",libraries),TextWrapping=TextWrapping.Wrap});
            panel.Children.Add(new TextBlock{Text=_resources.GetString("AboutNotices"),TextWrapping=TextWrapping.Wrap,Opacity=.8});
            var dialog=new ContentDialog
            {
                XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("AboutTitle"),
                Content=new ScrollViewer{MaxHeight=Math.Min(460,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=panel},
                CloseButtonText=_resources.GetString("GuideClose")
            };
            await dialog.ShowAsync();
        }
        catch(Exception){if(!_liveClosing){WindowPresentationError.Text=_resources.GetString("LiveLoadError");WindowPresentationError.Visibility=Visibility.Visible;}}
        finally{_aboutOpen=false;}
    }
}
