namespace Nebula.Windows;

// UI-thread first-use gate. Reentrant XAML events during initialization
// do not create the same module a second time; failures can be retried.
internal sealed class DeferredSetup
{
    private int _state;
    internal bool IsReady=>_state==2;
    internal bool Ensure(Action initialize)
    {
        if(_state==2)return true;
        if(_state==1)return false;
        _state=1;
        try{initialize();_state=2;return true;}
        catch{_state=0;throw;}
    }
}
