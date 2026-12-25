namespace Nebula.Windows;

// Own-stream sample analysis only. The caller must pass the actual audio
// buffer length, never its allocation capacity, and retain the buffer owner.
public sealed class RadioPcmAnalysis
{
    private readonly Spectrum24 spectrum;
    private readonly int channels;
    private readonly double[] bassState;
    private readonly double bassAlpha;
    private float bass;
    private long latest;

    public RadioPcmAnalysis(int sampleRate,int channelCount)
    {
        spectrum=new Spectrum24(sampleRate,channelCount);
        channels=channelCount;bassState=new double[channels];
        bassAlpha=1-Math.Exp(-2*Math.PI*150/sampleRate);
    }
    public static bool IsValidFrame(uint length,uint capacity,int channels,int sampleRate)
    {
        if(channels is <1 or >8||sampleRate is <8000 or >192000)return false;
        uint alignment=(uint)channels*4;
        return length<=capacity&&length%alignment==0&&length<=(uint)sampleRate*alignment;
    }
    public void Feed(ReadOnlySpan<float> pcm)
    {
        if(pcm.Length%channels!=0)throw new ArgumentException("Whole float PCM frames required.");
        if(pcm.Length==0)return;
        spectrum.Feed(pcm);
        double squares=0;
        for(int i=0;i<pcm.Length;i+=channels)
            for(int c=0;c<channels;c++)
            {
                double v=float.IsFinite(pcm[i+c])?Math.Clamp(pcm[i+c],-1f,1f):0;
                double low=bassState[c]+bassAlpha*(v-bassState[c]);
                bassState[c]=low;squares+=low*low;
            }
        Volatile.Write(ref bass,(float)Math.Sqrt(squares/pcm.Length));
        Interlocked.Exchange(ref latest,System.Diagnostics.Stopwatch.GetTimestamp());
    }
    public bool TryCopyRetro(Span<float> waveform,out float first,out float second,out int channelCount)
    {
        long stamp=Interlocked.Read(ref latest);
        if(stamp!=0&&System.Diagnostics.Stopwatch.GetElapsedTime(stamp)<=TimeSpan.FromSeconds(1))
            return spectrum.TryCopyRetro(waveform,out first,out second,out channelCount);
        waveform.Clear();first=second=0;channelCount=0;return false;
    }
    public void Invalidate()=>Interlocked.Exchange(ref latest,0);
    public bool TryCopy(Span<float> target,out float bassRms)
    {
        long stamp=Interlocked.Read(ref latest);
        if(stamp==0||System.Diagnostics.Stopwatch.GetElapsedTime(stamp)>TimeSpan.FromSeconds(1))
        {target.Clear();bassRms=0;return false;}
        bool valid=spectrum.TryCopy(target);
        bassRms=valid?Volatile.Read(ref bass):0;
        return valid;
    }
}
