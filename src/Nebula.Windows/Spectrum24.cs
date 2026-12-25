namespace Nebula.Windows;

// Analysis of NEBULA's own decoded PCM only. No microphone, loopback,
// recordings, or second decoder. The audio writer owns these buffers; UI
// receives a bounded snapshot of 24 levels (0..1) via a versioned copy.
public sealed class Spectrum24
{
    public const int BandCount=24, WaveCount=128;
    private readonly float[] waveWork=new float[WaveCount],wavePublished=new float[WaveCount];
    private readonly int waveStride;
    private double sumFirst,sumSecond;
    private float rmsFirst,rmsSecond;
    private readonly int rate,channels,size;
    private readonly double[] real,imag,window;
    private readonly int[] reversal,lowBin,highBin;
    private readonly double[] twiddleReal,twiddleImag;
    private readonly float[] published=new float[BandCount],work=new float[BandCount];
    private readonly double windowSum;
    private int used,version,hasFrame;

    public Spectrum24(int sampleRate,int channelCount)
    {
        if(sampleRate<8000||sampleRate>192000||channelCount<1||channelCount>8)throw new ArgumentOutOfRangeException();
        rate=sampleRate;channels=channelCount;waveStride=Math.Max(1,rate/16000);
        size=rate>96000?8192:4096;
        real=new double[size];imag=new double[size];window=new double[size];
        int bits=(int)Math.Log2(size);reversal=new int[size];
        twiddleReal=new double[size/2];twiddleImag=new double[size/2];
        for(int i=0;i<size;i++)
        {
            window[i]=.5-.5*Math.Cos(2*Math.PI*i/(size-1));windowSum+=window[i];
            int a=i,r=0;for(int bit=0;bit<bits;bit++){r=(r<<1)|(a&1);a>>=1;}reversal[i]=r;
            if(i<size/2){double phase=-2*Math.PI*i/size;twiddleReal[i]=Math.Cos(phase);twiddleImag[i]=Math.Sin(phase);}
        }
        lowBin=new int[BandCount];highBin=new int[BandCount];
        double max=Math.Min(12000,rate*.48),width=rate/(double)size;
        for(int i=0;i<BandCount;i++)
        {
            lowBin[i]=Math.Clamp((int)(30*Math.Pow(max/30,i/(double)BandCount)/width),1,size/2-1);
            highBin[i]=Math.Clamp((int)(30*Math.Pow(max/30,(i+1)/(double)BandCount)/width),lowBin[i]+1,size/2);
        }
    }

    public void Feed(ReadOnlySpan<float> pcm)
    {
        if(pcm.Length%channels!=0)throw new ArgumentException("Whole PCM frames are required.");
        for(int frame=0;frame<pcm.Length;frame+=channels)
        {
            double sample=0;
            for(int ch=0;ch<channels;ch++)
            {
                float v=float.IsFinite(pcm[frame+ch])?Math.Clamp(pcm[frame+ch],-1f,1f):0f;
                sample+=v;
                if(ch==0)sumFirst+=(double)v*v;
                if(ch==1)sumSecond+=(double)v*v;
            }
            // Actual decimated samples from the same PCM block, not a synthesized waveform.
            if(used%waveStride==0&&used/waveStride<WaveCount)waveWork[used/waveStride]=(float)(sample/channels);
            // Directly fill bit-reversed FFT input; no extra per-block copies.
            int index=reversal[used];real[index]=sample/channels*window[used];imag[index]=0;
            if(++used==size){used=0;Analyze();}
        }
    }

    private void Analyze()
    {
        for(int length=2;length<=size;length*=2)
        {
            int half=length/2,stride=size/length;
            for(int first=0;first<size;first+=length)
                for(int k=0;k<half;k++)
                {
                    int left=first+k,right=left+half,w=k*stride;
                    double tr=real[right]*twiddleReal[w]-imag[right]*twiddleImag[w];
                    double ti=real[right]*twiddleImag[w]+imag[right]*twiddleReal[w];
                    real[right]=real[left]-tr;imag[right]=imag[left]-ti;
                    real[left]+=tr;imag[left]+=ti;
                }
        }
        for(int band=0;band<BandCount;band++)
        {
            double peak=0;
            for(int k=lowBin[band];k<highBin[band];k++)peak=Math.Max(peak,real[k]*real[k]+imag[k]*imag[k]);
            double amplitude=Math.Sqrt(peak)*2/windowSum;
            work[band]=(float)Math.Clamp(Math.Log10(1+amplitude*127)*92/255,0,1);
        }
        Interlocked.Increment(ref version);
        work.CopyTo(published,0);
        waveWork.CopyTo(wavePublished,0);
        rmsFirst=(float)Math.Sqrt(sumFirst/size);rmsSecond=(float)Math.Sqrt(sumSecond/size);
        sumFirst=sumSecond=0;
        Volatile.Write(ref hasFrame,1);
        Interlocked.Increment(ref version);
    }

