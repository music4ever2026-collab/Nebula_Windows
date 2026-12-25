using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    // These are view leases only. The existing route owns the MediaPlayer and
    // MediaSource. No player or transport template is created during app startup.
    private MediaPlayerElement? _radioMediaView,_musicMediaView,_divxMediaView;

    private static void AttachNativeView(Grid host,ref MediaPlayerElement? slot,MediaPlayer player,
        Func<MediaTransportControls>? transport=null)
    {
        if(slot is {} existing)
        {
            try{existing.SetMediaPlayer(player);return;}
            catch(Exception){DetachNativeView(host,ref slot);throw;}
        }
        var view=new MediaPlayerElement{AutoPlay=false,AreTransportControlsEnabled=transport!=null,Stretch=Stretch.Uniform};
        slot=view;
        try
        {
            if(transport!=null)view.TransportControls=transport();
            view.SetMediaPlayer(player);
            host.Children.Add(view);
        }
        catch(Exception){DetachNativeView(host,ref slot);throw;}
    }

    private static void DetachNativeView(Grid host,ref MediaPlayerElement? slot,bool keepView=false)
    {
        if(slot is not {} view)return;
        try{view.SetMediaPlayer(null);}
        catch(Exception){keepView=false;}
        // Only a direct native music track transition may retain the view.
        // On Stop, failure, close or switching to the EQ it is removed.
        if(keepView)return;
        slot=null;
        try{host.Children.Remove(view);}catch(Exception){}
    }
}
