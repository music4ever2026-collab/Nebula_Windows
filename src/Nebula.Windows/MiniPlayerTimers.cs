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
