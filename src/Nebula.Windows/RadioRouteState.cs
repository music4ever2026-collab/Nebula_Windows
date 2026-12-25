namespace Nebula.Windows;

public readonly record struct RadioRouteRequest(long Generation,bool Graph,bool Play);

// Owned by the UI thread, not the audio callback. Every user route/play intent
// invalidates an older asynchronous open, including stop and paused selection.
public sealed class RadioRouteState
{
    public RadioRouteRequest Current {get;private set;}
    public RadioRouteRequest Change(bool graph,bool play)=>Current=new(Current.Generation+1,graph,play);
    public bool IsCurrent(RadioRouteRequest request)=>request==Current;
    public bool CanStart(RadioRouteRequest request)=>IsCurrent(request)&&request.Play;
}
