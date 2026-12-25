using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
    private MediaPlayer? _videoPlayer;
    private MediaSource? _videoSource;
    private LocalVideo? _videoCurrent;
    private CancellationTokenSource? _videoScan;
    private readonly DispatcherTimer _videoResumeTimer=new(){Interval=TimeSpan.FromSeconds(15)};
    private string VideoPath=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"video.json");

    private void InitializeDivx()
    {
        _videoResumeTimer.Tick+=(_,_)=>SaveVideoResume();
        Closed+=(_,_)=>{_videoClosing=true;_videoPage=false;_videoScan?.Cancel();StopDivx();};
        DivxMessage.Text=_resources.GetString("DivxHint");
        DivxFullScreenButton.Content=_resources.GetString("DivxFullScreen");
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
        _videoPage=false;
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

    private async Task PlayDivxAsync(LocalVideo video)
    {
        if(_ringingAlarm!=null)StopAlarm();
        StopDivx(false);
        var request=_videoRequest;
        try
        {
            if(VideoLibrary.Inspect(video.File) is not {} actual)
            {DivxMessage.Text=_resources.GetString("DivxMissing");return;}
            var file=await StorageFile.GetFileFromPathAsync(actual.File);
            if(request!=_videoRequest||!_videoPage||_videoClosing)return;
            StopRadio();StopMusic();if(_liveStation!=null)StopLive();
            if(_web!=null)CloseWeb();
            var player=new MediaPlayer();
            _videoPlayer=player;_videoCurrent=actual;_videoOpened=false;
            DivxPlayer.SetMediaPlayer(player);
            DivxPlayer.TransportControls.IsPlaybackRateButtonVisible=true;
            DivxPlayer.TransportControls.IsPlaybackRateEnabled=true;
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
                    long resume=_videoSettings.ResumeAt(actual,duration);
                    if(resume>0&&player.PlaybackSession.CanSeek)
                        player.PlaybackSession.Position=TimeSpan.FromMilliseconds(resume);
                    DivxStatus.Text=_resources.GetString("RadioPlaybackPlaying");
                    SetDivxFullScreen(true);
                    _videoResumeTimer.Start();
                }
                catch(Exception){DivxStatus.Text=_resources.GetString("RadioPlaybackError");}
            });
            player.MediaFailed+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(_videoPlayer!=player||request!=_videoRequest||_videoClosing)return;
                LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Failed);
                StopDivx(false);
                DivxStatus.Text=_resources.GetString("DivxCodecError");
            });
            player.MediaEnded+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(_videoPlayer!=player||request!=_videoRequest||_videoClosing)return;
                var next=_videoSettings.WithPosition(actual,0,0,DateTime.UtcNow.Ticks);
                _videoSettings=next;PersistVideoSettings();
                _videoOpened=false;
                StopDivx(false);
            });
            _videoSource=MediaSource.CreateFromStorageFile(file);
            player.Source=_videoSource;player.Play();LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Started);
            UpdateDivxQueue();
        }
        catch(Exception)
        {
            if(request==_videoRequest&&!_videoClosing)
            {LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Failed);StopDivx(false);DivxStatus.Text=_resources.GetString("DivxCodecError");}
        }
    }
    private async void DivxPrevious_Click(object sender,RoutedEventArgs e)=>await MoveDivxAsync(-1);
    private async void DivxNext_Click(object sender,RoutedEventArgs e)=>await MoveDivxAsync(1);
    private async Task MoveDivxAsync(int delta)
    {
        int next=VideoLibrary.MoveIndex(_videoIndex,_videoQueue.Count,delta);
        if(next<0||!_videoPage)return;
        _videoIndex=next;await PlayDivxAsync(_videoQueue[next]);
    }
    private void UpdateDivxQueue()
    {
        DivxFullScreenButton.IsEnabled=_videoPlayer!=null;
        DivxPrevious.IsEnabled=VideoLibrary.MoveIndex(_videoIndex,_videoQueue.Count,-1)>=0;
        DivxNext.IsEnabled=VideoLibrary.MoveIndex(_videoIndex,_videoQueue.Count,1)>=0;
    }
    private void DivxFullScreen_Click(object sender,RoutedEventArgs e)
    {
        if(_videoPlayer!=null&&_videoPage)
            SetDivxFullScreen(!_videoFullScreen);
    }
    private void SetDivxFullScreen(bool enabled)
    {
        if(_videoFullScreen==enabled||_videoClosing)return;
        if(enabled)_videoPaneWasOpen=AppNavigation.IsPaneOpen;
        _windowPresentation=_windowPresentation.WithVideo(enabled);
        AppNavigation.IsPaneOpen=!enabled&&_videoPaneWasOpen;
        AppNavigation.IsPaneVisible=!enabled;
        PageTitle.Visibility=FooterLabel.Visibility=DivxListPane.Visibility=
            enabled?Visibility.Collapsed:Visibility.Visible;
        PageLayout.Padding=new Thickness(enabled?0:32);
        PageLayout.RowSpacing=enabled?0:20;
        DivxContent.ColumnSpacing=enabled?0:12;
        DivxListColumn.MinWidth=enabled?0:180;
        DivxListColumn.Width=enabled?new GridLength(0):new GridLength(2,GridUnitType.Star);
        DivxFullScreenButton.Content=_resources.GetString(enabled?"DivxExitFullScreen":"DivxFullScreen");
        // Use the desktop window presenter, not removed UWP transport properties.
        // Our exit button stays visible in the normal layout tree.
        ApplyWindowPresentation();
    }
    private void DivxStop_Click(object sender,RoutedEventArgs e)=>StopDivx();
    private void StopDivx(bool resetQueue=true)
    {
        if(_videoPlayer!=null)LogDiagnostic(DiagnosticModule.Divx,DiagnosticCode.Stopped);
        ++_videoRequest;
        if(_videoFullScreen&&!_videoClosing)try{SetDivxFullScreen(false);}catch(Exception){}
        _videoResumeTimer.Stop();
        SaveVideoResume();
        var player=_videoPlayer;var source=_videoSource;
        _videoPlayer=null;_videoSource=null;_videoCurrent=null;_videoOpened=false;
        if(player!=null)
        {
            try{player.Pause();player.Source=null;DivxPlayer.SetMediaPlayer(null);}
            catch(Exception){}
            finally{try{player.Dispose();}catch(Exception){}}
        }
        if(source!=null)try{source.Dispose();}catch(Exception){}
        if(resetQueue){_videoQueue=[];_videoIndex=-1;}
        if(!_videoClosing)
        {
            DivxNow.Text="";
            if(player!=null)DivxStatus.Text=_resources.GetString("RadioPlaybackStopped");
            UpdateDivxQueue();
        }
    }
    private void SaveVideoResume()
    {
        if(!_videoOpened||_videoCurrent is not {} current||_videoPlayer is not {} player)return;
        try
        {
            long duration=(long)player.PlaybackSession.NaturalDuration.TotalMilliseconds;
            if(duration<=0)return;
            long position=(long)player.PlaybackSession.Position.TotalMilliseconds;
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
