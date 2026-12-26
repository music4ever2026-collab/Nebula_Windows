using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private EqPlaybackSettings _musicEqSettings=EqPlaybackSettings.Default();
    private EqLocalPlayback? _musicEqPlayer;
    private bool _musicSkinAnalysisRequested,_musicMiniAnalysisRequested;
    private bool MusicWantsPcm=>_musicEqSettings.WantsPcm(_musicSkinAnalysisRequested||_musicMiniAnalysisRequested);
    private void SetMusicSkinAnalysis(bool enabled)=>SetMusicAnalysis(ref _musicSkinAnalysisRequested,enabled);
    private void SetMusicMiniAnalysis(bool enabled)=>SetMusicAnalysis(ref _musicMiniAnalysisRequested,enabled);
    private void SetMusicAnalysis(ref bool requested,bool enabled)
    {
        if(requested==enabled)return;
        bool before=MusicWantsPcm;
        requested=enabled;
        if(_musicClosing||_cockpitClosing||before==MusicWantsPcm)return;
        if(!MusicWantsPcm&&_musicEqPlayer==null)
        {
            _musicEqFallback=false;RefreshMusicEqControls();return;
        }
        // An idle/restored queue remains idle; only a prepared track changes
        // route. No playback is triggered by selecting a visualization itself.
        if(_queue.Current==null||(_musicPlayer==null&&_musicEqPlayer==null))return;
        bool play=MusicPlaybackIntent();
        long position=ActualMusicPosition();
        PrepareMusicCurrent(play,position,prepareEqPaused:!play&&MusicWantsPcm&&_musicOpened);
    }
    private bool _musicEqFallback,_musicEqUserPlaying,_musicEqSeekDirty,_musicEqInternal,_musicEqDialogOpen;
    private readonly DispatcherTimer _musicEqUiTimer=new(){Interval=TimeSpan.FromMilliseconds(500)};
    private string MusicEqSettingsPath=>Path.Combine(Path.GetDirectoryName(MusicPath)!,"music-eq-settings.json");
    private void InitializeMusicEq()
    {
        try{_musicEqSettings=EqPlaybackSettingsStore.Read(MusicEqSettingsPath);}
        catch(Exception){_musicEqSettings=EqPlaybackSettings.Default();MusicMessage.Text=_resources.GetString("MusicStateError");}
        _musicEqUiTimer.Tick+=(_,_)=>RefreshMusicEqTransport();
    }
    private bool TryPrepareEq(Song song,long generation,bool play)
    {
        try
        {
            var eq=EqLocalPlayback.Open(song.File,_musicEqSettings.PlaybackProfile(),_musicResumePosition,MusicVolume.Value/100);
            _musicEqPlayer=eq;_musicOpened=true;_musicEqSeekDirty=false;
            eq.Ended+=(_,args)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(_musicClosing||_musicEqPlayer!=eq||_musicGeneration!=generation)return;
                bool resumePlaying=_musicEqUserPlaying;
                if(args.Exception!=null)
                {
                    long pos=MusicProgress.ClampPosition(eq.PositionMs,eq.DurationMs);
                    PrepareMusicCurrent(resumePlaying,pos,true);
                    MusicMessage.Text=_resources.GetString("MusicEqFallback");
                    return;
                }
                _musicResumePosition=0;
                ReleaseMusicPlayer();
                if(resumePlaying&&_queue.Move(1,MusicRepeat.SelectedIndex,true))PlayCurrentSong();
                else{SaveMusicProgress(true);RefreshMusicNowControls();}
            });
            if(play)StartEqPlayback(eq);
            return true;
        }
        catch(Exception)
        {
            // On device/codec failure release all EQ resources before opening native.
            ReleaseMusicEq();_musicOpened=false;
            MusicMessage.Text=_resources.GetString("MusicEqFallback");
            return false;
        }
    }

    private void StartEqPlayback(EqLocalPlayback eq)
    {
        if(_musicEqPlayer!=eq||_musicClosing)return;
        MakeMusicExclusive();
        eq.Play();_musicEqUserPlaying=true;
        if(!_musicCheckpointTimer.IsEnabled)_musicCheckpointTimer.Start();
        RefreshMusicEqControls();
    }

    private void ReleaseMusicEq()
    {
        _musicEqUiTimer.Stop();_musicEqSeekDirty=false;_musicEqUserPlaying=false;
        var eq=_musicEqPlayer;_musicEqPlayer=null;
        if(eq!=null)try{eq.Dispose();}catch(Exception){}
    }

    private void RefreshMusicEqControls()
    {
        if(_musicClosing||MusicEqTransport==null)return;
        MusicEqStatus.Text=_musicEqPlayer!=null&&!_musicEqSettings.Active?string.Empty:_resources.GetString(_musicEqFallback?"MusicEqFallback":
            _musicEqPlayer!=null?"MusicEqActive":_musicEqSettings.Active?"MusicEqReady":"MusicEqNative");
        // Both routes use the same visible transport. The owned native
        // MediaPlayer remains attached, but creates no duplicate UI controls.
        bool active=_musicEqPlayer!=null||_musicPlayer!=null;
        if(active&&_musicPage&&MusicStandardContent.Visibility==Visibility.Visible)
        {
            if(!_musicEqUiTimer.IsEnabled)_musicEqUiTimer.Start();
        }
        else _musicEqUiTimer.Stop();
        RefreshMusicEqTransport();
    }

    private static string EqTime(long ms)=>TimeSpan.FromMilliseconds(Math.Max(0,ms)).ToString(@"hh\:mm\:ss");

    private (long Position,long Duration,bool CanSeek) ReadMusicTransport()
    {
        if(_musicEqPlayer is {} eq)return(eq.PositionMs,eq.DurationMs,eq.DurationMs>0&&!eq.IsFinished);
        if(_musicOpened&&_musicPlayer is {} player)
        {
            try
            {
                var session=player.PlaybackSession;
                long duration=Math.Clamp((long)session.NaturalDuration.TotalMilliseconds,0,MusicProgress.MaxPosition);
                long position=_musicSeekPending?ActualMusicPosition():Math.Clamp((long)session.Position.TotalMilliseconds,0,duration>0?duration:MusicProgress.MaxPosition);
                return(position,duration,session.CanSeek&&duration>0);
            }
            catch(Exception){}
        }
        return(_queue.Current==null?0:_musicResumePosition,(_queue.Current?.Seconds??0)*1000,false);
    }

    private void RefreshMusicEqTransport()
    {
        if(_musicClosing||!_musicPage||MusicStandardContent.Visibility!=Visibility.Visible)
        {
            _musicEqUiTimer.Stop();return;
        }
        if(MusicResumeButton==null||MusicEqTime==null||MusicEqSeekButton==null)return;
        var state=ReadMusicTransport();
        MusicResumeButton.Content=_resources.GetString(MusicPlaybackIntent()?"MusicEqPause":"MusicEqPlay");
        MusicEqTime.Text=EqTime(state.Position)+" / "+EqTime(state.Duration);
        MusicEqSeek.IsEnabled=state.CanSeek;
        if(!state.CanSeek)_musicEqSeekDirty=false;
        _musicEqInternal=true;
        try
        {
            MusicEqSeek.Maximum=Math.Max(1,Math.Ceiling(state.Duration/1000d));
            if(!_musicEqSeekDirty)MusicEqSeek.Value=Math.Clamp(state.Position/1000d,0,MusicEqSeek.Maximum);
        }
        finally{_musicEqInternal=false;}
        MusicEqSeekButton.IsEnabled=state.CanSeek&&_musicEqSeekDirty;
        MusicEqSeekTarget.Text=_musicEqSeekDirty?EqTime((long)(MusicEqSeek.Value*1000)):"";
    }
    private void MusicEqSeek_Changed(object sender,RangeBaseValueChangedEventArgs e)
    {
        if(_musicEqInternal||MusicEqSeekButton==null||!MusicEqSeek.IsEnabled)return;
        _musicEqSeekDirty=true;MusicEqSeekButton.IsEnabled=true;MusicEqSeekTarget.Text=EqTime((long)(e.NewValue*1000));
    }
    private void MusicEqSeek_Click(object sender,RoutedEventArgs e)
    {
        if(!_musicEqSeekDirty)return;
        var state=ReadMusicTransport();
        if(!state.CanSeek){_musicEqSeekDirty=false;RefreshMusicEqTransport();return;}
        SeekMusicTo((long)(MusicEqSeek.Value*1000));
    }
    private void SeekMusicTo(long target)
    {
        var state=ReadMusicTransport();
        if(!state.CanSeek)return;
        long pos=MusicProgress.ClampPosition(target,state.Duration);
        bool play=MusicPlaybackIntent();
        _musicEqSeekDirty=false;
        if(_musicEqPlayer!=null){PrepareMusicCurrent(play,pos,prepareEqPaused:true);return;}
        if(_musicPlayer is {} player&&_musicOpened)
        {
            try
            {
                _musicResumePosition=pos;_musicSeekPending=true;_musicSeekUntil=DateTimeOffset.UtcNow.AddSeconds(3);
                player.PlaybackSession.Position=TimeSpan.FromMilliseconds(pos);
                SaveMusicProgress(true);
            }
            catch(Exception){_musicSeekPending=false;MusicMessage.Text=_resources.GetString("RadioPlaybackError");}
        }
        RefreshMusicEqTransport();
    }

    private void MusicEqPlayPause_Click(object sender,RoutedEventArgs e)
    {
        if(_musicEqPlayer is not {} eq)return;
        try
        {
            if(_musicEqUserPlaying){eq.Pause();_musicEqUserPlaying=false;_musicCheckpointTimer.Stop();SaveMusicProgress(true);}
            else StartEqPlayback(eq);
            RefreshMusicEqTransport();
        }
        catch(Exception){PrepareMusicCurrent(_musicEqUserPlaying,ActualMusicPosition(),true);}
    }

    private async void MusicEqOpen_Click(object sender,RoutedEventArgs e)
    {
        if(_musicEqDialogOpen||_musicClosing)return;
        _musicEqDialogOpen=true;
        try
        {
            var profile=_musicEqSettings.Profile.Normalize();
            string T(string key)=>_resources.GetString(key);
            var active=new CheckBox{Content=T("MusicEqEnable"),IsChecked=_musicEqSettings.Active};
            var bandsEnabled=new CheckBox{Content=T("MusicEqBands"),IsChecked=profile.Enabled};
            var bassEnabled=new CheckBox{Content="Bass Lab",IsChecked=profile.BassEnabled};
            var panel=new StackPanel{Spacing=8};
            panel.Children.Add(active);
            panel.Children.Add(bandsEnabled);
            NumberBox Number(string label,double value,double min,double max,double step)=>new()
            {Header=label,Value=value,Minimum=min,Maximum=max,SmallChange=step,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Inline,MinWidth=88,FlowDirection=FlowDirection.LeftToRight};
            var bandControls=new List<(CheckBox Enable,NumberBox Hz,NumberBox Db,NumberBox Q)>();
            for(int i=0;i<profile.Bands.Length;i++)
            {
                var band=profile.Bands[i];
                var bandOn=new CheckBox{Content=(i+1).ToString(),IsChecked=band.Enabled};
                var hz=Number("Hz",band.FrequencyHz,10,40000,10);
                var db=Number("dB",band.GainDb,-12,12,.5);
                var q=Number("Q",band.Q,.3,10,.1);
                var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=4};
                row.Children.Add(bandOn);row.Children.Add(hz);row.Children.Add(db);row.Children.Add(q);
                panel.Children.Add(row);bandControls.Add((bandOn,hz,db,q));
            }
            panel.Children.Add(bassEnabled);
            var bassControls=new List<(CheckBox Enable,NumberBox Db)>();
            foreach(var band in profile.BassBands)
            {
                var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
                var on=new CheckBox{Content=band.FrequencyHz+" Hz",IsChecked=band.Enabled};
                var db=Number("dB",band.GainDb,-6,9,.5);
                row.Children.Add(on);row.Children.Add(db);panel.Children.Add(row);bassControls.Add((on,db));
            }
            var preamp=new ComboBox{Header=T("MusicEqPreamp"),ItemsSource=new[]{T("AutoLogo"),T("MusicEqManual"),T("MusicEqOff")},SelectedIndex=profile.PreampMode=="manual"?1:profile.PreampMode=="off"?2:0};
            var preampGain=Number(T("MusicEqPreamp")+" (dB)",profile.ManualPreampDb,-12,12,.5);
            var limiter=new ComboBox{Header=T("MusicEqLimiter"),ItemsSource=new[]{T("AutoLogo"),T("MusicEqOn"),T("MusicEqOff")},SelectedIndex=profile.LimiterMode=="on"?1:profile.LimiterMode=="off"?2:0};
            var boost=Number(T("MusicEqBoost")+" (%)",profile.BoostPercent,0,200,5);
            panel.Children.Add(preamp);panel.Children.Add(preampGain);panel.Children.Add(limiter);panel.Children.Add(boost);
            var scroll=new ScrollViewer{Content=panel,MaxHeight=Math.Min(460,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=T("MusicEqTitle"),Content=scroll,
                PrimaryButtonText=T("EpubApply"),CloseButtonText=T("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close};
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||_musicClosing)return;
            var newProfile=new EqProfile(bandsEnabled.IsChecked==true,
                bandControls.Select(c=>new EqBand(c.Hz.Value,c.Db.Value,c.Q.Value,c.Enable.IsChecked==true)).ToArray(),
                bassEnabled.IsChecked==true,bassControls.Select((c,i)=>profile.BassBands[i] with{GainDb=c.Db.Value,Enabled=c.Enable.IsChecked==true}).ToArray(),
                new[]{"auto","manual","off"}[Math.Clamp(preamp.SelectedIndex,0,2)],preampGain.Value,
                new[]{"auto","on","off"}[Math.Clamp(limiter.SelectedIndex,0,2)],double.IsFinite(boost.Value)?(int)boost.Value:100).Normalize();
            var next=new EqPlaybackSettings(active.IsChecked==true,newProfile);
            EqPlaybackSettingsStore.Save(MusicEqSettingsPath,next);
            bool routeChanged=next.Active!=_musicEqSettings.Active;
            _musicEqSettings=next;
            if(_musicEqPlayer!=null&&MusicWantsPcm)
                _musicEqPlayer.Update(next.PlaybackProfile());
            else if(routeChanged&&_queue.Current!=null&&(_musicPlayer!=null||_musicEqPlayer!=null))
            {
                long pos=ActualMusicPosition();
                bool play=MusicPlaybackIntent();
                PrepareMusicCurrent(play,pos,prepareEqPaused:!play&&MusicWantsPcm&&_musicOpened);
            }
            RefreshMusicEqControls();
        }
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("MusicStateError");}
        finally{_musicEqDialogOpen=false;}
    }
}
