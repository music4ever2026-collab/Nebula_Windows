namespace Nebula.Windows;

// Owned by the UI thread; callbacks may only use the current lease.
// Clear invalidates the lease before performing any resource release.
internal sealed class LivePlaybackSlot<T> where T:class,IDisposable
{
    internal T? Current {get;private set;}
    internal bool IsCurrent(T value)=>ReferenceEquals(Current,value);
    internal void Own(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if(Current!=null)throw new InvalidOperationException("Release the previous playback first.");
        Current=value;
    }
    internal void Clear()
    {
        var old=Current;
        Current=null;
        old?.Dispose();
    }
}
