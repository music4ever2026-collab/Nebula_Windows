namespace Nebula.Windows;

internal enum VideoAspectMode { Fit,Fill,Zoom,FourThree,SixteenNine }
internal static class VideoTransportMath
{
    internal static VideoAspectMode Next(VideoAspectMode mode)=>mode switch
    {
        VideoAspectMode.Fit=>VideoAspectMode.Fill,
        VideoAspectMode.Fill=>VideoAspectMode.Zoom,
        VideoAspectMode.Zoom=>VideoAspectMode.FourThree,
        VideoAspectMode.FourThree=>VideoAspectMode.SixteenNine,
        _=>VideoAspectMode.Fit
    };
    internal static (double Width,double Height)? FixedAspect(double width,double height,VideoAspectMode mode)
    {
        if(!double.IsFinite(width)||!double.IsFinite(height)||width<=0||height<=0)return null;
        double ratio=mode switch{VideoAspectMode.FourThree=>4d/3,VideoAspectMode.SixteenNine=>16d/9,_=>0};
        if(ratio<=0)return null;
        return width/height>ratio?(height*ratio,height):(width,width/ratio);
    }
    internal static bool ShowFocusedControls(bool playing,bool hover,bool pendingSeek,TimeSpan idle)
        =>!playing||hover||pendingSeek||idle<TimeSpan.FromSeconds(4);
    internal static double Volume(double value)=>double.IsFinite(value)?Math.Clamp(value,0,1):1;
    internal static bool CanStep(bool canSeek,TimeSpan duration)=>canSeek&&duration>TimeSpan.Zero;
    internal static bool TryStep(bool canSeek,TimeSpan duration,TimeSpan position,int direction,out TimeSpan target)
    {
        target=position;
        if(!CanStep(canSeek,duration)||direction is not (-1 or 1))return false;
        long cursor=Math.Clamp(position.Ticks,0,duration.Ticks);
        long step=TimeSpan.FromSeconds(10).Ticks;
        long next=direction<0?cursor-Math.Min(step,cursor):cursor+Math.Min(step,duration.Ticks-cursor);
        target=TimeSpan.FromTicks(next);
        return target!=position;
    }
}
