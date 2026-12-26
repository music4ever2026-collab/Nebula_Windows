using System.Text.Json;

namespace Nebula.Windows;

public sealed record EqBand(double FrequencyHz,double GainDb,double Q,bool Enabled=true);

public sealed record EqProfile(bool Enabled,EqBand[] Bands,bool BassEnabled,EqBand[] BassBands,string PreampMode,double ManualPreampDb,string LimiterMode,int BoostPercent)
{
    public static EqProfile Default()=>new(true,
        [new(25,0,1),new(80,0,1),new(250,0,1),new(1000,0,1),new(4000,0,1),new(10000,0,1)],
        true,[new(32,0,.85),new(72,0,.95),new(115,0,1.10)],"auto",0,"auto",100);
    private static double Clamp(double x,double min,double max,double fallback)=>double.IsFinite(x)?Math.Clamp(x,min,max):fallback;
    public EqProfile Normalize()
    {
        var defaults=Default();
        var bands=new EqBand[6];var bass=new EqBand[3];
        for(int i=0;i<bands.Length;i++)
        {
            var fallback=defaults.Bands[i];var b=Bands!=null&&i<Bands.Length?Bands[i]??fallback:fallback;
            bands[i]=new(Clamp(b.FrequencyHz,10,40000,fallback.FrequencyHz),Clamp(b.GainDb,-12,12,0),Clamp(b.Q,.3,10,1),b.Enabled);
        }
        for(int i=0;i<bass.Length;i++)
        {
            var fallback=defaults.BassBands[i];var b=BassBands!=null&&i<BassBands.Length?BassBands[i]??fallback:fallback;
            bass[i]=new(fallback.FrequencyHz,Clamp(b.GainDb,-6,9,0),fallback.Q,b.Enabled);
        }
        return new(Enabled,bands,BassEnabled,bass,PreampMode is "auto" or "manual" or "off"?PreampMode:"auto",
            Clamp(ManualPreampDb,-12,12,0),LimiterMode is "auto" or "on" or "off"?LimiterMode:"auto",Math.Clamp(BoostPercent,0,200));
    }
}

public readonly record struct EqCoefficients(double B0,double B1,double B2,double A1,double A2);

