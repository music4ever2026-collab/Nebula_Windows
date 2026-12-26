using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    // One existing media player, one attached view. The immersive view lives
    // above NavigationView and fills the actual client, not its content inset.
    private MediaPlayer? _focusedPlayer;
    private MediaPlayerElement? _focusedView,_focusedOriginal;
    private bool _focusedLive,_focusedUiUpdating,_focusedHover,_focusedSeekPending;
    private DateTimeOffset _focusedInput,_focusedSeekAt;
    private readonly DispatcherTimer _focusedVideoTimer=new(){Interval=TimeSpan.FromMilliseconds(250)};
    private Border? _focusedControls;
    private Button? _focusedPlay,_focusedStop,_focusedPrevious,_focusedNext,_focusedExit;
    private ComboBox? _focusedAspect;
    private Slider? _focusedSeek,_focusedVolume;
    private TextBlock? _focusedTime;
    private VideoAspectMode _liveVideoAspect=VideoAspectMode.Fit;
    private double _liveVideoVolume=1;
    private string VideoLabel(VideoAspectMode mode)=>mode switch
    {
        VideoAspectMode.FourThree=>"4:3",VideoAspectMode.SixteenNine=>"16:9",
        VideoAspectMode.Fill=>_resources.GetString("DivxAspectFill"),
        VideoAspectMode.Zoom=>_resources.GetString("DivxAspectZoom"),
        _=>_resources.GetString("DivxAspectFit")
    };

    private static void FitVideoView(MediaPlayerElement view,Grid host,VideoAspectMode mode)
    {
        var fixedSize=VideoTransportMath.FixedAspect(host.ActualWidth,host.ActualHeight,mode);
        view.Stretch=mode switch{VideoAspectMode.Fill or VideoAspectMode.FourThree or VideoAspectMode.SixteenNine=>Stretch.Fill,
            VideoAspectMode.Zoom=>Stretch.UniformToFill,_=>Stretch.Uniform};
        if(fixedSize is {} size)
        {
            view.Width=size.Width;view.Height=size.Height;view.HorizontalAlignment=HorizontalAlignment.Center;view.VerticalAlignment=VerticalAlignment.Center;
        }
        else
        {
            view.Width=double.NaN;view.Height=double.NaN;view.HorizontalAlignment=HorizontalAlignment.Stretch;view.VerticalAlignment=VerticalAlignment.Stretch;
        }
    }

    private void ApplyLiveAspect(VideoAspectMode mode)
    {
        _liveVideoAspect=mode;
        if(_livePlayback.Current?.View is {} view)FitVideoView(view,LiveVideoHost,mode);
        if(LiveAspectButton!=null)LiveAspectButton.Content=VideoLabel(mode);
        if(_focusedLive&&_focusedView is {} fullscreen)FitVideoView(fullscreen,FocusedVideoSurface,mode);
    }
    private void LiveAspect_Click(object sender,RoutedEventArgs e)
    {
        if(_livePlayback.Current!=null)ApplyLiveAspect(VideoTransportMath.Next(_liveVideoAspect));
    }

    private void InitializeFocusedVideo()
    {
        FocusedVideoSurface.SizeChanged+=(_,_)=>{if(_focusedView is {} view)FitVideoView(view,FocusedVideoSurface,_focusedLive?_liveVideoAspect:_videoAspect);};
        LiveVideoHost.SizeChanged+=(_,_)=>{if(_livePlayback.Current?.View is {} view)FitVideoView(view,LiveVideoHost,_liveVideoAspect);};
        DivxMediaHost.SizeChanged+=(_,_)=>{if(_divxMediaView is {} view)FitVideoView(view,DivxMediaHost,_videoAspect);};
        _focusedVideoTimer.Tick+=(_,_)=>RefreshFocusedVideo();
        FocusedVideoRoot.AddHandler(UIElement.PointerMovedEvent,new PointerEventHandler((_,_)=>RevealFocusedControls()),true);
        FocusedVideoRoot.AddHandler(UIElement.PointerPressedEvent,new PointerEventHandler((_,_)=>RevealFocusedControls()),true);
    }
    private void BuildFocusedControls()
    {
        if(_focusedControls!=null)return;
        var panel=new StackPanel{Spacing=5};
        _focusedControls=new Border{Child=panel,Padding=new Thickness(10),Margin=new Thickness(8),
            Background=new SolidColorBrush(global::Windows.UI.Color.FromArgb(230,8,11,18)),CornerRadius=new CornerRadius(8),
            VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Stretch,RequestedTheme=ElementTheme.Dark};
        _focusedControls.PointerEntered+=(_,_)=>{_focusedHover=true;RevealFocusedControls();};
        _focusedControls.PointerExited+=(_,_)=>{_focusedHover=false;RevealFocusedControls();};

        _focusedTime=new TextBlock{Foreground=new SolidColorBrush(global::Windows.UI.Color.FromArgb(255,244,251,255)),HorizontalAlignment=HorizontalAlignment.Center,FlowDirection=FlowDirection.LeftToRight};
        panel.Children.Add(_focusedTime);
        _focusedSeek=new Slider{Minimum=0,Maximum=1,MinHeight=44,IsEnabled=false,StepFrequency=1,FlowDirection=FlowDirection.LeftToRight};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_focusedSeek,_resources.GetString("MusicEqSeekAction/Content"));
        _focusedSeek.ValueChanged+=(_,_)=>{if(!_focusedUiUpdating&&_focusedSeek.IsEnabled){_focusedSeekPending=true;_focusedSeekAt=DateTimeOffset.UtcNow;RevealFocusedControls();}};
        panel.Children.Add(_focusedSeek);

        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
        Button Add(string label,Action action)
        {
            var b=new Button{Content=label,MinHeight=44};b.Click+=(_,_)=>{RevealFocusedControls();try{action();}catch(Exception){}};actions.Children.Add(b);return b;
        }
        _focusedPrevious=Add("◀◀",()=>DivxPrevious_Click(this,null!));
        _focusedPlay=Add(_resources.GetString("MusicEqPlay"),()=>
        {
            if(_focusedPlayer is not {} player)return;
            if(player.PlaybackSession.PlaybackState==MediaPlaybackState.Playing)player.Pause();else player.Play();
        });
        _focusedNext=Add("▶▶",()=>DivxNext_Click(this,null!));
        _focusedStop=Add(_resources.GetString("CockpitStop"),()=>{if(_focusedLive)StopLive();else StopDivx();});
        _focusedVolume=new Slider{Header=_resources.GetString("MusicAppVolume/Header"),Width=135,Minimum=0,Maximum=100,MinHeight=44};
        _focusedVolume.ValueChanged+=(_,args)=>
        {
            if(_focusedUiUpdating||_focusedPlayer is not {} player)return;
            try{player.Volume=VideoTransportMath.Volume(args.NewValue/100);if(_focusedLive)_liveVideoVolume=player.Volume;}catch(Exception){}
            RevealFocusedControls();
        };
        actions.Children.Add(_focusedVolume);
        _focusedAspect=new ComboBox{Header=_resources.GetString("DivxAspectTip"),MinHeight=44,MinWidth=130,
            ItemsSource=Enum.GetValues<VideoAspectMode>().Select(VideoLabel).ToArray()};
        _focusedAspect.SelectionChanged+=(_,_) =>
        {
            if(_focusedUiUpdating||_focusedAspect.SelectedIndex<0||_focusedAspect.SelectedIndex>=Enum.GetValues<VideoAspectMode>().Length)return;
            var mode=(VideoAspectMode)_focusedAspect.SelectedIndex;
            if(_focusedLive)ApplyLiveAspect(mode);else ApplyDivxAspect(mode);
            RevealFocusedControls();
        };
        actions.Children.Add(_focusedAspect);
        var row=new Grid{ColumnSpacing=8};
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        row.Children.Add(new ScrollViewer{Content=actions,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
        _focusedExit=new Button{Content=_resources.GetString("WindowFullscreenExit"),MinHeight=44};
        _focusedExit.Click+=(_,_)=>ToggleWindowFullscreen();
        Grid.SetColumn(_focusedExit,1);row.Children.Add(_focusedExit);panel.Children.Add(row);
        FocusedVideoRoot.Children.Add(_focusedControls);
    }

    private void RevealFocusedControls()
    {
        if(_focusedPlayer==null||_focusedControls==null)return;
        _focusedInput=DateTimeOffset.UtcNow;_focusedControls.Visibility=Visibility.Visible;
    }
    private void RefreshFocusedVideo()
    {
        if(_focusedPlayer is not {} player||_focusedControls==null||_windowPresentationClosing)
        {_focusedVideoTimer.Stop();return;}
        try
        {
            var session=player.PlaybackSession;
            bool playing=session.PlaybackState==MediaPlaybackState.Playing;
            var duration=session.NaturalDuration;
            bool seek=VideoTransportMath.CanStep(session.CanSeek,duration);
            double total=seek?duration.TotalSeconds:0;
            if(_focusedSeekPending&&(!seek||DateTimeOffset.UtcNow-_focusedSeekAt>=TimeSpan.FromMilliseconds(250)))
            {
                _focusedSeekPending=false;
                if(seek&&_focusedSeek!=null)session.Position=TimeSpan.FromSeconds(Math.Clamp(_focusedSeek.Value,0,total));
            }
            _focusedUiUpdating=true;
            try
            {
                if(_focusedPlay!=null)_focusedPlay.Content=_resources.GetString(playing?"MusicEqPause":"MusicEqPlay");
                if(_focusedSeek!=null)
                {
                    _focusedSeek.Visibility=seek?Visibility.Visible:Visibility.Collapsed;_focusedSeek.IsEnabled=seek;
                    _focusedSeek.Maximum=Math.Max(1,total);
                    if(!_focusedSeekPending)_focusedSeek.Value=Math.Clamp(session.Position.TotalSeconds,0,_focusedSeek.Maximum);
                }
                if(_focusedTime!=null)
                {
                    var position=_focusedSeekPending&&_focusedSeek!=null?TimeSpan.FromSeconds(_focusedSeek.Value):session.Position;
                    _focusedTime.Text=position.ToString(@"hh\:mm\:ss")+" / "+(seek?duration.ToString(@"hh\:mm\:ss"):"--:--");
                }
                if(_focusedVolume!=null&&Math.Abs(_focusedVolume.Value-player.Volume*100)>.1)_focusedVolume.Value=player.Volume*100;
                if(_focusedAspect!=null)_focusedAspect.SelectedIndex=(int)(_focusedLive?_liveVideoAspect:_videoAspect);
                if(_focusedPrevious!=null){_focusedPrevious.Visibility=_focusedLive?Visibility.Collapsed:Visibility.Visible;_focusedPrevious.IsEnabled=!_focusedLive&&DivxPrevious.IsEnabled;}
                if(_focusedNext!=null){_focusedNext.Visibility=_focusedLive?Visibility.Collapsed:Visibility.Visible;_focusedNext.IsEnabled=!_focusedLive&&DivxNext.IsEnabled;}
                if(_focusedExit!=null)_focusedExit.Content=_resources.GetString(_windowPresentation.Compact?"DivxCompactExit":"WindowFullscreenExit");
            }
            finally{_focusedUiUpdating=false;}
            _focusedControls.Visibility=VideoTransportMath.ShowFocusedControls(playing,_focusedHover,_focusedSeekPending,DateTimeOffset.UtcNow-_focusedInput)?Visibility.Visible:Visibility.Collapsed;
        }
        catch(Exception){_focusedUiUpdating=false;_focusedControls.Visibility=Visibility.Visible;}
    }

    private void SyncFocusedVideo()
    {
        if(_windowPresentationClosing){DetachFocusedVideo(false);return;}
        MediaPlayer? player=null;MediaPlayerElement? original=null;bool live=false;
        if(_windowPresentation.Live&&_livePlayback.Current is {} station){player=station.Player;original=station.View;live=true;}
        else if(_windowPresentation.Video&&_moviePanel==null){player=_videoPlayer;original=_divxMediaView;}
        if(player==null||original==null){DetachFocusedVideo(true);return;}
        if(ReferenceEquals(player,_focusedPlayer)&&ReferenceEquals(original,_focusedOriginal))return;
        DetachFocusedVideo(true);
        var view=new MediaPlayerElement{AutoPlay=false,AreTransportControlsEnabled=false,Stretch=Stretch.Uniform};
        try
        {
            BuildFocusedControls();
            original.SetMediaPlayer(null);
            view.SetMediaPlayer(player);
            FocusedVideoSurface.Children.Add(view);
            _focusedPlayer=player;_focusedOriginal=original;_focusedView=view;_focusedLive=live;
            FocusedVideoRoot.Visibility=Visibility.Visible;
            FitVideoView(view,FocusedVideoSurface,live?_liveVideoAspect:_videoAspect);
            RevealFocusedControls();RefreshFocusedVideo();_focusedVideoTimer.Start();
        }
        catch(Exception)
        {
            try{view.SetMediaPlayer(null);FocusedVideoSurface.Children.Remove(view);}catch(Exception){}
            try{original.SetMediaPlayer(player);}catch(Exception){}
            _focusedPlayer=null;_focusedOriginal=null;_focusedView=null;FocusedVideoRoot.Visibility=Visibility.Collapsed;
        }
    }
    private void DetachFocusedVideo(bool restore)
    {
        _focusedVideoTimer.Stop();_focusedSeekPending=false;_focusedHover=false;
        var view=_focusedView;var original=_focusedOriginal;var player=_focusedPlayer;
        _focusedView=null;_focusedOriginal=null;_focusedPlayer=null;
        if(view!=null)
        {
            try{view.SetMediaPlayer(null);}catch(Exception){}
            try{FocusedVideoSurface.Children.Remove(view);}catch(Exception){}
        }
        if(restore&&original!=null&&player!=null)try{original.SetMediaPlayer(player);}catch(Exception){}
        if(FocusedVideoRoot!=null)FocusedVideoRoot.Visibility=Visibility.Collapsed;
    }
}
