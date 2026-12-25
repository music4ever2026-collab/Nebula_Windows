using System.Runtime.InteropServices;
using NAudio.Wave;

namespace Nebula.Windows;

// Process exactly the decoded frames handed to WASAPI, in its supplied buffer.
// The reader owns decoding; this layer never opens a file, allocates a block,
// changes system volume or generates audio.
public sealed class EqWaveProvider : IWaveProvider
{
    private readonly IWaveProvider source;
    private readonly ParametricEq dsp;
    private float volume=1;
    private Spectrum24? spectrum;
    public WaveFormat WaveFormat {get;}
    public float BassRms=>dsp.BassRms;
    public float Volume
    {
        get=>Volatile.Read(ref volume);
        set=>Volatile.Write(ref volume,float.IsFinite(value)?Math.Clamp(value,0f,1f):1f);
    }

    public EqWaveProvider(IWaveProvider source,EqProfile profile)
    {
        this.source=source;
        WaveFormat=source.WaveFormat;
        if(!IsFloat(WaveFormat))throw new NotSupportedException("EQ requires 32-bit float PCM.");
        dsp=new ParametricEq(WaveFormat.SampleRate,WaveFormat.Channels,profile);
    }

    private static bool IsFloat(WaveFormat f)=>f.Encoding==WaveFormatEncoding.IeeeFloat&&
        f.BitsPerSample==32&&f.Channels is >=1 and <=8&&f.SampleRate is >=8000 and <=192000&&f.BlockAlign==f.Channels*4;

    private bool FormatMatches()
    {
        var current=source.WaveFormat;
        return IsFloat(current)&&current.SampleRate==WaveFormat.SampleRate&&current.Channels==WaveFormat.Channels;
    }

    public void Update(EqProfile profile)=>dsp.Update(profile);
    public void Reset()=>dsp.Reset();
    public void EnableSpectrum(bool enabled)
    {
        if(enabled){if(Volatile.Read(ref spectrum)==null)Interlocked.Exchange(ref spectrum,new Spectrum24(WaveFormat.SampleRate,WaveFormat.Channels));}
        else Interlocked.Exchange(ref spectrum,null);
    }
    public bool TryCopySpectrum(Span<float> levels)
    {
        var analyzer=Volatile.Read(ref spectrum);
        if(analyzer!=null)return analyzer.TryCopy(levels);
        levels.Clear();return false;
    }

    public bool TryCopyRetro(Span<float> waveform,out float first,out float second,out int channelCount)
    {
        var analyzer=Volatile.Read(ref spectrum);
        if(analyzer!=null)return analyzer.TryCopyRetro(waveform,out first,out second,out channelCount);
        waveform.Clear();first=second=0;channelCount=0;return false;
    }

    public int Read(Span<byte> buffer)
    {
        if(!FormatMatches())throw new NotSupportedException("Decoded PCM format changed.");
        int requested=buffer.Length-buffer.Length%WaveFormat.BlockAlign;
        if(requested==0)return 0;
        int read=source.Read(buffer[..requested]);
        if(read<0||read>requested||read%WaveFormat.BlockAlign!=0)
            throw new InvalidDataException("Incomplete decoded PCM frame.");
        if(!FormatMatches())throw new NotSupportedException("Decoded PCM format changed.");
        var samples=MemoryMarshal.Cast<byte,float>(buffer[..read]);
        Volatile.Read(ref spectrum)?.Feed(samples);
        dsp.Process(samples);
        float gain=Volume;
        if(gain!=1)for(int i=0;i<samples.Length;i++)samples[i]*=gain;
        return read;
    }

    public int Read(byte[] buffer,int offset,int count)=>Read(buffer.AsSpan(offset,count));
}