public static class EqMath
{
    // Standard RBJ peaking biquad (normalized a0). The same six EQ + three
    // fixed Bass Lab bands used by the Android PCM processor.
    public static EqCoefficients Peaking(double frequency,double gain,double q,int sampleRate)
    {
        if(sampleRate<8000||sampleRate>192000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        frequency=double.IsFinite(frequency)?Math.Clamp(frequency,10,sampleRate*.49):1000;
        gain=double.IsFinite(gain)?Math.Clamp(gain,-12,12):0;
        q=double.IsFinite(q)?Math.Clamp(q,.3,10):1;
        double a=Math.Pow(10,gain/40),w=2*Math.PI*frequency/sampleRate,alpha=Math.Sin(w)/(2*q),cos=Math.Cos(w),a0=1+alpha/a;
        return new((1+alpha*a)/a0,-2*cos/a0,(1-alpha*a)/a0,-2*cos/a0,(1-alpha/a)/a0);
    }
    public static double MagnitudeDb(EqCoefficients c,double frequency,int sampleRate)
    {
        if(sampleRate<8000||sampleRate>192000)throw new ArgumentOutOfRangeException(nameof(sampleRate));
        double angle=2*Math.PI*Math.Clamp(double.IsFinite(frequency)?frequency:1000,0,sampleRate*.5)/sampleRate;
        double cos=Math.Cos(angle),sin=-Math.Sin(angle),cos2=Math.Cos(2*angle),sin2=-Math.Sin(2*angle);
        double nr=c.B0+c.B1*cos+c.B2*cos2,ni=c.B1*sin+c.B2*sin2,dr=1+c.A1*cos+c.A2*cos2,di=c.A1*sin+c.A2*sin2;
        double numerator=Math.Sqrt(nr*nr+ni*ni),denominator=Math.Max(1e-12,Math.Sqrt(dr*dr+di*di));
        return 20*Math.Log10(Math.Max(1e-12,numerator/denominator));
    }
    public static EqCoefficients[] Build(EqProfile input,int sampleRate)
    {
        var profile=input.Normalize();
        return (profile.BassEnabled?profile.BassBands:Array.Empty<EqBand>()).Concat(profile.Enabled?profile.Bands:Array.Empty<EqBand>())
            .Where(b=>b.Enabled&&b.GainDb!=0).Select(b=>Peaking(b.FrequencyHz,b.GainDb,b.Q,sampleRate)).ToArray();
    }
    public static double AutoPreampDb(ReadOnlySpan<EqCoefficients> filters,int sampleRate)
    {
        if(filters.Length==0)return -1;
        double peak=0,max=sampleRate*.49;
        for(int step=0;step<=512;step++)
        {
            double frequency=10*Math.Pow(max/10,step/512d),db=0;
            foreach(var c in filters)db+=MagnitudeDb(c,frequency,sampleRate);
            peak=Math.Max(peak,db);
        }
        return -(peak+1);
    }
    public static double PreampDb(EqProfile profile,ReadOnlySpan<EqCoefficients> filters,int sampleRate)=>profile.PreampMode switch
    {"manual"=>profile.ManualPreampDb,"off"=>0,_=>AutoPreampDb(filters,sampleRate)};
    public static double CombinedMagnitude(EqProfile profile,int rate,double frequency)
    {
        var bands=Build(profile,rate);double sum=0;foreach(var c in bands)sum+=MagnitudeDb(c,frequency,rate);return sum;
    }
}

// One processing instance per active local decoded PCM stream. Settings are
// built on the caller's control thread and swapped atomically; the PCM callback
// performs no per-block allocations, no locks and no I/O.
public sealed class ParametricEq
{
    private struct BiquadState{public double Z1,Z2;}
    private sealed class State
    {
        public readonly EqProfile Profile;
        public readonly int Rate,Channels;
        public readonly EqCoefficients[] Filters;
        public readonly BiquadState[] FilterState;
        public readonly double[] BassState;
        public readonly double Preamp,Boost,Ceiling,Release,BassAlpha;
        public readonly bool Limiter;
        public double LimiterGain=1;
        public float BassRms;
        public State(EqProfile input,int rate,int channels)
        {
            if(rate<8000||rate>192000||channels<1||channels>8)throw new ArgumentOutOfRangeException("PCM format.");
            Rate=rate;Channels=channels;Profile=input.Normalize();Filters=EqMath.Build(Profile,rate);
            FilterState=new BiquadState[Filters.Length*channels];BassState=new double[channels];
            Preamp=Math.Pow(10,EqMath.PreampDb(Profile,Filters,rate)/20);Boost=Profile.BoostPercent/100d;
            Limiter=Profile.LimiterMode!="off";
            Ceiling=Math.Pow(10,(Profile.LimiterMode=="on"?-.5:-1)/20);
            Release=Math.Exp(-1/(rate*(Profile.LimiterMode=="on"?.075:.18)));
            BassAlpha=1-Math.Exp(-2*Math.PI*150/rate);
        }
    }
    private State state;
    public ParametricEq(int sampleRate,int channels,EqProfile profile)=>state=new(profile,sampleRate,channels);
    public float BassRms{get{var current=Volatile.Read(ref state);return Volatile.Read(ref current.BassRms);}}
    public double PreampLinear=>Volatile.Read(ref state).Preamp;
    public int ActiveFilters=>Volatile.Read(ref state).Filters.Length;
    public void Update(EqProfile profile)
    {
        var old=Volatile.Read(ref state);
        Interlocked.Exchange(ref state,new State(profile,old.Rate,old.Channels));
    }
    public void Reset()
    {
        var old=Volatile.Read(ref state);
        Interlocked.Exchange(ref state,new State(old.Profile,old.Rate,old.Channels));
    }
    public void Process(Span<float> pcm)
    {
        var s=Volatile.Read(ref state);int channels=s.Channels;
        if(pcm.Length%channels!=0)throw new ArgumentException("Whole PCM frames are required.");
        if(pcm.Length==0)return;
        double bassSquares=0;
        for(int frame=0;frame<pcm.Length;frame+=channels)
        {
            double peak=0;
            for(int ch=0;ch<channels;ch++)
            {
                int i=frame+ch;
                double raw=float.IsFinite(pcm[i])?Math.Clamp(pcm[i],-1f,1f):0;
                double low=s.BassState[ch]+s.BassAlpha*(raw-s.BassState[ch]);
                s.BassState[ch]=low;bassSquares+=low*low;
                double sample=raw*s.Preamp;
                for(int f=0;f<s.Filters.Length;f++)
                {
                    var c=s.Filters[f];
                    ref var z=ref s.FilterState[f*channels+ch];
                    double next=c.B0*sample+z.Z1;
                    z.Z1=c.B1*sample-c.A1*next+z.Z2;z.Z2=c.B2*sample-c.A2*next;
                    sample=next;
                }
                sample*=s.Boost;
                if(!double.IsFinite(sample))sample=0;
                pcm[i]=(float)sample;peak=Math.Max(peak,Math.Abs(sample));
            }
            double target=s.Limiter&&peak>s.Ceiling?s.Ceiling/peak:1;
            if(!s.Limiter)s.LimiterGain=1;
            else if(target<s.LimiterGain)s.LimiterGain=target;
            else s.LimiterGain=target+(s.LimiterGain-target)*s.Release;
            for(int ch=0;ch<channels;ch++)
                pcm[frame+ch]=(float)Math.Clamp(pcm[frame+ch]*s.LimiterGain,-1,.999969482421875);
        }
        Volatile.Write(ref s.BassRms,(float)Math.Sqrt(bassSquares/pcm.Length));
    }
}

public static class EqProfileStore
{
    private const int MaxBytes=64*1024;
    public static EqProfile Read(string path)
    {
        if(!File.Exists(path))return EqProfile.Default();
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length<=0||input.Length>MaxBytes)throw new InvalidDataException("EQ settings size.");
        return (JsonSerializer.Deserialize<EqProfile>(input)??throw new InvalidDataException("EQ settings missing.")).Normalize();
    }
    public static void Save(string path,EqProfile profile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";bool owned=false;
        try
        {
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,profile.Normalize());output.Flush(true);}
            File.Move(temporary,path,true);owned=false;
        }
        finally{if(owned)File.Delete(temporary);}
    }
}


