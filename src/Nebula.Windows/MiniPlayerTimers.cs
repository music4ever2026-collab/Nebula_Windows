namespace Nebula.Windows;

internal enum MiniPlayback { Radio, Music }

// Widget-specific sleep deadlines. Only the matching playback stops.
// The desktop app owns both players and timers; app exit ends both.
internal sealed class MiniPlayerTimers
{
    private readonly Dictionary<MiniPlayback,DateTimeOffset> deadlines=new();
    public bool Any=>deadlines.Count>0;
    public void Start(MiniPlayback mode,int minutes,DateTimeOffset now)
    {
        if(minutes is <1 or >720)throw new ArgumentOutOfRangeException(nameof(minutes));
        deadlines[mode]=now.AddMinutes(minutes);
    }
    public bool Cancel(MiniPlayback mode)=>deadlines.Remove(mode);
    public TimeSpan Remaining(MiniPlayback mode,DateTimeOffset now)=>
        deadlines.TryGetValue(mode,out var end)&&end>now?end-now:TimeSpan.Zero;
    public void Extend(MiniPlayback mode,int minutes,DateTimeOffset now)
    {
        if(minutes is not (15 or 30))throw new ArgumentOutOfRangeException(nameof(minutes));
        var remaining=Remaining(mode,now);
        if(remaining<=TimeSpan.Zero)return;
        deadlines[mode]=now+TimeSpan.FromMinutes(Math.Min(720,remaining.TotalMinutes+minutes));
    }
    public bool TakeExpired(MiniPlayback mode,DateTimeOffset now)
    {
        if(!deadlines.TryGetValue(mode,out var end)||end>now)return false;
        deadlines.Remove(mode);return true;
    }
    public void Clear()=>deadlines.Clear();
}


internal readonly record struct MiniWindowSize(int Width,int Height);
internal static class MiniPlayerLayout
{
    internal const int Segments=10;
    internal static MiniWindowSize Size(MiniPlayback mode,double scale,int workWidth=0,int workHeight=0)
    {
        scale=double.IsFinite(scale)&&scale>0?Math.Clamp(scale,.5,4):1;
        int width=(int)Math.Round(490*scale);
        int height=(int)Math.Round((mode==MiniPlayback.Music?390:320)*scale);
        return new(workWidth>0?Math.Min(width,workWidth):width,workHeight>0?Math.Min(height,workHeight):height);
    }
    internal static long SeekMilliseconds(double seconds,long duration)
    {
        if(!double.IsFinite(seconds)||duration<=0)return 0;
        return (long)Math.Round(Math.Clamp(seconds,0,duration/1000d)*1000);
    }
    internal static bool NeedsMeter(bool visible,bool playing)=>visible&&playing;
    // A compact dBFS-style meter for existing measured PCM only.
    internal static int LevelSegments(double? rms)
    {
        if(rms is not {} value||!double.IsFinite(value)||value<=0)return 0;
        double level=Math.Clamp((20*Math.Log10(Math.Min(value,1))+48)/48,0,1);
        return (int)Math.Ceiling(level*Segments);
    }
}
