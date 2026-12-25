namespace Nebula.Windows;

// Native window fill and focused media chrome are independent. Changing a
// module never disables the user's app-wide fullscreen choice.
public readonly record struct WindowPresentationState(bool App=false,bool Video=false,bool Browser=false)
{
    public bool FullScreen=>App||Video||Browser;
    public WindowPresentationState WithApp(bool enabled)=>this with{App=enabled};
    public WindowPresentationState WithVideo(bool enabled)=>this with{Video=enabled};
    public WindowPresentationState WithBrowser(bool enabled)=>this with{Browser=enabled};
    public WindowPresentationState ExitAll()=>default;
    public static bool FitsWorkArea(int x,int y,int width,int height,int monitorX,int monitorY,int workOffsetX,int workOffsetY,int workWidth,int workHeight)
    {
        long left=(long)monitorX+workOffsetX,top=(long)monitorY+workOffsetY;
        return width>0&&height>0&&workWidth>0&&workHeight>0&&x>=left&&y>=top&&
            (long)x+width<=left+workWidth&&(long)y+height<=top+workHeight;
    }
}
