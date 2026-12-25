using NAudio.Wave;

namespace Nebula.Windows;

// Single local track, optional native Windows audio path. Opening prepares a
// paused device; no playback occurs until Play is explicitly called. Seek uses
// a new instance at the requested offset after disposing the old instance,
// so an old decoder, callback or endpoint buffer cannot leak into a new seek.
public sealed class EqLocalPlayback : IDisposable, IAsyncDisposable
{
    private readonly MediaFoundationReader reader;
    private readonly WasapiPlayer player;
    private readonly EqWaveProvider provider;
    private readonly long startMs;
    private long positionMs;
    private int disposed,finished;
    public long DurationMs {get;}
    public float BassRms=>provider.BassRms;
    public bool IsPlaying=>Volatile.Read(ref disposed)==0&&player.PlaybackState==PlaybackState.Playing;
    public bool IsFinished=>Volatile.Read(ref finished)!=0;
    public event EventHandler<StoppedEventArgs>? Ended;

    private EqLocalPlayback(MediaFoundationReader reader,WasapiPlayer player,EqWaveProvider provider,long startMs,long durationMs)
    {
        this.reader=reader;this.player=player;this.provider=provider;
        this.startMs=startMs;positionMs=startMs;DurationMs=durationMs;
        player.PlaybackStopped+=OnStopped;
    }

    public static EqLocalPlayback Open(string path,EqProfile profile,long positionMs,double volume)
    {
        if(!Path.IsPathFullyQualified(path)||!File.Exists(path))throw new FileNotFoundException("Local music file unavailable.");
        MediaFoundationReader? source=null;
        WasapiPlayer? output=null;
        try
        {
            source=new MediaFoundationReader(path,new MediaFoundationReader.MediaFoundationReaderSettings
                {RequestFloatOutput=true,SingleReaderObject=false,RepositionInRead=true});
            var pcm=new EqWaveProvider(source,profile){Volume=(float)volume};
            long duration=(long)source.TotalTime.TotalMilliseconds;
            if(duration<=0)throw new NotSupportedException("Unknown local track duration.");
            long start=Math.Clamp(positionMs,0,Math.Max(0,duration-1));
            if(start>0)source.CurrentTime=TimeSpan.FromMilliseconds(start);
            // Shared mode keeps other applications usable; moderate buffer
            // latency avoids demanding an exclusive/low-latency device.
            output=new WasapiPlayerBuilder().WithSharedMode().WithLatency(200).WithEventSync().WithMmcssThreadPriority("Audio").Build();
            output.Init(pcm);
            return new(source,output,pcm,start,duration);
        }
        catch
        {
            try{output?.Dispose();}finally{source?.Dispose();}
            throw;
        }
    }

    public void Play()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed)!=0,this);
        if(IsFinished)throw new InvalidOperationException("Reopen a finished track.");
        player.Play();
    }

    public void Pause()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed)!=0,this);
        _=PositionMs;
        player.Pause();
    }

    public long PositionMs
    {
        get
        {
            if(Volatile.Read(ref disposed)!=0||IsFinished||player.PlaybackState==PlaybackState.Stopped)
                return Interlocked.Read(ref positionMs);
            try
            {
                long rendered=player.GetPosition();
                var rate=player.OutputWaveFormat.AverageBytesPerSecond;
                if(rate>0)
                {
                    long next=Math.Clamp(startMs+(long)(rendered*1000d/rate),startMs,DurationMs);
                    if(next>Interlocked.Read(ref positionMs))Interlocked.Exchange(ref positionMs,next);
                }
            }
            catch(InvalidOperationException){/* endpoint is stopping */}
            catch(System.Runtime.InteropServices.COMException){/* device removed; stop event reports failure */}
            return Interlocked.Read(ref positionMs);
        }
    }

    public void Update(EqProfile profile)=>provider.Update(profile);
    public void EnableSpectrum(bool enabled)=>provider.EnableSpectrum(enabled);
    public bool TryCopySpectrum(Span<float> levels)=>provider.TryCopySpectrum(levels);
    public bool TryCopyRetro(Span<float> waveform,out float first,out float second,out int channelCount)
        =>provider.TryCopyRetro(waveform,out first,out second,out channelCount);
    public void SetVolume(double volume)=>provider.Volume=(float)volume;

    private void OnStopped(object? sender,StoppedEventArgs e)
    {
        if(Volatile.Read(ref disposed)!=0)return;
        if(Interlocked.Exchange(ref finished,1)!=0)return;
        if(e.Exception==null)Interlocked.Exchange(ref positionMs,DurationMs);
        // Caller marshals onto its window dispatcher and checks track generation
        // before any queue advance/fallback; disposed callbacks are ignored.
        Ended?.Invoke(this,e);
    }

    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        player.PlaybackStopped-=OnStopped;
        try{player.Dispose();}finally{reader.Dispose();}
    }

    public async ValueTask DisposeAsync()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        player.PlaybackStopped-=OnStopped;
        try{await player.DisposeAsync();}finally{reader.Dispose();}
    }
}