// The playback-route choice is separate from the six-band enable switch.
public sealed record EqPlaybackSettings(bool Active,EqProfile Profile)
{
    public static EqPlaybackSettings Default()=>new(false,EqProfile.Default());
    public EqPlaybackSettings Normalize()=>new(Active,(Profile??EqProfile.Default()).Normalize());
    // Measured skins need decoded PCM, not the user's saved EQ effects.
    public bool WantsPcm(bool visualization)=>Active||visualization;
    public EqProfile PlaybackProfile()=>Active?(Profile??EqProfile.Default()).Normalize():
        EqProfile.Default() with{Enabled=false,BassEnabled=false,PreampMode="off",ManualPreampDb=0,LimiterMode="off",BoostPercent=100};
}
public static class EqPlaybackSettingsStore
{
    private const int MaxBytes=64*1024;
    public static EqPlaybackSettings Read(string path)
    {
        if(!File.Exists(path))return EqPlaybackSettings.Default();
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length<=0||input.Length>MaxBytes)throw new InvalidDataException("EQ settings size.");
        return (JsonSerializer.Deserialize<EqPlaybackSettings>(input)??throw new InvalidDataException("EQ settings missing.")).Normalize();
    }
    public static void Save(string path,EqPlaybackSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";bool owned=false;
        try
        {
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,settings.Normalize());output.Flush(true);}
            File.Move(temporary,path,true);owned=false;
        }
        finally{if(owned)File.Delete(temporary);}
    }
}
