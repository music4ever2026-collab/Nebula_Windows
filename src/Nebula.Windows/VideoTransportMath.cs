namespace Nebula.Windows;

internal enum VideoAspectMode { Fit,Fill,Zoom }
internal static class VideoTransportMath
{
    internal static VideoAspectMode Next(VideoAspectMode mode)=>mode switch
    {
        VideoAspectMode.Fit=>VideoAspectMode.Fill,
        VideoAspectMode.Fill=>VideoAspectMode.Zoom,
        _=>VideoAspectMode.Fit
    };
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
