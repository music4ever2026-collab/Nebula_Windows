using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Media;
using Windows.Media.Audio;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Render;

namespace Nebula.Windows;

// Optional, explicitly selected radio path. Exactly one MediaSource goes to
// speakers AND our own internal frame sink. This is not device or loopback
// recording. Opening prepares a stopped graph; only Play starts audio.
internal sealed class RadioGraphPlayback : IDisposable
{
    private readonly AudioGraph graph;
    private readonly MediaSource source;
    private readonly MediaSourceAudioInputNode input;
    private readonly AudioDeviceOutputNode output;
    private readonly AudioFrameOutputNode frames;
    private RadioPcmAnalysis analysis;
    private readonly int channels,rate;
    private int disposed,playing,failed,analysisEnabled=1;
    public bool IsPlaying=>Volatile.Read(ref disposed)==0&&Volatile.Read(ref failed)==0&&Volatile.Read(ref playing)!=0;
    public event EventHandler? Failed;

    private RadioGraphPlayback(AudioGraph graph,MediaSource source,MediaSourceAudioInputNode input,
        AudioDeviceOutputNode output,AudioFrameOutputNode frames,int sampleRate,int channelCount)
    {
        this.graph=graph;this.source=source;this.input=input;this.output=output;this.frames=frames;
        rate=sampleRate;channels=channelCount;analysis=new(rate,channels);
        graph.QuantumStarted+=OnQuantumStarted;
        graph.UnrecoverableErrorOccurred+=OnGraphError;
        input.MediaSourceCompleted+=OnSourceEnded;
    }

