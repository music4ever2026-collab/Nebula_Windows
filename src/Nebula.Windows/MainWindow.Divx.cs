using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private VideoSettings _videoSettings=VideoSettings.Empty();
    private List<LocalVideo> _videos=[],_visibleVideos=[],_videoQueue=[];
    private string? _videoFolder;
    private bool _videoPage,_videoLoaded,_videoUpdating,_videoCanSave=true,_videoOpened,_videoClosing,_videoPickerBusy;
    private bool _videoLimited,_videoPaneWasOpen;
    private bool _videoFullScreen=>_windowPresentation.Video;
    private int _videoIndex=-1;
    private long _videoRequest;
    private VideoAspectMode _videoAspect=VideoAspectMode.Fit;
    private double _videoVolume=1;
    private MediaPlayer? _videoPlayer;
    private MediaSource? _videoSource;
    private LocalVideo? _videoCurrent,_videoFailedFile;
    private bool _videoExternalBusy,_moviePlayback;
    private CancellationTokenSource? _videoScan;
    private readonly DispatcherTimer _videoResumeTimer=new(){Interval=TimeSpan.FromSeconds(15)};
    private string VideoPath=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"video.json");

    private void InitializeDivx()
    {
        _videoResumeTimer.Tick+=(_,_)=>SaveVideoResume();
        Closed+=(_,_)=>{_videoClosing=true;_videoPage=false;_videoScan?.Cancel();CloseMovieShelf(false);StopDivx();};
        MovieShelfButton.Content=MovieShelfPlayerButton.Content=_resources.GetString("MovieLibraryTitle");
        DivxMessage.Text=_resources.GetString("DivxHint");
        DivxFullScreenButton.Content=_resources.GetString("DivxFullScreen");
        ToolTipService.SetToolTip(DivxAspectButton,_resources.GetString("DivxAspectTip"));
        ApplyDivxAspect(VideoAspectMode.Fit);
        UpdateDivxQueue();
    }

    private async void OpenDivxPage()
    {
        _videoPage=true;
        if(_videoLoaded)return;
        if(_videoScan!=null)return;
        _videoLoaded=true;
        try {_videoSettings=VideoLibrary.Read(VideoPath);}
        catch(Exception){_videoCanSave=false;DivxMessage.Text=_resources.GetString("LiveLoadError");}
        if(_videoSettings.Roots.Count>0)await ScanDivxAsync(_videoSettings.Roots,false);
        else RefreshDivxFolders();
    }
    private void LeaveDivxPage()
    {
        if(!_videoPage)return;
        _videoPage=false;CloseMovieShelf(false);
        if(_videoScan!=null){_videoScan.Cancel();_videoLoaded=false;}
        StopDivx();
    }

    private async void DivxFolder_Click(object sender,RoutedEventArgs e)
    {
        if(_videoPickerBusy||_videoScan!=null)return;
        _videoPickerBusy=true;
        try
        {
            var picker=new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            if(await picker.PickSingleFolderAsync() is {} folder&&_videoPage&&!_videoClosing)
                await ScanDivxAsync(VideoLibrary.Roots(_videoSettings.Roots.Append(folder.Path)),true);
        }
        catch(Exception){if(!_videoClosing)DivxMessage.Text=_resources.GetString("LiveLoadError");}
        finally{_videoPickerBusy=false;}
    }
    private async void DivxScan_Click(object sender,RoutedEventArgs e)
    {
        if(!_videoPickerBusy&&_videoScan==null)await ScanDivxAsync(_videoSettings.Roots,false);
    }
    private async Task ScanDivxAsync(List<string> roots,bool saveRoots)
    {
        if(_videoScan!=null||_videoClosing)return;
        var scan=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        _videoScan=scan;DivxListActions.IsHitTestVisible=false;
        DivxMessage.Text=_resources.GetString("LiveLoading");
        try
        {
            var result=await Task.Run(()=>
            {
                var files=VideoLibrary.Scan(roots,scan.Token,out var cap);
                return (files,cap);
            },scan.Token);
            if(scan.IsCancellationRequested||!_videoPage||_videoClosing)return;
            _videos=result.files;_videoLimited=result.cap;
            if(saveRoots){_videoSettings=_videoSettings with { Roots=roots };PersistVideoSettings();}
            RefreshDivxFolders();
        }
        catch(OperationCanceledException){}
        catch(Exception){if(!_videoClosing)DivxMessage.Text=_resources.GetString("LiveLoadError");}
        finally
        {
            _videoScan=null;scan.Dispose();
            if(!_videoClosing){DivxListActions.IsHitTestVisible=true;if(_videoPage&&!_videoLoaded)OpenDivxPage();}
        }
    }

    private void RefreshDivxFolders()
    {
        _videoUpdating=true;
        DivxFolders.ItemsSource=new[]{_resources.GetString("AllGroups")}.Concat(_videos.Select(v=>v.Folder).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f=>f,StringComparer.OrdinalIgnoreCase)).ToList();
        DivxFolders.SelectedIndex=0;
        _videoFolder=null;_videoUpdating=false;FilterDivx();
    }
    private void DivxFolders_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(_videoUpdating||DivxFiles==null)return;
        _videoFolder=DivxFolders.SelectedIndex>0?DivxFolders.SelectedItem as string:null;FilterDivx();
    }
    private void DivxSearch_Changed(object sender,TextChangedEventArgs e)=>FilterDivx();
    private void FilterDivx()
    {
        if(_videoUpdating||DivxFiles==null)return;
        _visibleVideos=VideoLibrary.Filter(_videos,_videoFolder,DivxSearch?.Text);
        DivxFiles.ItemsSource=_visibleVideos;
        DivxMessage.Text=_videoLimited?_resources.GetString("DivxLimit"):
            _visibleVideos.Count==0?_resources.GetString("DivxHint"):$"{_visibleVideos.Count} / {_videos.Count}";
        if(!_videoCanSave)DivxMessage.Text+=" · "+_resources.GetString("LiveLoadError");
    }
    private async void DivxFiles_Click(object sender,ItemClickEventArgs e)
    {
        if(e.ClickedItem is LocalVideo file&&_videoPage)
        {
            _videoQueue=_visibleVideos.ToList();_videoIndex=_videoQueue.IndexOf(file);
            await PlayDivxAsync(file);
        }
    }
    private async void DivxOpen_Click(object sender,RoutedEventArgs e)
    {
        if(_videoPickerBusy)return;
        _videoPickerBusy=true;
        try
        {
            var picker=new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            foreach(var ext in VideoLibrary.FileExtensions)picker.FileTypeFilter.Add(ext);
            var files=await picker.PickMultipleFilesAsync();
            if(!_videoPage||_videoClosing||files.Count==0)return;
            var queue=files.Select(f=>VideoLibrary.Inspect(f.Path)).OfType<LocalVideo>().DistinctBy(f=>f.File,StringComparer.OrdinalIgnoreCase).ToList();
            if(queue.Count==0){DivxMessage.Text=_resources.GetString("DivxMissing");return;}
            _videoQueue=queue;_videoIndex=0;await PlayDivxAsync(queue[0]);
        }
        catch(Exception){if(!_videoClosing)DivxMessage.Text=_resources.GetString("LiveLoadError");}
        finally{_videoPickerBusy=false;}
    }

    private async Task PlayDivxAsync(LocalVideo video,bool movieSelection=false)
    {
        if(_ringingAlarm!=null)StopAlarm();
        StopDivx(false);
        var request=_videoRequest;
        try
        {
            if(VideoLibrary.Inspect(video.File) is not {} actual||(movieSelection&&(actual.Bytes!=video.Bytes||actual.ModifiedTicks!=video.ModifiedTicks)))
            {DivxMessage.Text=_resources.GetString("DivxMissing");return;}
            var file=await StorageFile.GetFileFromPathAsync(actual.File);
            if(request!=_videoRequest||!_videoPage||_videoClosing)return;
            if(movieSelection&&(VideoLibrary.Inspect(actual.File) is not {} current||current.Bytes!=actual.Bytes||current.ModifiedTicks!=actual.ModifiedTicks)){DivxMessage.Text=_resources.GetString("DivxMissing");return;}
            StopRadio();StopMusic();if(_liveStation!=null)StopLive();
            if(_web!=null)CloseWeb();
            var player=new MediaPlayer{Volume=VideoTransportMath.Volume(_videoVolume),AutoPlay=false};
            _videoPlayer=player;_videoCurrent=actual;_videoOpened=false;_moviePlayback=movieSelection;
            UpdateWeatherHeader();
            // Native controls are constructed only when a local video is opened.
            // Use existing explicit desktop fullscreen controls, not UWP full-window.
            AttachNativeView(DivxMediaHost,ref _divxMediaView,player,()=>new MediaTransportControls
            {
                IsPlaybackRateButtonVisible=true,IsPlaybackRateEnabled=true,
                IsVolumeButtonVisible=true,IsVolumeEnabled=true,
                IsZoomButtonVisible=false,IsZoomEnabled=false
            });
            ApplyDivxAspect(VideoAspectMode.Fit);
            player.PlaybackSession.NaturalDurationChanged+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(_videoPlayer==player&&request==_videoRequest&&!_videoClosing)UpdateDivxQueue();
            });
            player.PlaybackSession.SeekableRangesChanged+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(_videoPlayer==player&&request==_videoRequest&&!_videoClosing)UpdateDivxQueue();
            });
            DivxNow.Text=actual.Name;
            DivxStatus.Text=_resources.GetString("LiveLoading");
            player.MediaOpened+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(_videoPlayer!=player||request!=_videoRequest||_videoClosing)return;
                _videoOpened=true;
                LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Ready);
                try
                {
                    long duration=(long)player.PlaybackSession.NaturalDuration.TotalMilliseconds;
                    long resume=movieSelection?(_movies?.ResumeAt(actual,duration)??0):_videoSettings.ResumeAt(actual,duration);
                    if(movieSelection&&resume==0)resume=_videoSettings.ResumeAt(actual,duration);
                    if(resume>0&&player.PlaybackSession.CanSeek)
                        player.PlaybackSession.Position=TimeSpan.FromMilliseconds(resume);
                    WatchMovie(actual,(long)player.PlaybackSession.Position.TotalMilliseconds,duration,true);
                    DivxStatus.Text=_resources.GetString("RadioPlaybackPlaying");
                    SetDivxFullScreen(true);
                    _videoResumeTimer.Start();
                    UpdateDivxQueue();
                }
                catch(Exception){DivxStatus.Text=_resources.GetString("RadioPlaybackError");}
            });
            player.MediaFailed+=(_,args)=>
            {
                // Capture only the technical enum and numeric HRESULT, not ErrorMessage or media paths.
                string details=MediaFailureDetails(args);
                DispatcherQueue.TryEnqueue(()=>
                {
                    if(_videoPlayer!=player||request!=_videoRequest||_videoClosing)return;
                    LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Failed);
                    StopDivx(false);
                    ShowDivxFailure(actual,details);
                });
            };
            player.MediaEnded+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(_videoPlayer!=player||request!=_videoRequest||_videoClosing)return;
                WatchMovie(actual,0,(long)player.PlaybackSession.NaturalDuration.TotalMilliseconds,true);
                var next=_videoSettings.WithPosition(actual,0,0,DateTime.UtcNow.Ticks);
                _videoSettings=next;PersistVideoSettings();
                _videoOpened=false;
                StopDivx(false);
            });
            _videoSource=MediaSource.CreateFromStorageFile(file);
            player.Source=_videoSource;player.Play();LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Started);
            UpdateDivxQueue();
        }
        catch(Exception ex)
        {
            if(request==_videoRequest&&!_videoClosing)
            {
                LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Failed);StopDivx(false);
                ShowDivxFailure(video,$"0x{unchecked((uint)ex.HResult):X8}");
            }
        }
    }

    private static string MediaFailureDetails(MediaPlayerFailedEventArgs args)
    {
        try
        {
            string code=args.Error.ToString();
            if(args.ExtendedErrorCode is {} ex)return code+$" · 0x{unchecked((uint)ex.HResult):X8}";
            return code;
        }
        catch(Exception){return "";}
    }

    private void ShowDivxFailure(LocalVideo file,string technical)
    {
        _videoFailedFile=file;
        DivxNow.Text=file.Name;
        DivxStatus.Text=_resources.GetString("DivxCodecError")+
            (technical.Length==0?"":" · "+technical)+"\n"+_resources.GetString("DivxExternalHint");
        DivxExternalButton.Visibility=Visibility.Visible;
        DivxExternalButton.IsEnabled=!_videoExternalBusy;
    }

    private async void DivxExternal_Click(object sender,RoutedEventArgs e)
    {
        if(_videoExternalBusy||!_videoPage||_videoClosing||_videoFailedFile is not {} expected)return;
        long request=_videoRequest;
        _videoExternalBusy=true;DivxExternalButton.IsEnabled=false;
        try
        {
            if(VideoLibrary.InspectSameLocal(expected) is not {} actual)
            {
                DivxStatus.Text=_resources.GetString("DivxExternalChanged");return;
            }
            var file=await StorageFile.GetFileFromPathAsync(actual.File);
            if(request!=_videoRequest||!_videoPage||_videoClosing||!ReferenceEquals(expected,_videoFailedFile))return;
            if(VideoLibrary.InspectSameLocal(expected)==null)
            {
                DivxStatus.Text=_resources.GetString("DivxExternalChanged");return;
            }
            var options=new global::Windows.System.LauncherOptions{DisplayApplicationPicker=true};
            WinRT.Interop.InitializeWithWindow.Initialize(options,WinRT.Interop.WindowNative.GetWindowHandle(this));
            // No executable, URL, command line or installation chosen by NEBULA.
            bool launched=await global::Windows.System.Launcher.LaunchFileAsync(file,options);
            if(request==_videoRequest&&_videoPage&&!_videoClosing&&!launched)
                DivxStatus.Text=_resources.GetString("DivxExternalUnavailable");
        }
        catch(Exception){if(request==_videoRequest&&!_videoClosing)DivxStatus.Text=_resources.GetString("DivxExternalUnavailable");}
        finally
        {
            _videoExternalBusy=false;
            if(!_videoClosing)DivxExternalButton.IsEnabled=_videoFailedFile!=null;
        }
    }
    private async void DivxPrevious_Click(object sender,RoutedEventArgs e)=>await MoveDivxAsync(-1);
    private async void DivxNext_Click(object sender,RoutedEventArgs e)=>await MoveDivxAsync(1);
    private async Task MoveDivxAsync(int delta)
    {
        int next=VideoLibrary.MoveIndex(_videoIndex,_videoQueue.Count,delta);
        if(next<0||!_videoPage)return;
        _videoIndex=next;await PlayDivxAsync(_videoQueue[next],_moviePlayback);
    }
    private void UpdateDivxQueue()
    {
        DivxFullScreenButton.IsEnabled=_videoPlayer!=null;
        DivxPrevious.IsEnabled=VideoLibrary.MoveIndex(_videoIndex,_videoQueue.Count,-1)>=0;
        DivxNext.IsEnabled=VideoLibrary.MoveIndex(_videoIndex,_videoQueue.Count,1)>=0;
        DivxAspectButton.IsEnabled=_videoPlayer!=null&&_videoOpened;
        DivxCompactButton.IsEnabled=_videoPlayer!=null&&_videoOpened;
        bool seek=false;
        if(_videoOpened&&_videoPlayer is {} player)
        {
            try{seek=VideoTransportMath.CanStep(player.PlaybackSession.CanSeek,player.PlaybackSession.NaturalDuration);}
            catch(Exception){}
        }
        DivxSeekBack.IsEnabled=DivxSeekForward.IsEnabled=seek;
    }
    private void ApplyDivxAspect(VideoAspectMode mode)
    {
        _videoAspect=mode;
        if(_divxMediaView is {} view)view.Stretch=mode switch
        {
            VideoAspectMode.Fill=>Stretch.Fill,
            VideoAspectMode.Zoom=>Stretch.UniformToFill,
            _=>Stretch.Uniform
        };
        DivxAspectButton.Content=_resources.GetString(mode switch
        {
            VideoAspectMode.Fill=>"DivxAspectFill",
            VideoAspectMode.Zoom=>"DivxAspectZoom",
            _=>"DivxAspectFit"
        });
    }
    private void DivxAspect_Click(object sender,RoutedEventArgs e)
    {
        if(_videoPlayer!=null&&_videoOpened&&_videoPage&&!_videoClosing)
            ApplyDivxAspect(VideoTransportMath.Next(_videoAspect));
    }
    private void DivxSeekBack_Click(object sender,RoutedEventArgs e)=>StepDivx(-1);
    private void DivxSeekForward_Click(object sender,RoutedEventArgs e)=>StepDivx(1);
    private void StepDivx(int direction)
    {
        if(!_videoOpened||!_videoPage||_videoClosing||_videoPlayer is not {} player)return;
        try
        {
            var session=player.PlaybackSession;
            if(VideoTransportMath.TryStep(session.CanSeek,session.NaturalDuration,session.Position,direction,out var target))
                session.Position=target;
        }
        catch(Exception){DivxStatus.Text=_resources.GetString("DivxSeekError");UpdateDivxQueue();}
    }
    private void DivxFullScreen_Click(object sender,RoutedEventArgs e)
    {
        if(_videoPlayer!=null&&_videoPage)
            SetDivxFullScreen(!_videoFullScreen);
    }
    private void SetDivxFullScreen(bool enabled)
    {
        if(_videoClosing)return;
        if(_videoFullScreen==enabled&&!_windowPresentation.Compact&&!NativeCompact)return;
        if(enabled&&!_videoFullScreen)_videoPaneWasOpen=AppNavigation.IsPaneOpen;
        _windowPresentation=_windowPresentation.WithVideo(enabled);
        ApplyDivxFocusedLayout(_windowPresentation.Video,_windowPresentation.Compact);
        ApplyWindowPresentation();
    }
    private void ApplyDivxFocusedLayout(bool focused,bool compact)
    {
        AppNavigation.IsPaneOpen=!focused&&_videoPaneWasOpen;
        AppNavigation.IsPaneVisible=!focused;
        PageTitle.Visibility=FooterLabel.Visibility=focused?Visibility.Collapsed:Visibility.Visible;
        DivxListPane.Visibility=focused||_moviePanel!=null?Visibility.Collapsed:Visibility.Visible;
        if(focused){PageLayout.Padding=new Thickness(0);PageLayout.RowSpacing=0;}
        else ApplyStandardShellSpacing();
        DivxContent.ColumnSpacing=focused?0:12;
        DivxListColumn.MinWidth=focused?0:180;
        DivxListColumn.Width=focused?new GridLength(0):new GridLength(2,GridUnitType.Star);
        DivxFullScreenButton.Content=_resources.GetString(focused?"DivxExitFullScreen":"DivxFullScreen");
        // The global touch button above the video remains visible and exits compact mode.
        DivxToolRow.Visibility=DivxNow.Visibility=DivxStatus.Visibility=focused?Visibility.Collapsed:Visibility.Visible;
        DivxVideoPane.RowSpacing=focused?0:8;
    }
    private void DivxCompact_Click(object sender,RoutedEventArgs e)=>SetDivxCompact(true);
    private void SetDivxCompact(bool enabled)
    {
        if(_videoClosing||_windowPresentationClosing||_changingPresentation)return;
        if(enabled&&(_windowPresentation.Compact||!_videoPage||!_videoOpened||_videoPlayer==null))return;
        if(!enabled&&!_windowPresentation.Compact&&!NativeCompact)return;
        var prior=_windowPresentation;
        if(enabled&&!prior.Video)_videoPaneWasOpen=AppNavigation.IsPaneOpen;
        _windowPresentation=prior.WithCompact(enabled);
        ApplyDivxFocusedLayout(_windowPresentation.Video,_windowPresentation.Compact);
        if(ApplyWindowPresentation())return;
        // A system that refuses compact mode keeps the previous view. If it
        // refuses restoration, use the normal resizable window as a safe fallback.
        _windowPresentation=enabled?prior:prior.ExitAll();
        ApplyDivxFocusedLayout(_windowPresentation.Video,_windowPresentation.Compact);
        ApplyWindowPresentation();
        WindowPresentationError.Text=_resources.GetString("DivxCompactError");
        WindowPresentationError.Visibility=Visibility.Visible;
    }
    private void DivxStop_Click(object sender,RoutedEventArgs e)=>StopDivx();
    private void StopDivx(bool resetQueue=true)
    {
        if(_videoPlayer!=null)LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Stopped);
        ++_videoRequest;
        if(!_videoClosing&&(_videoFullScreen||_windowPresentation.Compact||(_videoPlayer!=null&&NativeCompact)))try{SetDivxFullScreen(false);}catch(Exception){}
        _videoResumeTimer.Stop();
        SaveVideoResume(true);
        var player=_videoPlayer;var source=_videoSource;
        _videoPlayer=null;_videoSource=null;_videoCurrent=null;_videoOpened=false;_moviePlayback=false;_videoFailedFile=null;
        UpdateWeatherHeader();
        if(player!=null)
        {
            try{_videoVolume=VideoTransportMath.Volume(player.Volume);}catch(Exception){}
            try{player.Pause();}catch(Exception){}
            try{player.Source=null;}catch(Exception){}
        }
        DetachNativeView(DivxMediaHost,ref _divxMediaView);
        if(player!=null)try{player.Dispose();}catch(Exception){}
        if(source!=null)try{source.Dispose();}catch(Exception){}
        if(resetQueue){_videoQueue=[];_videoIndex=-1;}
        if(!_videoClosing)
        {
            DivxNow.Text="";
            DivxExternalButton.Visibility=Visibility.Collapsed;DivxExternalButton.IsEnabled=false;
            ApplyDivxAspect(VideoAspectMode.Fit);
            if(player!=null)DivxStatus.Text=_resources.GetString("RadioPlaybackStopped");
            UpdateDivxQueue();
        }
    }
    private void SaveVideoResume(bool forceMovie=false)
    {
        if(!_videoOpened||_videoCurrent is not {} current||_videoPlayer is not {} player)return;
        try
        {
            long duration=(long)player.PlaybackSession.NaturalDuration.TotalMilliseconds;
            if(duration<=0)return;
            long position=(long)player.PlaybackSession.Position.TotalMilliseconds;
            WatchMovie(current,position,duration,forceMovie);
            var desired=VideoSettings.ResumeValid(position,duration)?position:0;
            var existing=_videoSettings.ResumeAt(current,duration);
            if(Math.Abs(desired-existing)<1000)return;
            _videoSettings=_videoSettings.WithPosition(current,position,duration,DateTime.UtcNow.Ticks);
            PersistVideoSettings();
        }
        catch(Exception){if(!_videoClosing)DivxStatus.Text=_resources.GetString("LiveLoadError");}
    }
    private void PersistVideoSettings()
    {
        if(!_videoCanSave)return;
        try{VideoLibrary.Save(VideoPath,_videoSettings);}
        catch(Exception){if(!_videoClosing)DivxStatus.Text=_resources.GetString("LiveLoadError");}
    }
}
