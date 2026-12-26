using Microsoft.UI.Xaml;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private MiniPlayerWindow? _radioMini,_musicMini;
    private readonly MiniPlayerTimers _miniTimers=new();
    private readonly DispatcherTimer _miniTicker=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly DispatcherTimer _miniMeterTicker=new(){Interval=TimeSpan.FromMilliseconds(100)};
    private EqLocalPlayback? _miniAnalyzedPlayer;
    private RadioGraphPlayback? _miniAnalyzedRadio;
    private bool _miniClosing,_miniRefreshing;
    private int _miniRadioVersion,_miniRadioShownVersion=-1;
    private List<MusicList>? _miniShownLists;
    private readonly float[] _miniWave=new float[Spectrum24.WaveCount];
    private bool RadioMiniVisible=>_radioMini?.Visible==true;
    private bool MusicMiniVisible=>_musicMini?.Visible==true;

    private void InitializeMiniPlayers()
    {
        _miniTicker.Tick+=(_,_)=>RefreshMiniWindows();
        _miniMeterTicker.Tick+=(_,_)=>ReadMiniMeters();
        _radioFavorites.CollectionChanged+=(_,_)=>{_miniRadioVersion++;RefreshMiniWindows();};
        Closed+=(_,_)=>{_miniClosing=true;_miniTicker.Stop();_miniMeterTicker.Stop();ClearMiniAnalyzers();_miniTimers.Clear();try{_radioMini?.Dispose();}catch(Exception){}try{_musicMini?.Dispose();}catch(Exception){}_radioMini=null;_musicMini=null;};
    }

    private void MiniRadio_Click(object sender,RoutedEventArgs e)=>OpenMini(MiniPlayback.Radio);
    private void MiniMusic_Click(object sender,RoutedEventArgs e)=>OpenMini(MiniPlayback.Music);

    private void OpenMini(MiniPlayback mode)
    {
        if(_miniClosing)return;
        var old=mode==MiniPlayback.Radio?_radioMini:_musicMini;
        if(old!=null){old.Open();RefreshMiniWindows();return;}
        var widget=new MiniPlayerWindow(mode,key=>_resources.GetString(key),RootLayout.FlowDirection);
        if(mode==MiniPlayback.Radio){_radioMini=widget;_miniRadioShownVersion=-1;}
        else{_musicMini=widget;_miniShownLists=null;}
        widget.Changed+=RefreshMiniWindows;
        widget.Closed+=()=>
        {
            if(mode==MiniPlayback.Radio&&ReferenceEquals(_radioMini,widget)){_radioMini=null;_miniRadioShownVersion=-1;SyncRadioLogo();}
            if(mode==MiniPlayback.Music&&ReferenceEquals(_musicMini,widget)){_musicMini=null;_miniShownLists=null;if(!_musicPage)ClearMusicCover();}
            if(!_miniClosing)RefreshMiniWindows();
        };
        widget.PlayPause+=()=>
        {
            if(_miniClosing)return;
            if(mode==MiniPlayback.Radio)ToggleRadioPlayback();else ToggleMiniMusic();
            RefreshMiniWindows();
        };
        widget.Stop+=()=>{if(_miniClosing)return;if(mode==MiniPlayback.Radio)StopRadio();else StopMusic();RefreshMiniWindows();};
        widget.Previous+=()=>{if(!_miniClosing)MusicPrevious_Click(this,null!);RefreshMiniWindows();};
        widget.Next+=()=>{if(!_miniClosing)MusicNext_Click(this,null!);RefreshMiniWindows();};
        widget.Pick+=key=>
        {
            if(_miniClosing)return;
            if(mode==MiniPlayback.Radio)
            {
                if(_radioFavorites.FirstOrDefault(f=>string.Equals(f.Url,key,StringComparison.OrdinalIgnoreCase)) is {} station)PlayStation(station);
            }
            else PlayMiniPlaylist(key);
            RefreshMiniWindows();
        };
        widget.VolumeChanged+=value=>
        {
            if(_miniClosing||!double.IsFinite(value))return;
            if(mode==MiniPlayback.Music)MusicVolume.Value=Math.Clamp(value,0,100);
            else RadioVolume.Value=Math.Clamp(value,0,100);
        };
        if(mode==MiniPlayback.Music)widget.SeekRequested+=(generation,target)=>
        {
            if(_miniClosing||_musicClosing||generation!=_musicGeneration||_queue.Current==null)return;
            SeekMusicTo(target);RefreshMiniWindows();
        };
        widget.SetTimer+=minutes=>{if(_miniClosing)return;_miniTimers.Start(mode,minutes,DateTimeOffset.Now);RefreshMiniWindows();};
        widget.CancelTimer+=()=>{_miniTimers.Cancel(mode);RefreshMiniWindows();};
        widget.ExtendTimer+=minutes=>{_miniTimers.Extend(mode,minutes,DateTimeOffset.Now);RefreshMiniWindows();};
        widget.Open();RefreshMiniWindows();
        if(mode==MiniPlayback.Music)_=LoadMiniMusicAsync();
    }

    private async Task LoadMiniMusicAsync()
    {
        await EnsureMusicLibraryAsync();RefreshMiniWindows();
    }

    private void PlayMiniPlaylist(string name)
    {
        if(_musicClosing||_musicLoading||!_musicLoaded)return;
        var list=_music.Lists.FirstOrDefault(x=>string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase));
        if(list==null)return;
        var songs=_music.Filter("",5,null,list).DistinctBy(x=>x.File,StringComparer.OrdinalIgnoreCase).ToList();
        if(songs.Count>0)StartMusicQueue(songs,songs[0]);
    }

    private bool MiniMusicPlaying()
    {
        try{return _musicEqPlayer is {} eq?eq.IsPlaying:_musicPlayer?.PlaybackSession.PlaybackState==MediaPlaybackState.Playing;}
        catch(Exception){return false;}
    }

    private void ToggleMiniMusic()
    {
        if(_musicClosing||_musicLoading||_queue.Current==null)return;
        MusicTransportToggle_Click(this,null!);
    }

    private void SetMiniAnalyzedPlayer(EqLocalPlayback? desired)
    {
        if(ReferenceEquals(desired,_miniAnalyzedPlayer))return;
        var prior=_miniAnalyzedPlayer;_miniAnalyzedPlayer=null;
        if(prior!=null&&!ReferenceEquals(prior,_cockpitAnalyzedPlayer))try{prior.EnableSpectrum(false);}catch(Exception){}
        if(desired!=null)
        {
            try{if(!ReferenceEquals(desired,_cockpitAnalyzedPlayer))desired.EnableSpectrum(true);_miniAnalyzedPlayer=desired;}
            catch(Exception){}
        }
    }

    private void SetMiniAnalyzedRadio(RadioGraphPlayback? desired)
    {
        if(ReferenceEquals(desired,_miniAnalyzedRadio))return;
        var prior=_miniAnalyzedRadio;_miniAnalyzedRadio=null;
        if(prior!=null&&!ReferenceEquals(prior,_cockpitAnalyzedRadio))try{prior.EnableAnalysis(false);}catch(Exception){}
        if(desired!=null)
        {
            try{if(!ReferenceEquals(desired,_cockpitAnalyzedRadio))desired.EnableAnalysis(true);_miniAnalyzedRadio=desired;}
            catch(Exception){}
        }
    }

    private void ClearMiniAnalyzers()
    {
        SetMiniAnalyzedPlayer(null);SetMiniAnalyzedRadio(null);
    }

    private void SyncMiniAnalyzers()
    {
        SetMiniAnalyzedPlayer(MiniPlayerLayout.NeedsMeter(MusicMiniVisible,MiniMusicPlaying())?_musicEqPlayer:null);
        SetMiniAnalyzedRadio(MiniPlayerLayout.NeedsMeter(RadioMiniVisible,RadioActuallyPlaying())?_radioGraph:null);
        if(_miniAnalyzedPlayer!=null||_miniAnalyzedRadio!=null)
        {if(!_miniMeterTicker.IsEnabled)_miniMeterTicker.Start();}
        else _miniMeterTicker.Stop();
    }

    private double? MiniMusicSignal()
    {
        if(_miniAnalyzedPlayer is not {} eq||!ReferenceEquals(eq,_musicEqPlayer)||!eq.IsPlaying)return null;
        try
        {
            if(eq.TryCopyRetro(_miniWave,out float first,out float second,out int channels)&&channels>0)
                return Math.Max(first,channels>1?second:0);
        }
        catch(Exception){}
        return null;
    }

    private double? MiniRadioSignal()
    {
        if(_miniAnalyzedRadio is not {} graph||!ReferenceEquals(graph,_radioGraph)||!graph.IsPlaying)return null;
        try
        {
            if(graph.TryCopyRetro(_miniWave,out float first,out float second,out int channels)&&channels>0)
                return Math.Max(first,channels>1?second:0);
        }
        catch(Exception){}
        return null;
    }

    private void ReadMiniMeters()
    {
        if(_miniClosing){_miniMeterTicker.Stop();return;}
        SyncMiniAnalyzers();
        if(MusicMiniVisible)_musicMini?.RenderMeter(MiniMusicSignal());
        if(RadioMiniVisible)_radioMini?.RenderMeter(MiniRadioSignal());
    }

    private void RefreshMiniWindows()
    {
        if(_miniClosing||_miniRefreshing)return;
        _miniRefreshing=true;
        try
        {
            // The mini requests the same neutral PCM route as a measured skin.
            // A minimized/closed mini releases its route request; the cockpit
            // and user EQ can retain theirs independently.
            SetMusicMiniAnalysis(MusicMiniVisible);
            SetRadioMiniAnalysis(RadioMiniVisible);
            var now=DateTimeOffset.Now;
            if(_miniTimers.TakeExpired(MiniPlayback.Radio,now))StopRadio();
            if(_miniTimers.TakeExpired(MiniPlayback.Music,now))StopMusic();
            SyncMiniAnalyzers();
            if(_radioMini is {} radio&&radio.Visible)
            {
                if(_miniRadioShownVersion!=_miniRadioVersion)
                {
                    radio.SetChoices(_radioFavorites.Select(s=>new MiniPlayerChoice(s.Url,s.Name)).ToArray());_miniRadioShownVersion=_miniRadioVersion;
                }
                SyncRadioLogo();
                radio.Render(_currentStation?.Name??_resources.GetString("CockpitSelectStation"),RadioCurrentDetails.Text,
                    RadioPlaybackStatus.Text,_currentStation!=null,true,_radioIntent.Current.Play,0,0,_radioLogo,_miniTimers.Remaining(MiniPlayback.Radio,now),RadioVolume.Value,MiniRadioSignal());
            }
            else SyncRadioLogo();
            if(_musicMini is {} music&&music.Visible)
            {
                if(!ReferenceEquals(_miniShownLists,_music.Lists))
                {music.SetChoices(_music.Lists.Select(s=>new MiniPlayerChoice(s.Name,s.Name)).ToArray());_miniShownLists=_music.Lists;}
                if(_queue.Current is {} song)RequestMusicCover(song);
                var state=ReadMusicTransport();var current=_queue.Current;
                bool actual=MiniMusicPlaying(),intent=MusicPlaybackIntent(),available=current!=null&&!_musicLoading;
                string status=_musicLoading||intent&&!actual?_resources.GetString("LiveLoading"):
                    actual?_resources.GetString("RadioPlaybackPlaying"):_resources.GetString("RadioPlaybackPaused");
                var signal=MiniMusicSignal();
                music.Render(current?.Title??_resources.GetString("CockpitSelectTrack"),
                    current==null?"":string.Join(" · ",new[]{current.Artist,current.Album}.Where(t=>t.Length>0)),
                    status,available,true,intent,state.Position,state.Duration,MusicCoverImage.Source,_miniTimers.Remaining(MiniPlayback.Music,now),MusicVolume.Value,signal,false,state.CanSeek,_musicGeneration);
            }
            else if(!_musicPage&&_musicCoverFile!=null)ClearMusicCover();
            if(RadioMiniVisible||MusicMiniVisible||_miniTimers.Any){if(!_miniTicker.IsEnabled)_miniTicker.Start();}
            else _miniTicker.Stop();
        }
        finally{_miniRefreshing=false;}
    }
}
