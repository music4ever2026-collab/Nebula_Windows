namespace Nebula.Windows.Personal;

// Matches the existing Android personal Explorer header gesture. It is
// discreet navigation, not a security boundary; the PIN/password is the gate.
internal sealed class PersonalEntryGesture
{
    private int _taps;
    private DateTimeOffset _last;
    internal bool Tap(DateTimeOffset now)
    {
        if(_taps>0&&(now<_last||now-_last>TimeSpan.FromMilliseconds(2200)))Reset();
        _last=now;
        if(++_taps<6)return false;
        Reset();return true;
    }
    internal void Reset(){_taps=0;_last=default;}
}
