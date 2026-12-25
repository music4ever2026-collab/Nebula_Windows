using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;

namespace Nebula.Windows;

// Independent silent local artwork, never the active radio/music player.
// The owner disposes it on leaving the skin; no decoder is retained offscreen.
internal sealed class VikingLoopView : IDisposable
{
    private const string Asset="NEBULA_VIKING_SKIN_LOOP_43s.mp4";
    private const long AssetBytes=20211013;
    private readonly MediaPlayerElement element=new(){AutoPlay=false,AreTransportControlsEnabled=false,Stretch=Stretch.Uniform,IsHitTestVisible=false};
    private readonly TextBlock message;
    private readonly string unavailable;
    private MediaPlayer? player;
    private MediaSource? source;
    private int generation;
    private bool disposed,opening,present;
    public Grid Root{get;}=new(){Background=new SolidColorBrush(new global::Windows.UI.Color{A=255,R=0,G=0,B=0})};

    public VikingLoopView(string loading,string unavailable)
    {
        this.unavailable=unavailable;
        message=new TextBlock{Text=loading,Foreground=new SolidColorBrush(new global::Windows.UI.Color{A=255,R=224,G=189,B=120}),
            TextWrapping=TextWrapping.Wrap,FontSize=18,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        Root.Children.Add(element);Root.Children.Add(message);
        Root.Loaded+=OnLoaded;Root.Unloaded+=OnUnloaded;
    }
    private void OnLoaded(object sender,RoutedEventArgs args){present=true;_=OpenAsync();}
    private void OnUnloaded(object sender,RoutedEventArgs args){present=false;Release();}
    private async Task OpenAsync()
    {
        if(disposed||!present||opening||player!=null)return;
        opening=true;int version=++generation;
        try
        {
            string path=Path.Combine(AppContext.BaseDirectory,"Assets","RadioSkins",Asset);
            if(!File.Exists(path)||new FileInfo(path).Length!=AssetBytes)throw new FileNotFoundException();
            var file=await StorageFile.GetFileFromPathAsync(path);
            if(disposed||version!=generation||!present)return;
            var next=new MediaPlayer{AutoPlay=false,IsMuted=true,Volume=0,IsLoopingEnabled=true};
            player=next;
            next.CommandManager.IsEnabled=false;
            element.SetMediaPlayer(next);
            next.MediaOpened+=(_,_)=>Root.DispatcherQueue.TryEnqueue(()=>
            {
                if(disposed||player!=next||version!=generation||!present)return;
                try{next.IsMuted=true;next.Volume=0;message.Visibility=Visibility.Collapsed;next.Play();}
                catch(Exception){ShowError(version);}
            });
            next.MediaFailed+=(_,_)=>Root.DispatcherQueue.TryEnqueue(()=>ShowError(version));
            source=MediaSource.CreateFromStorageFile(file);next.Source=source;
        }
        catch(Exception){ShowError(version);}
        finally{if(version==generation)opening=false;}
    }
    private void ShowError(int version)
    {
        if(disposed||version!=generation)return;
        Release();message.Text=unavailable;message.Visibility=Visibility.Visible;
    }
    private void Release()
    {
        ++generation;opening=false;
        var old=player;var oldSource=source;player=null;source=null;
        if(old!=null)
        {
            try{old.Pause();old.Source=null;element.SetMediaPlayer(null);}catch(Exception){}
            try{old.Dispose();}catch(Exception){}
        }
        if(oldSource!=null)try{oldSource.Dispose();}catch(Exception){}
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        Root.Loaded-=OnLoaded;Root.Unloaded-=OnUnloaded;Release();Root.Children.Clear();
    }
}
