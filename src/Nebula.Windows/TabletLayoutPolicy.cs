namespace Nebula.Windows;

// Device independent XAML widths, not physical monitor pixels.
internal static class TabletLayoutPolicy
{
    internal static int HomeColumns(double width)=>width>=820?3:width>=560?2:1;
    internal static int RadioColumns(double width)=>width>=940?3:width>=560?2:1;
    internal static double RadioHeight(int columns,double viewportHeight)
    {
        double minimum=columns switch{3=>430,2=>700,_=>1110};
        return double.IsFinite(viewportHeight)?Math.Max(minimum,viewportHeight):minimum;
    }
    internal static bool CompactMusicFilters(double width)=>width<560;
    internal static bool SplitMusic(double contentWidth)=>double.IsFinite(contentWidth)&&contentWidth>=800;
    internal static double MusicListHeight(double viewportHeight,bool split)
    {
        double height=double.IsFinite(viewportHeight)&&viewportHeight>0?viewportHeight:480;
        return split?Math.Clamp(height-180,200,620):Math.Clamp(height*.55,200,420);
    }
    internal static bool SplitVideo(double width)=>double.IsFinite(width)&&width>=720;
    internal static bool SplitCommander(double width)=>double.IsFinite(width)&&width>=580;
    // Keep nested lists finite, with enough room for headings, filters and
    // controls. In focused mode only the actual viewport is used.
    internal static double MediaLayoutHeight(double height,bool split,bool focused)
    {
        double viewport=double.IsFinite(height)&&height>0?height:480;
        return focused?viewport:Math.Max(viewport,split?620:1080);
    }
    internal static double CommanderLayoutHeight(double height,bool split)
        =>Math.Max(double.IsFinite(height)&&height>0?height:0,split?500:1008);
    internal static bool CompactBrowserHeader(double width)=>width<640;
    internal static bool CompactDiscoveryHeader(double width)=>width<580;
    internal static bool CompactReaderHeader(double width)=>width<540;
    // Scroll forms independently; never measure a virtualized results list or
    // an embedded browser with an infinite-height outer ScrollViewer.
    internal static double HeaderHeight(double viewportHeight)
        =>double.IsFinite(viewportHeight)&&viewportHeight>0?Math.Clamp(viewportHeight*.42,64,240):240;
    internal static double DialogHeight(double viewportHeight)
        =>double.IsFinite(viewportHeight)&&viewportHeight>0?Math.Clamp(viewportHeight*.55,100,420):280;
    internal static bool CompactLiveControls(double width)=>width<440;
    internal static bool StackHomeActions(double width)=>width<440;
    internal static int HomeRows(int items,int columns)=>items<=0?1:1+(items-1)/Math.Max(1,columns);
    internal static bool CompactHeight(double height)=>double.IsFinite(height)&&height>0&&height<560;
    internal static double ShellPadding(double width,double height=double.PositiveInfinity)=>CompactHeight(height)?8:width>=1280?24:width>=760?16:10;
    internal static double ShellGap(double width,double height=double.PositiveInfinity)=>CompactHeight(height)?6:width>=1280?16:width>=760?12:8;
}