    public static async Task<RadioGraphPlayback> OpenAsync(Uri uri,CancellationToken cancel)
    {
        if(!uri.IsAbsoluteUri||uri.Scheme is not ("http" or "https"))throw new ArgumentException("Radio stream must be HTTP(S).");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));var token=deadline.Token;
        AudioGraph? graph=null;
        MediaSource? source=null;
        MediaSourceAudioInputNode? input=null;
        AudioDeviceOutputNode? output=null;
        AudioFrameOutputNode? frames=null;
        try
        {
            token.ThrowIfCancellationRequested();
            var graphResult=await AudioGraph.CreateAsync(new AudioGraphSettings(AudioRenderCategory.Media)).AsTask(token);
            if(graphResult.Status!=AudioGraphCreationStatus.Success)throw new InvalidOperationException("Radio graph unavailable.");
            graph=graphResult.Graph;token.ThrowIfCancellationRequested();
            var deviceResult=await graph.CreateDeviceOutputNodeAsync().AsTask(token);
            if(deviceResult.Status!=AudioDeviceNodeCreationStatus.Success)throw new InvalidOperationException("Radio endpoint unavailable.");
            output=deviceResult.DeviceOutputNode;token.ThrowIfCancellationRequested();
            // The graph uses the endpoint rate. Explicit 32-bit float output
            // for analysis; never cast integer samples to float.
            var rate=graph.EncodingProperties.SampleRate;
            var channels=Math.Clamp(graph.EncodingProperties.ChannelCount,1u,8u);
            if(rate<8000||rate>192000)throw new NotSupportedException("Radio sampling rate.");
            var format=AudioEncodingProperties.CreatePcm(rate,channels,32);
            format.Subtype=MediaEncodingSubtypes.Float;
            frames=graph.CreateFrameOutputNode(format);
            var actual=frames.EncodingProperties;
            if(actual.Subtype!=MediaEncodingSubtypes.Float||actual.BitsPerSample!=32||
                actual.SampleRate!=rate||actual.ChannelCount!=channels)
                throw new NotSupportedException("Radio float PCM unavailable.");
            source=MediaSource.CreateFromUri(uri);
            var inputResult=await graph.CreateMediaSourceAudioInputNodeAsync(source).AsTask(token);
            if(inputResult.Status!=MediaSourceAudioInputNodeCreationStatus.Success)
                throw new NotSupportedException("Radio stream unavailable for PCM graph.");
            input=inputResult.Node;token.ThrowIfCancellationRequested();
            input.AddOutgoingConnection(output);input.AddOutgoingConnection(frames);
            return new(graph,source,input,output,frames,(int)rate,(int)channels);
        }
        catch
        {
            Close(graph,input,output,frames,source);throw;
        }
    }

    public void Play()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed)!=0,this);
        if(Volatile.Read(ref failed)!=0)throw new InvalidOperationException("Radio graph failed.");
        if(Interlocked.Exchange(ref playing,1)!=0)return;
        Interlocked.Exchange(ref analysis,new RadioPcmAnalysis(rate,channels));
        try{graph.Start();}
        catch{Interlocked.Exchange(ref playing,0);throw;}
    }

    public void Pause()
    {
        if(Volatile.Read(ref disposed)!=0)return;
        Interlocked.Exchange(ref playing,0);graph.Stop();Volatile.Read(ref analysis).Invalidate();
    }

    public void SetVolume(double volume)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed)!=0,this);
        input.OutgoingGain=double.IsFinite(volume)?Math.Clamp(volume,0,1):1;
    }

    public void EnableAnalysis(bool enabled)
    {
        if(enabled)
        {
            if(Volatile.Read(ref analysisEnabled)==0)Interlocked.Exchange(ref analysis,new RadioPcmAnalysis(rate,channels));
            Volatile.Write(ref analysisEnabled,1);
        }
        else{Volatile.Write(ref analysisEnabled,0);Volatile.Read(ref analysis).Invalidate();}
    }

    public bool TryCopySpectrum(Span<float> levels,out float bass)
    {
        if(IsPlaying&&Volatile.Read(ref analysisEnabled)!=0)return Volatile.Read(ref analysis).TryCopy(levels,out bass);
        levels.Clear();bass=0;return false;
    }

    public bool TryCopyRetro(Span<float> waveform,out float first,out float second,out int channelCount)
    {
        if(IsPlaying&&Volatile.Read(ref analysisEnabled)!=0)
            return Volatile.Read(ref analysis).TryCopyRetro(waveform,out first,out second,out channelCount);
        waveform.Clear();first=second=0;channelCount=0;return false;
    }

    private unsafe void OnQuantumStarted(AudioGraph sender,object args)
    {
        if(Volatile.Read(ref disposed)!=0)return;
        try
        {
            // Always drain this internal node so data never accumulates.
            // No audio bytes leave this callback or go to a file.
            using var frame=frames.GetFrame();
            if(Volatile.Read(ref analysisEnabled)==0||Volatile.Read(ref playing)==0||Volatile.Read(ref failed)!=0)return;
            using var buffer=frame.LockBuffer(AudioBufferAccessMode.Read);
            uint length=buffer.Length;
            if(length==0)return;
            using var reference=buffer.CreateReference();
            if(!WindowsRuntimeMarshal.TryGetDataUnsafe(reference,out IntPtr data,out uint capacity)||data==IntPtr.Zero||
                !RadioPcmAnalysis.IsValidFrame(length,capacity,channels,rate))
                throw new InvalidDataException("Invalid graph PCM frame.");
            Volatile.Read(ref analysis).Feed(new ReadOnlySpan<float>(data.ToPointer(),(int)length/sizeof(float)));
            GC.KeepAlive(reference);
        }
        catch(Exception){ReportFailure();}
    }

    private void OnGraphError(AudioGraph sender,AudioGraphUnrecoverableErrorOccurredEventArgs args)=>ReportFailure();
    private void OnSourceEnded(MediaSourceAudioInputNode sender,object args)=>ReportFailure();

    private void ReportFailure()
    {
        if(Volatile.Read(ref disposed)!=0||Interlocked.Exchange(ref failed,1)!=0)return;
        Volatile.Read(ref analysis).Invalidate();
        // Consumers marshal to the owning UI thread; never stop/modify the
        // graph from its synchronous audio-quantum callback.
        try{Failed?.Invoke(this,EventArgs.Empty);}catch(Exception){}
    }

    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        Interlocked.Exchange(ref playing,0);Volatile.Read(ref analysis).Invalidate();
        try{graph.QuantumStarted-=OnQuantumStarted;}catch(Exception){}
        try{graph.UnrecoverableErrorOccurred-=OnGraphError;}catch(Exception){}
        try{input.MediaSourceCompleted-=OnSourceEnded;}catch(Exception){}
        Close(graph,input,output,frames,source);
    }
    private static void Close(AudioGraph? graph,MediaSourceAudioInputNode? input,AudioDeviceOutputNode? output,AudioFrameOutputNode? frames,MediaSource? source)
    {
        try{graph?.Stop();}catch(Exception){}
        try{input?.Dispose();}catch(Exception){}
        try{frames?.Dispose();}catch(Exception){}
        try{output?.Dispose();}catch(Exception){}
        try{graph?.Dispose();}catch(Exception){}
        try{source?.Dispose();}catch(Exception){}
    }
}
