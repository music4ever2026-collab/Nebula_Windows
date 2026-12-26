using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private Guid _musicSessionId;
    private MusicProgress _musicProgress=MusicProgress.Default;
    private MusicProgress? _musicLastWritten;
    private long _musicResumePosition;
    private bool _musicRestoringOptions,_musicOpened,_musicOptionsReady,_musicSessionResolved,_musicSeekPending,_musicQueueDialogOpen;
    private DateTimeOffset _musicSeekUntil;
    private long _musicGeneration;
    private Song? _musicLoadedSong;
    // An opening native source has not yet reached PlaybackState.Playing.
    // Remember explicit play intent until MediaOpened (or a user cancellation).
    private bool _musicNativePlayPending,_musicNativeWasPlaying;
    private bool MusicPlaybackIntent()
    {
        if(_musicEqPlayer!=null)return _musicEqUserPlaying;
        if(_musicNativePlayPending)return true;
        try{var state=_musicPlayer?.PlaybackSession.PlaybackState;return state==MediaPlaybackState.Playing||state==MediaPlaybackState.Buffering&&_musicNativeWasPlaying;}
        catch(Exception){return false;}
    }
    private void PauseNativeMusic()
    {
        _musicNativePlayPending=false;_musicNativeWasPlaying=false;
        _musicPlayer?.Pause();
        SaveMusicProgress(true);
    }
    private MediaSource? _musicSource;
    private readonly DispatcherTimer _musicCheckpointTimer=new(){Interval=TimeSpan.FromSeconds(15)};
    private readonly DispatcherTimer _musicOptionTimer=new(){Interval=TimeSpan.FromMilliseconds(800)};
    private string MusicSessionPath=>Path.Combine(Path.GetDirectoryName(MusicPath)!,"music-session.json");
    private string MusicProgressPath=>Path.Combine(Path.GetDirectoryName(MusicPath)!,"music-progress.json");
    private void InitializeMusicSession()
    {
        MusicRepeat.ItemsSource=new[]{_resources.GetString("RepeatOff"),_resources.GetString("RepeatAll"),_resources.GetString("RepeatOne")};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(MusicPreviousButton,_resources.GetString("MusicPrevious"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(MusicNextButton,_resources.GetString("MusicNext"));
        ToolTipService.SetToolTip(MusicPreviousButton,_resources.GetString("MusicPrevious"));ToolTipService.SetToolTip(MusicNextButton,_resources.GetString("MusicNext"));
        RestoreMusicPreferencesOnly();
        InitializeMusicEq();
        MusicRepeat.SelectionChanged+=(_,_)=>{if(!_musicRestoringOptions)QueueMusicOptionsSave();};
        MusicVolume.ValueChanged+=(_,_)=>{if(!_musicRestoringOptions){if(_musicPlayer!=null)_musicPlayer.Volume=MusicVolume.Value/100;_musicEqPlayer?.SetVolume(MusicVolume.Value/100);QueueMusicOptionsSave();}};
        _musicCheckpointTimer.Tick+=(_,_)=>SaveMusicProgress();
        _musicOptionTimer.Tick+=(_,_)=>{_musicOptionTimer.Stop();SaveMusicProgress(true);};
        RefreshMusicNowControls();
    }
    private void RestoreMusicPreferencesOnly()
    {
        _musicRestoringOptions=true;
        try
        {
            _musicProgress=MusicPlaybackStore.ReadProgress(MusicProgressPath);
            _musicLastWritten=_musicProgress;
        }
        catch(Exception){_musicProgress=MusicProgress.Default;MusicMessage.Text=_resources.GetString("MusicStateError");}
        MusicRepeat.SelectedIndex=_musicProgress.Repeat;MusicShuffle.IsChecked=_musicProgress.Shuffle;
        MusicVolume.Value=_musicProgress.Volume*100;
        _musicRestoringOptions=false;_musicOptionsReady=true;
    }
    private async Task RestoreMusicSessionAsync()
    {
        if(_musicClosing||!_musicCanSave)return;
        try
        {
            var session=await Task.Run(()=>MusicPlaybackStore.ReadSession(MusicSessionPath),_liveLifetime.Token);
            if(_musicClosing)return;
            if(session==null){_musicSessionResolved=true;return;}
            var songs=_music.Songs.ToArray();
            var available=await Task.Run(()=>
            {
                var wanted=session.Original.ToHashSet(StringComparer.OrdinalIgnoreCase);
                var local=new List<Song>();
                foreach(var song in songs)
                {
                    _liveLifetime.Token.ThrowIfCancellationRequested();
                    if(!wanted.Contains(song.File)||song.File.StartsWith(@"\\",StringComparison.Ordinal)||!File.Exists(song.File))continue;
                    try{if((File.GetAttributes(song.File)&FileAttributes.ReparsePoint)==0)local.Add(song);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                return local;
            },_liveLifetime.Token);
            if(_musicClosing||_liveLifetime.IsCancellationRequested)return;
            _musicSessionResolved=true;
            if(!_queue.Restore(session,_musicProgress,available,out _musicResumePosition))return;
            _musicSessionId=session.Id;
            _musicRestoringOptions=true;MusicShuffle.IsChecked=session.Shuffle;_musicRestoringOptions=false;
            RefreshMusicNowControls();
            if(_musicPage)PrepareMusicCurrent(false,_musicResumePosition);
            MusicMessage.Text=_resources.GetString("MusicRestored");
        }
        catch(OperationCanceledException){}
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("MusicStateError");}
    }
    private void QueueMusicOptionsSave()
    {
        if(_musicClosing||!_musicOptionsReady)return;
        _musicOptionTimer.Stop();_musicOptionTimer.Start();
    }
    private long ActualMusicPosition()
    {
        if(_musicEqPlayer is {} eq&&_musicLoadedSong is {} eqSong&&_queue.Current is {} eqCurrent&&string.Equals(eqSong.File,eqCurrent.File,StringComparison.OrdinalIgnoreCase))
            return MusicProgress.ClampPosition(eq.PositionMs,eq.DurationMs);
        if(_musicSeekPending){if(DateTimeOffset.UtcNow<_musicSeekUntil)return _musicResumePosition;_musicSeekPending=false;}
        if(_musicOpened&&_musicPlayer is {} player&&_musicLoadedSong is {} current&&_queue.Current is {} queued&&
            string.Equals(current.File,queued.File,StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var session=player.PlaybackSession;
                return MusicProgress.ClampPosition((long)session.Position.TotalMilliseconds,(long)session.NaturalDuration.TotalMilliseconds);
            }
            catch(Exception){}
        }
        return _musicResumePosition;
    }
    private void SaveMusicProgress(bool force=false)
    {
        if(!_musicOptionsReady||_musicClosing)return;
        if(_musicSessionResolved)_musicResumePosition=ActualMusicPosition();
        var current=_queue.Current;
        // A radio/TV action before first opening Music must not erase the
        // earlier session's checkpoint. Only update user options until resolved.
        var proposed=(_musicSessionResolved&&!_musicTemporaryQueue
            ?new MusicProgress(_musicSessionId,_musicSessionId!=Guid.Empty?current?.File:null,_musicResumePosition,MusicRepeat.SelectedIndex,MusicVolume.Value/100,MusicShuffle.IsChecked==true)
            :_musicProgress.WithOptions(MusicRepeat.SelectedIndex,MusicVolume.Value/100,MusicShuffle.IsChecked==true)).Normalize();
        if(_musicLastWritten is {} old&&old.SessionId==proposed.SessionId&&old.File==proposed.File&&old.Repeat==proposed.Repeat&&
            old.Volume==proposed.Volume&&old.Shuffle==proposed.Shuffle&&Math.Abs(old.PositionMs-proposed.PositionMs)<(force?1:5000))return;
        try{MusicPlaybackStore.SaveProgress(MusicProgressPath,proposed);_musicLastWritten=_musicProgress=proposed;}
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("MusicStateError");}
    }
    private void PersistMusicQueue()
    {
        if(_queue.Current==null||_musicTemporaryQueue){SaveMusicProgress(true);return;}
        Guid id=Guid.NewGuid();
        try
        {
            var session=_queue.Snapshot(id,MusicShuffle.IsChecked==true);
            if(session==null)return;
            MusicPlaybackStore.SaveSession(MusicSessionPath,session);_musicSessionId=id;_musicLastWritten=null;
            SaveMusicProgress(true);
        }
        catch(Exception){_musicSessionId=Guid.Empty;MusicMessage.Text=_resources.GetString("MusicStateError");}
    }
    private void PrepareMusicCurrent(bool play,long resume,bool bypassEq=false,bool prepareEqPaused=false)
    {
        if(_musicClosing||_queue.Current is not {} song)return;
        if(play)LogDiagnostic(DiagnosticModule.Music,DiagnosticCode.Started);
        ReleaseMusicPlayer(keepNativeView:true);
        _musicEqFallback=bypassEq&&MusicWantsPcm;
        _musicResumePosition=MusicProgress.ClampPosition(resume,song.Seconds*1000);
        _musicLoadedSong=song;_musicActive=true;_musicOpened=false;
        long generation=++_musicGeneration;
        try
        {
            if(!MusicLibrary.ValidTrack(song)||!File.Exists(song.File)||(File.GetAttributes(song.File)&FileAttributes.ReparsePoint)!=0)
                throw new FileNotFoundException();
            if(MusicWantsPcm&&!bypassEq)
            {
                // Restore the queue and offset without opening an audio endpoint.
                if(!play&&!prepareEqPaused){DetachNativeView(MusicMediaHost,ref _musicMediaView);_musicActive=false;_musicLoadedSong=null;RefreshMusicNowControls();return;}
                if(TryPrepareEq(song,generation,play)){DetachNativeView(MusicMediaHost,ref _musicMediaView);if(ShowMusicArtwork)RequestMusicCover(song);RefreshMusicNowControls();SaveMusicProgress(true);return;}
                _musicEqFallback=true;LogDiagnostic(DiagnosticModule.Music,DiagnosticCode.Fallback);
            }
            var player=new MediaPlayer{AutoPlay=false,Volume=Math.Clamp(MusicVolume.Value/100,0,1)};
            _musicPlayer=player;_musicNativePlayPending=play;var source=MediaSource.CreateFromUri(new Uri(song.File));_musicSource=source;
            AttachNativeView(MusicMediaHost,ref _musicMediaView,player);
            player.MediaOpened+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(!MusicPlayerCurrent(player,generation))return;
                try
                {
                    var session=player.PlaybackSession;
                    if(_musicResumePosition>0&&session.CanSeek)
                    {
                        _musicResumePosition=MusicProgress.ClampPosition(_musicResumePosition,(long)session.NaturalDuration.TotalMilliseconds);
                        _musicSeekPending=true;_musicSeekUntil=DateTimeOffset.UtcNow.AddSeconds(3);
                        session.Position=TimeSpan.FromMilliseconds(_musicResumePosition);
                    }
                    else _musicResumePosition=0;
                    _musicOpened=true;
                    bool start=_musicNativePlayPending;_musicNativePlayPending=false;
                    if(start){MakeMusicExclusive();_musicNativeWasPlaying=true;player.Play();}
                    SaveMusicProgress(true);
                }
                catch(Exception){MusicMessage.Text=_resources.GetString("RadioPlaybackError");}
            });
            player.MediaEnded+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(!MusicPlayerCurrent(player,generation))return;
                _musicResumePosition=0;
                if(_musicActive&&_queue.Move(1,MusicRepeat.SelectedIndex,true))PlayCurrentSong();
                else{ReleaseMusicPlayer();SaveMusicProgress(true);RefreshMusicNowControls();}
            });
            player.MediaFailed+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(!MusicPlayerCurrent(player,generation))return;
                LogDiagnostic(DiagnosticModule.Music,DiagnosticCode.Failed);
                SaveMusicProgress(true);ReleaseMusicPlayer();RefreshMusicNowControls();MusicMessage.Text=_resources.GetString("RadioPlaybackError");
            });
            player.VolumeChanged+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(!MusicPlayerCurrent(player,generation))return;
                if(Math.Abs(MusicVolume.Value-player.Volume*100)>0.1)
                {_musicRestoringOptions=true;MusicVolume.Value=Math.Clamp(player.Volume*100,0,100);_musicRestoringOptions=false;QueueMusicOptionsSave();}
            });
            player.PlaybackSession.PlaybackStateChanged+=(session,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(!MusicPlayerCurrent(player,generation))return;
                try
                {
                    if(session.PlaybackState==MediaPlaybackState.Playing)
                    {
                        _musicNativeWasPlaying=true;MakeMusicExclusive();
                        if(!_musicCheckpointTimer.IsEnabled)_musicCheckpointTimer.Start();
                    }
                    else
                    {
                        _musicCheckpointTimer.Stop();
                        if(_musicOpened&&session.PlaybackState==MediaPlaybackState.Paused){_musicNativeWasPlaying=false;SaveMusicProgress(true);}
                    }
                }
                catch(Exception){}
            });
            player.PlaybackSession.SeekCompleted+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {if(MusicPlayerCurrent(player,generation)&&_musicOpened){_musicSeekPending=false;QueueMusicOptionsSave();}});
            // Only explicit user navigation/Play invokes playback after MediaOpened.
            player.Source=source;
            if(ShowMusicArtwork)RequestMusicCover(song);
            RefreshMusicNowControls();SaveMusicProgress(true);
        }
        catch(Exception)
        {ReleaseMusicPlayer();RefreshMusicNowControls();MusicMessage.Text=_resources.GetString("RadioPlaybackError");}
    }
    private bool MusicPlayerCurrent(MediaPlayer player,long generation)=>!_musicClosing&&_musicPlayer==player&&generation==_musicGeneration;
    private void MakeMusicExclusive()
    {
        if(_ringingAlarm!=null)StopAlarm();
        StopRadio();StopDivx();if(_liveStation!=null)StopLive();
    }
    private void ReleaseMusicPlayer(bool keepNativeView=false)
    {
        ++_musicGeneration;_musicCheckpointTimer.Stop();
        ReleaseMusicEq();
        var player=_musicPlayer;var source=_musicSource;
        _musicPlayer=null;_musicNativePlayPending=false;_musicNativeWasPlaying=false;_musicSource=null;_musicLoadedSong=null;_musicActive=false;_musicOpened=false;_musicSeekPending=false;
        if(player!=null)
        {
            try{player.Pause();}catch(Exception){}
            try{player.Source=null;}catch(Exception){}
        }
        DetachNativeView(MusicMediaHost,ref _musicMediaView,keepNativeView);
        if(player!=null)try{player.Dispose();}catch(Exception){}
        if(source!=null)try{source.Dispose();}catch(Exception){}
    }
    private void RefreshMusicNowControls()
    {
        if(_musicClosing||MusicResumeButton==null||MusicQueueButton==null||MusicNowFavorite==null)return;
        var current=_queue.Current;
        MusicResumeButton.IsEnabled=current!=null||_tracks.Count>0;
        MusicResumeButton.Content=_resources.GetString(MusicPlaybackIntent()?"MusicEqPause":"MusicEqPlay");
        MusicQueueButton.IsEnabled=MusicPreviousButton.IsEnabled=MusicNextButton.IsEnabled=current!=null;
        MusicStopButton.IsEnabled=_musicActive||_musicPlayer!=null||_musicEqPlayer!=null||_musicDirectOpening;
        MusicNowFavorite.IsEnabled=current!=null&&!_musicTemporaryQueue&&_musicCanSave&&!_musicCommitBusy&&_musicScan==null&&!_musicPlaylistPicking;
        bool favorite=current!=null&&_music.Favorites.Contains(current.File,StringComparer.OrdinalIgnoreCase);
        MusicNowFavorite.Content=_resources.GetString(favorite?"MusicNowUnfavorite":"MusicNowFavoriteLabel");
        MusicNow.Text=current?.ToString()??"";
        RefreshMusicEqControls();
    }
    private void MusicTransportToggle_Click(object sender,RoutedEventArgs e)
    {
        if(_musicClosing)return;
        if(_queue.Current==null){MusicPlay_Click(sender,e);return;}
        if(_musicEqPlayer!=null)MusicEqPlayPause_Click(sender,e);
        else if(MusicPlaybackIntent()&&_musicPlayer!=null)
        {
            try{PauseNativeMusic();}catch(Exception){MusicMessage.Text=_resources.GetString("RadioPlaybackError");}
        }
        else MusicResume_Click(sender,e);
        RefreshMusicNowControls();
    }

    private void MusicStop_Click(object sender,RoutedEventArgs e)=>StopMusic();

    private void MusicResume_Click(object sender,RoutedEventArgs e)
    {
        if(_queue.Current==null||_musicClosing)return;
        try
        {
            if(_musicEqPlayer is {} eq){StartEqPlayback(eq);}
            else if(_musicPlayer is {} player)
            {
                if(MusicWantsPcm&&!_musicEqFallback){PrepareMusicCurrent(true,ActualMusicPosition());return;}
                if(!_musicOpened){_musicNativePlayPending=true;return;}
                MakeMusicExclusive();_musicNativeWasPlaying=true;player.Play();
            }
            else PrepareMusicCurrent(true,_musicResumePosition);
        }
        catch(Exception)
        {
            if(_musicEqPlayer!=null)PrepareMusicCurrent(true,ActualMusicPosition(),true);
            else MusicMessage.Text=_resources.GetString("RadioPlaybackError");
        }
    }
    private async void MusicQueue_Click(object sender,RoutedEventArgs e)
    {
        if(_queue.Current==null||_musicClosing||_musicQueueDialogOpen)return;
        _musicQueueDialogOpen=true;
        try
        {
            Song? chosen=null;
            var list=new ListView{ItemsSource=_queue.Order.ToArray(),SelectionMode=ListViewSelectionMode.Single,IsItemClickEnabled=true,MaxHeight=420};
            list.SelectedItem=_queue.Current;
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("MusicQueueTitle"),Content=list,CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close};
            list.ItemClick+=(_,args)=>{if(args.ClickedItem is Song song){chosen=song;dialog.Hide();}};
            await dialog.ShowAsync();
            if(chosen!=null&&!_musicClosing&&_queue.Jump(chosen.File)){_musicResumePosition=0;PlayCurrentSong();}
        }
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("MusicStateError");}
        finally{_musicQueueDialogOpen=false;}
    }
    private async void MusicNowFavorite_Click(object sender,RoutedEventArgs e)
    {
        if(_musicTemporaryQueue||!_musicCanSave||_musicCommitBusy||_musicScan!=null||_musicPlaylistPicking||_queue.Current is not {} song)return;
        var favorites=_music.Favorites.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(!favorites.Remove(song.File))favorites.Add(song.File);
        await CommitMusicAsync(_music with{Favorites=favorites.ToList()},MusicMode.SelectedIndex);
        RefreshMusicNowControls();
    }
}
