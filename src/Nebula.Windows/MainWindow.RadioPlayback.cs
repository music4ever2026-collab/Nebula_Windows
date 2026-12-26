using Microsoft.UI.Xaml;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private readonly RadioRouteState _radioIntent=new();
    private RadioGraphPlayback? _radioGraph;
    private MediaSource? _radioNativeSource;
    private CancellationTokenSource? _radioOpenCancel;
    private Task _radioTransition=Task.CompletedTask;
    private bool _radioClosing,_radioStarting,_nativeRadioOpening,_radioSpectrumFallback,_radioPlaybackFailed;
    private bool _radioSkinAnalysisRequested,_radioMiniAnalysisRequested;
    private bool RadioWantsAnalysis=>_radioSkinAnalysisRequested||_radioMiniAnalysisRequested;
    private double RadioVolumeFraction=>Math.Clamp(RadioVolume.Value/100,0,1);

    private void InitializeRadioRoute()
    {
        RadioVolume.ValueChanged+=(_,_) =>
        {
            if(_radioClosing)return;
            try{if(_radioPlayer is {} player&&Math.Abs(player.Volume-RadioVolumeFraction)>.001)player.Volume=RadioVolumeFraction;
                _radioGraph?.SetVolume(RadioVolumeFraction);}
            catch(Exception){}
            SyncCockpitRadioVolume();
            RefreshMiniWindows();
        };
        Closed+=(_,_)=>
        {
            _radioClosing=true;StopRadio();
        };
    }

    private bool RadioActuallyPlaying()
    {
        if(_radioGraph!=null)return _radioGraph.IsPlaying;
        try{return _radioPlayer?.PlaybackSession.PlaybackState==MediaPlaybackState.Playing;}
        catch(Exception){return false;}
    }

    private void UpdateRadioRouteUi()
    {
        if(_radioClosing)return;
        RadioPlayPauseButton.Content=_resources.GetString(_radioIntent.Current.Play?"RadioPauseButton":_currentStation!=null?"RadioResumeButton":"MusicEqPlay");
        if(_radioPlaybackFailed)RadioPlaybackStatus.Text=_resources.GetString("RadioPlaybackError");
        else if(_radioStarting)RadioPlaybackStatus.Text=_resources.GetString("RadioSpectrumStarting");
        else if(_radioSpectrumFallback)RadioPlaybackStatus.Text=_resources.GetString("RadioSpectrumFallback");
        else if(_nativeRadioOpening&&_radioIntent.Current.Play)RadioPlaybackStatus.Text=_resources.GetString("RadioPlaybackReady");
        else RadioPlaybackStatus.Text=_resources.GetString(_radioIntent.Current.Play?"RadioPlaybackPlaying":_currentStation!=null?"RadioPlaybackPaused":"RadioPlaybackStopped");
        if(_cockpitMode=="radio")RefreshCockpit();
    }

    private void ReleaseNativeRadio()
    {
        var source=_radioNativeSource;_radioNativeSource=null;
        var player=_radioPlayer;_radioPlayer=null;_nativeRadioOpening=false;
        if(player!=null)
        {
            try{player.Pause();player.Source=null;}catch(Exception){}
        }
        DetachNativeView(RadioMediaHost,ref _radioMediaView);
        if(player!=null)try{player.Dispose();}catch(Exception){}
        if(source!=null)try{source.Dispose();}catch(Exception){}
    }

    private void ReleaseRadioGraph()
    {
        var graph=_radioGraph;_radioGraph=null;
        if(graph!=null)
        {
            try{graph.Failed-=OnRadioGraphFailed;}catch(Exception){}
            try{graph.Dispose();}catch(Exception){}
        }
    }

    private void RequestRadioRoute(bool graph,bool play)
    {
        var request=_radioIntent.Change(graph,play);
        var previous=_radioTransition;
        var old=_radioOpenCancel;_radioOpenCancel=null;
        try{old?.Cancel();}catch(ObjectDisposedException){}
        // Stop the previous native or graph output before requesting another
        // decoder. A superseded async open must unwind before a new open.
        ReleaseRadioGraph();ReleaseNativeRadio();
        _radioSpectrumFallback=false;_radioPlaybackFailed=false;_radioStarting=graph&&play&&_currentStation!=null&&!_radioClosing;
        if(play&&!_radioClosing&&_currentStation is {} station)
        {
            RadioErrorText.Text=string.Empty;
            var cancel=new CancellationTokenSource();_radioOpenCancel=cancel;
            _radioTransition=OpenRadioRouteAsync(previous,request,station,cancel);
        }
        else _radioTransition=previous;
        UpdateRadioRouteUi();
    }

    private bool RadioRequestCurrent(RadioRouteRequest request,RadioStation station)=>
        !_radioClosing&&_radioIntent.CanStart(request)&&ReferenceEquals(station,_currentStation);

    private async Task OpenRadioRouteAsync(Task previous,RadioRouteRequest request,RadioStation station,CancellationTokenSource cancel)
    {
        RadioGraphPlayback? candidate=null;
        try
        {
            try{await previous;}catch(Exception){}
            if(!RadioRequestCurrent(request,station)||cancel.IsCancellationRequested)return;
            if(!Uri.TryCreate(station.Url,UriKind.Absolute,out var uri)||uri.Scheme is not ("http" or "https"))
                throw new InvalidDataException("Invalid radio station URI.");
            if(request.Graph)
            {
                candidate=await RadioGraphPlayback.OpenAsync(uri,cancel.Token);
                if(!RadioRequestCurrent(request,station)||cancel.IsCancellationRequested)return;
                candidate.SetVolume(RadioVolumeFraction);
                candidate.Failed+=OnRadioGraphFailed;
                _radioGraph=candidate;candidate=null;
                _radioGraph.Play();LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Ready);
            }
            else StartNativeRadio(uri);
            _radioStarting=false;UpdateRadioRouteUi();
        }
        catch(Exception)
        {
            if(RadioRequestCurrent(request,station)&&!cancel.IsCancellationRequested)
            {
                _radioStarting=false;
                if(request.Graph)
                {
                    ReleaseRadioGraph();candidate?.Dispose();candidate=null;
                    // One fallback only. Generation advances, so delayed
                    // graph callbacks cannot restart a stopped station.
                    LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Fallback);
                    _radioIntent.Change(false,true);_radioSpectrumFallback=true;
                    try{StartNativeRadio(new Uri(station.Url));UpdateRadioRouteUi();}
                    catch(Exception){RadioOpenFailed();}
                }
                else RadioOpenFailed();
            }
        }
        finally
        {
            candidate?.Dispose();
            if(ReferenceEquals(_radioOpenCancel,cancel))_radioOpenCancel=null;
            cancel.Dispose();
        }
    }

    private void StartNativeRadio(Uri uri)
    {
        if(_radioClosing)return;
        ReleaseNativeRadio();
        var player=new MediaPlayer{AutoPlay=false,Volume=RadioVolumeFraction};_radioPlayer=player;_nativeRadioOpening=true;
        var source=MediaSource.CreateFromUri(uri);_radioNativeSource=source;
        AttachNativeView(RadioMediaHost,ref _radioMediaView,player);
        player.MediaOpened+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
        {
            if(_radioClosing||!ReferenceEquals(player,_radioPlayer))return;
            _nativeRadioOpening=false;LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Ready);UpdateRadioRouteUi();
        });
        player.VolumeChanged+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
        {
            if(!_radioClosing&&ReferenceEquals(player,_radioPlayer)&&Math.Abs(RadioVolume.Value-player.Volume*100)>.1)
                RadioVolume.Value=Math.Clamp(player.Volume*100,0,100);
        });
        player.MediaFailed+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
        {
            if(_radioClosing||!ReferenceEquals(player,_radioPlayer))return;
            RadioOpenFailed();
        });
        player.Source=source;player.Play();
    }

    private void RadioOpenFailed()
    {
        LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Failed);
        ReleaseRadioGraph();ReleaseNativeRadio();_radioIntent.Change(false,false);_radioStarting=false;_radioSpectrumFallback=false;_radioPlaybackFailed=true;
        UpdateRadioRouteUi();
        if(!_radioClosing)
        {
            RadioPlaybackStatus.Text=_resources.GetString("RadioPlaybackError");
            RadioErrorText.Text=_resources.GetString("RadioPlaybackError");
        }
    }

    private void OnRadioGraphFailed(object? sender,EventArgs args)
    {
        if(sender is not RadioGraphPlayback failed)return;
        DispatcherQueue.TryEnqueue(()=>
        {
            if(_radioClosing||!ReferenceEquals(failed,_radioGraph)||!_radioIntent.Current.Graph)return;
            bool play=_radioIntent.Current.Play;
            LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Fallback);
            RequestRadioRoute(false,play);
            if(!_radioPlaybackFailed)_radioSpectrumFallback=true;UpdateRadioRouteUi();
        });
    }

    private void ToggleRadioPlayback()
    {
        if(_radioClosing||_currentStation==null)return;
        bool graph=_radioIntent.Current.Graph;
        if(_radioIntent.Current.Play)
        {
            // If open is pending, cancellation also prevents autoplay.
            if(_radioOpenCancel!=null){RequestRadioRoute(graph,false);return;}
            _radioIntent.Change(graph,false);
            try
            {
                if(_radioGraph!=null)_radioGraph.Pause();
                else _radioPlayer?.Pause();
            }
            catch(Exception){RequestRadioRoute(graph,false);}
            UpdateRadioRouteUi();
        }
        else
        {
            if(_ringingAlarm!=null)StopAlarm();
            StopMusic();StopDivx();if(_liveStation!=null)StopLive();
            try
            {
                if(graph&&_radioGraph!=null){_radioIntent.Change(true,true);_radioGraph.Play();UpdateRadioRouteUi();}
                else if(!graph&&_radioPlayer!=null&&_radioNativeSource!=null){_radioIntent.Change(false,true);_radioPlayer.Play();UpdateRadioRouteUi();}
                else RequestRadioRoute(graph,true);
            }
            catch(Exception){RequestRadioRoute(false,true);if(!_radioPlaybackFailed)_radioSpectrumFallback=graph;UpdateRadioRouteUi();}
        }
    }

    private void ToggleRadioSpectrum()
    {
        if(_radioClosing||_currentStation==null||_cockpitMode!="radio"||_cockpitSkin==null||
            !RadioSkinCatalog.UsesSpectrum(_cockpitSkin.Skin))return;
        _radioSkinAnalysisRequested=!_radioIntent.Current.Graph;
        RequestRadioRoute(RadioWantsAnalysis,_radioIntent.Current.Play);
    }

    private void SetRadioSkinAnalysis(bool enabled)
    {
        if(_radioClosing||_cockpitClosing)return;
        _radioSkinAnalysisRequested=enabled;
        if(!enabled){LeaveRadioSpectrum();return;}
        // Explicit skin selection only; a failing network codec falls back to
        // the native player once, never a repeated refresh-timer reconnect.
        if(_currentStation!=null&&!_radioIntent.Current.Graph)
            RequestRadioRoute(true,_radioIntent.Current.Play);
    }

    private void SetRadioMiniAnalysis(bool enabled)
    {
        if(_radioMiniAnalysisRequested==enabled)return;
        bool before=RadioWantsAnalysis;_radioMiniAnalysisRequested=enabled;
        if(_radioClosing||_cockpitClosing||before==RadioWantsAnalysis||_currentStation==null)return;
        if(RadioWantsAnalysis!=_radioIntent.Current.Graph)
            RequestRadioRoute(RadioWantsAnalysis,_radioIntent.Current.Play);
    }

    private void LeaveRadioSpectrum()
    {
        _radioSkinAnalysisRequested=false;
        if(RadioWantsAnalysis||!_radioIntent.Current.Graph)return;
        // Preserve the station and play/pause intent; only release the graph
        // when neither compact nor cockpit meter requires it.
        RequestRadioRoute(false,_radioIntent.Current.Play&&!_radioClosing&&!_cockpitClosing);
    }
}
