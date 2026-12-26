using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Media.Core;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private bool _codecInventoryBusy;
    private async void DivxCodecs_Click(object sender,RoutedEventArgs e)
    {
        if(_codecInventoryBusy||!_videoPage||_videoClosing)return;
        _codecInventoryBusy=true;DivxCodecButton.IsEnabled=false;
        try
        {
            // CodecQuery enumerates installed OS codecs without opening files or streams.
            // Windows does not expose a reliable per-codec hardware classification here.
            var query=new CodecQuery();
            async Task<CodecInventory?> ReadAsync(CodecKind kind)
            {
                try
                {
                    var codecs=await query.FindAllAsync(kind,CodecCategory.Decoder,"");
                    return CodecInventory.Build(codecs.Select(c=>(c.DisplayName,(IEnumerable<string>)c.Subtypes)));
                }
                catch(Exception){return null;}
            }
            var video=await ReadAsync(CodecKind.Video);
            if(!_videoPage||_videoClosing)return;
            var audio=await ReadAsync(CodecKind.Audio);
            if(!_videoPage||_videoClosing)return;

            var body=new StackPanel{Spacing=8};
            body.Children.Add(new TextBlock{Text=_resources.GetString("DeviceCodecNote"),TextWrapping=TextWrapping.Wrap});
            var entries=new StackPanel{Spacing=12};
            void AddSection(string title,CodecInventory? data)
            {
                var heading=_resources.GetString(title);
                entries.Children.Add(new TextBlock{Text=data==null?heading:$"{heading} ({data.Count})",FontSize=18});
                var label=data==null?_resources.GetString("DeviceCodecError"):
                    data.Count==0?_resources.GetString("DeviceCodecNone"):data.Text;
                entries.Children.Add(new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,IsTextSelectionEnabled=true});
                if(data?.Limited==true)
                    entries.Children.Add(new TextBlock{Text=_resources.GetString("DeviceCodecLimited"),TextWrapping=TextWrapping.Wrap,Opacity=.8});
            }
            AddSection("WebKindVideo",video);
            AddSection("WebKindAudio",audio);
            body.Children.Add(new ScrollViewer{MaxHeight=Math.Min(320,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=entries});
            var dialog=new ContentDialog
            {
                XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("DeviceCodecTitle"),
                CloseButtonText=_resources.GetString("GuideClose"),Content=body
            };
            await dialog.ShowAsync();
        }
        catch(Exception)
        {
            if(_videoPage&&!_videoClosing)DivxMessage.Text=_resources.GetString("DeviceCodecError");
        }
        finally
        {
            _codecInventoryBusy=false;
            if(!_videoClosing)DivxCodecButton.IsEnabled=true;
        }
    }
}
