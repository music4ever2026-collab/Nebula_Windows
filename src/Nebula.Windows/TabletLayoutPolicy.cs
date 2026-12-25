namespace Nebula.Windows;

// Device independent XAML widths, not physical monitor pixels.
internal static class TabletLayoutPolicy
{
    internal static int HomeColumns(double width)=>width>=820?3:width>=560?2:1;
    internal static int RadioColumns(double width)=>width>=940?3:width>=560?2:1;
    internal static double RadioHeight(int columns,double viewportHeight)
    {
        double minimum=columns switch{3=>360,2=>620,_=>1020};
        return double.IsFinite(viewportHeight)?Math.Max(minimum,viewportHeight):minimum;
    }
    internal static bool CompactMusicFilters(double width)=>width<560;
    internal static bool CompactLiveControls(double width)=>width<440;
    internal static bool StackHomeActions(double width)=>width<440;
    internal static double ShellPadding(double width)=>width>=1280?32:width>=760?16:10;
    internal static double ShellGap(double width)=>width>=1280?20:width>=760?12:8;
}
