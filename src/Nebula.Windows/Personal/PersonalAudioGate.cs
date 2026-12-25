namespace Nebula.Windows.Personal;

// Android's private media starts muted and requires three deliberate
// confirmations. The Windows version affects only its own player, never
// Windows' global mixer or any other app.
internal sealed class PersonalAudioGate
{
    internal const int Required=3;
    private int _step;
    internal bool Allowed{get;private set;}
    internal int Step=>_step;
    internal void Begin(){Allowed=false;_step=1;}
    internal bool Confirm(bool accept)
    {
        if(!accept||_step==0){Mute();return false;}
        if(_step<Required){_step++;return false;}
        Allowed=true;_step=0;return true;
    }
    internal void Mute(){Allowed=false;_step=0;}
    internal float Volume(double requested)=>Allowed&&double.IsFinite(requested)?(float)Math.Clamp(requested,0,1):0;
}
