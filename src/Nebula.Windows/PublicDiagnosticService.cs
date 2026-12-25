using System.Threading.Channels;

namespace Nebula.Windows;

// Opt-in, at most one bounded asynchronous worker per settings generation.
// No worker or timer is created when disabled; events only contain enum codes.
internal sealed class PublicDiagnosticService:IDisposable
{
    internal const int QueueLimit=128;
    private sealed class State
    {
        internal readonly DiagnosticOptions Options;
        internal readonly CancellationTokenSource Cancel=new();
        internal readonly Channel<DiagnosticEntry> Queue=Channel.CreateBounded<DiagnosticEntry>(
            new BoundedChannelOptions(QueueLimit){FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true,SingleWriter=false});
        internal Task Worker=Task.CompletedTask;
        internal State(DiagnosticOptions options){Options=options;}
    }
    private readonly PublicDiagnosticLog _store;
    private readonly object _configGate=new();
    private State? _state;
    private DiagnosticOptions _options;
    private Task _lastWorker=Task.CompletedTask;
    private bool _disposed;

    internal PublicDiagnosticService(PublicDiagnosticLog store)
    {
        _store=store;_options=store.LoadOptions();
        Start();
    }
    internal DiagnosticOptions Options{get{lock(_configGate)return _options;}}
    internal bool Record(DiagnosticModule module,DiagnosticCode code)
    {
        var current=Volatile.Read(ref _state);
        if(current==null||!current.Options.Accepts(module)||!Enum.IsDefined(code))return false;
        return current.Queue.Writer.TryWrite(new(DateTimeOffset.UtcNow,module,code));
    }
    internal bool Emergency(DiagnosticModule module,DiagnosticCode code)
    {
        var current=Volatile.Read(ref _state);
        if(current==null||!current.Options.Accepts(module)||!Enum.IsDefined(code))return false;
        try{return _store.Append(new(DateTimeOffset.UtcNow,module,code),current.Cancel.Token,requireOptIn:true);}
        catch(ObjectDisposedException){return false;}
    }
    private void Start()
    {
        if(!_options.Enabled||_options.Modules==0||_disposed)return;
        var state=new State(_options);
        var previous=_lastWorker;
        state.Worker=Task.Run(async()=>
        {
            try
            {
                // A cancelled older worker must finish before the next may write.
                try{await previous;}catch(Exception){}
                await foreach(var entry in state.Queue.Reader.ReadAllAsync(state.Cancel.Token))
                    _store.Append(entry,state.Cancel.Token,requireOptIn:true);
            }
            catch(OperationCanceledException){}
            finally{state.Cancel.Dispose();}
        });
        Volatile.Write(ref _state,state);
    }
    private void Stop()
    {
        var state=Interlocked.Exchange(ref _state,null);
        if(state==null)return;
        state.Queue.Writer.TryComplete();
        try{state.Cancel.Cancel();}catch(ObjectDisposedException){}
        _lastWorker=state.Worker;
    }
    internal void SetOptions(DiagnosticOptions options)
    {
        lock(_configGate)
        {
            ObjectDisposedException.ThrowIf(_disposed,this);
            _store.SaveOptions(options);
            Stop();_options=options;Start();
        }
    }
    internal string Preview()=>_store.Preview();
    internal void Export(string destination)=>_store.Export(destination);
    internal void Clear()
    {
        lock(_configGate)
        {
            ObjectDisposedException.ThrowIf(_disposed,this);
            Stop();
            try{_store.Clear();}
            finally{Start();}
        }
    }
    public void Dispose()
    {
        lock(_configGate)
        {
            _disposed=true;Stop();
        }
    }
    // Intended for synthetic tests/handoffs that may await cleanup; app close remains nonblocking.
    internal Task Completion{get{lock(_configGate)return _state?.Worker??_lastWorker;}}
}
