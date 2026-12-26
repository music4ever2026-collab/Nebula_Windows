namespace Nebula.Windows;

// Native window fill and focused media chrome are independent. Changing a
// module never disables the user's app-wide fullscreen choice.
public enum WindowMode { Normal,FullScreen,Compact }

public readonly record struct WindowPresentationState(bool App=false,bool Video=false,bool Browser=false,bool Compact=false,bool VideoBeforeCompact=false,bool Live=false,bool Audio=false)
{
    public bool FullScreen=>!Compact&&(App||Video||Browser||Live||Audio);
    public WindowMode Mode=>Compact?WindowMode.Compact:FullScreen?WindowMode.FullScreen:WindowMode.Normal;
    public WindowPresentationState WithApp(bool enabled)=>this with{App=enabled};
    public WindowPresentationState WithVideo(bool enabled)=>enabled?this with{Video=true}:this with{Video=false,Compact=false,VideoBeforeCompact=false};
    public WindowPresentationState WithBrowser(bool enabled)=>this with{Browser=enabled};
    public WindowPresentationState WithLive(bool enabled)=>this with{Live=enabled};
    public WindowPresentationState WithAudio(bool enabled)=>this with{Audio=enabled};
    public bool FocusedMedia=>Video||Browser||Live||Audio;
    public WindowPresentationState WithCompact(bool enabled)
    {
        if(enabled)return Compact?this:this with{Compact=true,Video=true,VideoBeforeCompact=Video};
        return Compact?this with{Compact=false,Video=VideoBeforeCompact,VideoBeforeCompact=false}:this;
    }
    public WindowPresentationState ExitAll()=>default;
    public static bool FitsWorkArea(int x,int y,int width,int height,int monitorX,int monitorY,int workOffsetX,int workOffsetY,int workWidth,int workHeight)
    {
        long left=(long)monitorX+workOffsetX,top=(long)monitorY+workOffsetY;
        return width>0&&height>0&&workWidth>0&&workHeight>0&&x>=left&&y>=top&&
            (long)x+width<=left+workWidth&&(long)y+height<=top+workHeight;
    }
}