    // Same versioned publication as the FFT. Channel count describes PCM input,
    // not the remote source encoding; folded waveform uses all available channels.
    public bool TryCopyRetro(Span<float> waveform,out float first,out float second,out int channelCount)
    {
        if(waveform.Length<WaveCount)throw new ArgumentException("128 target samples required.");
        if(Volatile.Read(ref hasFrame)!=0)
            for(int attempt=0;attempt<3;attempt++)
            {
                int before=Volatile.Read(ref version);if((before&1)!=0)continue;
                wavePublished.AsSpan().CopyTo(waveform);
                float left=rmsFirst,right=rmsSecond;
                if(before==Volatile.Read(ref version))
                {first=left;second=right;channelCount=channels;return true;}
            }
        waveform[..WaveCount].Clear();first=second=0;channelCount=0;return false;
    }

    public bool TryCopy(Span<float> target)
    {
        if(target.Length<BandCount)throw new ArgumentException("24 target levels required.");
        if(Volatile.Read(ref hasFrame)==0){target[..BandCount].Clear();return false;}
        for(int attempt=0;attempt<3;attempt++)
        {
            int before=Volatile.Read(ref version);if((before&1)!=0)continue;
            published.AsSpan().CopyTo(target);
            if(before==Volatile.Read(ref version))return true;
        }
        target[..BandCount].Clear();return false;
    }
}

// Stateful Android-derived skin envelopes, with fixed frequency positions.
// Empty/no signal is represented as zero, never invented as a moving spectrum.
public sealed class SkinSpectrumFrame
{
    private readonly float[] previous=new float[Spectrum24.BandCount];
    public readonly float[] Levels=new float[Spectrum24.BandCount];
    public readonly float[] Peaks=new float[Spectrum24.BandCount];
    public readonly float[] Transient=new float[Spectrum24.BandCount];
    public void Update(ReadOnlySpan<float> bands)
    {
        for(int i=0;i<Spectrum24.BandCount;i++)
        {
            float v=i<bands.Length&&float.IsFinite(bands[i])?Math.Clamp(bands[i],0,1):0;
            Levels[i]+=(v-Levels[i])*(v>Levels[i] ? .78f : .20f);
            Peaks[i]=Math.Max(Levels[i],Peaks[i]-3.2f/255);
            float trigger=Math.Clamp((v-previous[i])*5.5f,0,1);
            Transient[i]=Math.Max(Math.Max(trigger,Transient[i]*.38f),v*.04f);
            previous[i]=v;
        }
    }
    public void Clear(){Array.Clear(previous);Array.Clear(Levels);Array.Clear(Peaks);Array.Clear(Transient);}
    // Mirrored bipolar pulse waveform. A fixed band determines x; no sweep.
    public float PulseAmplitude(double position)
    {
        double distance=Math.Clamp(Math.Abs(position-.5)*2,0,1);
        bool outer=distance>.40;int count=outer?4:16;
        double local=Math.Clamp(outer?(distance-.40)/.60:1-distance/.40,0,.99999);
        double bandPosition=local*count;int index=(int)bandPosition;
        int band=outer?index*2:8+index;
        double within=bandPosition-index;
        double shape=Math.Pow(Math.Clamp(1-Math.Abs(within-.5)*2,0,1),outer?8.5:10.5+index*.55);
        double energy=Math.Clamp(Transient[band],0,1);
        return (float)Math.Min(Math.Pow(energy,outer ? .72 : 1.35)*(outer?3.25:.62)*shape,outer?1:.55);
    }
}
