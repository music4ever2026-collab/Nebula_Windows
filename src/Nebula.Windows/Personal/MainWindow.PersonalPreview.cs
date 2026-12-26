using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Nebula.Windows.Personal;
using global::Windows.Graphics.Imaging;
using global::Windows.Media.Core;
using global::Windows.Media.Editing;
using global::Windows.Media.Playback;
using global::Windows.Storage;
using global::Windows.Storage.Streams;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private Grid? _personalPreviewPane,_personalPreviewLayout,_personalVideoSurface;
    private ListView? _personalPreviewList;
    private FrameworkElement? _personalManagerActions;
    private ScrollViewer? _personalImageZoom;
    private Grid? _personalZoomSurface;
    private Button? _personalExpand,_personalPreviousImage,_personalNextImage,_personalFit,_personalAudio,_personalZoomIn,_personalZoomOut;
    private Slider? _personalVolume;
    private readonly PersonalAudioGate _personalAudioGate=new();
    private bool _personalExpanded,_personalOwnFullscreen,_personalAudioBusy,_personalVolumeUpdating;
    private bool _personalWideLayout=true;
    private VideoAspectMode _personalStretchMode=VideoAspectMode.Fit;
    private Image? _personalPreviewImage;
    private TextBlock? _personalPreviewName,_personalPreviewStatus;
    private Button? _personalPreviewPlay,_personalPreviewPause,_personalPreviewStop,_personalPreviewBack,_personalPreviewForward;
    private MediaPlayerElement? _personalPreviewMedia;
    private MediaPlayer? _personalPrivatePlayer;
    private MediaSource? _personalPrivateSource;
    private IRandomAccessStream? _personalPrivateStream;
    private CancellationTokenSource? _personalPreviewCancel;
    private readonly SemaphoreSlim _personalPreviewSerial=new(1,1);
    private long _personalPreviewRevision;

    private FrameworkElement BuildPersonalPreviewLayout(ListView files)
    {
        var layout=new Grid{ColumnSpacing=12,RowSpacing=8};_personalPreviewLayout=layout;_personalPreviewList=files;
        _personalPreviewPane=new Grid{RowSpacing=6};
        _personalPreviewPane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _personalPreviewPane.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        _personalPreviewPane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _personalPreviewPane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _personalPreviewName=new TextBlock{FontSize=16,TextWrapping=TextWrapping.Wrap,MaxLines=2};
        _personalPreviewPane.Children.Add(_personalPreviewName);
        var surface=new Grid{Background=new SolidColorBrush(global::Windows.UI.Colors.Black)};_personalVideoSurface=surface;
        _personalPreviewImage=new Image{Stretch=Stretch.Uniform};
        _personalZoomSurface=new Grid();_personalZoomSurface.Children.Add(_personalPreviewImage);
        _personalImageZoom=new ScrollViewer{Content=_personalZoomSurface,ZoomMode=ZoomMode.Enabled,MinZoomFactor=1,MaxZoomFactor=5,
            HorizontalScrollMode=ScrollMode.Enabled,VerticalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        _personalImageZoom.SizeChanged+=(_,args)=>{if(args.NewSize.Width>0&&args.NewSize.Height>0){_personalZoomSurface.Width=args.NewSize.Width;_personalZoomSurface.Height=args.NewSize.Height;}};
        surface.Children.Add(_personalImageZoom);
        _personalPreviewMedia=new MediaPlayerElement{AutoPlay=false,AreTransportControlsEnabled=false,Stretch=Stretch.Uniform,Visibility=Visibility.Collapsed};
        surface.Children.Add(_personalPreviewMedia);
        surface.SizeChanged+=(_,_)=>ApplyPersonalAspect();
        Grid.SetRow(surface,1);_personalPreviewPane.Children.Add(surface);
        _personalPreviewStatus=PersonalTextBlock(PersonalLabel.PreviewSelect);
        Grid.SetRow(_personalPreviewStatus,2);_personalPreviewPane.Children.Add(_personalPreviewStatus);
        var controls=new StackPanel{Spacing=5,Orientation=Orientation.Horizontal};
        _personalPreviewPlay=PersonalActionButton(PersonalLabel.PreviewPlay,"\uE768",()=>_=PlayPersonalPreviewAsync());
        _personalPreviewPause=PersonalActionButton(PersonalLabel.PreviewPause,"\uE769",()=>{try{_personalPrivatePlayer?.Pause();}catch(Exception){}});
        _personalPreviewStop=PersonalActionButton(PersonalLabel.PreviewStop,"\uE71A",()=>_=RefreshPersonalPreviewAsync());
        _personalPreviewBack=PersonalButton(PersonalLabel.PreviewBack);_personalPreviewBack.Click+=(_,_)=>SeekPersonalPreview(-10);
        _personalPreviewForward=PersonalButton(PersonalLabel.PreviewForward);_personalPreviewForward.Click+=(_,_)=>SeekPersonalPreview(10);
        foreach(var button in new[]{_personalPreviewBack,_personalPreviewPlay,_personalPreviewPause,_personalPreviewStop,_personalPreviewForward})
        {button.IsEnabled=false;controls.Children.Add(button);}
        AddPersonalViewerControls(controls);
        var bar=new Grid{ColumnSpacing=6};
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        bar.Children.Add(new ScrollViewer{HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=controls});
        var fixedActions=new StackPanel{Spacing=5,Orientation=Orientation.Horizontal};
        // Exit and lock must remain reachable without scrolling across transport or volume controls.
        fixedActions.Children.Add(_personalExpand!);
        var lockViewer=new Button{Content=new FontIcon{Glyph="\uE72E",FontSize=20},MinWidth=44,MinHeight=44};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(lockViewer,PT(PersonalLabel.Lock));
        ToolTipService.SetToolTip(lockViewer,PT(PersonalLabel.Lock));
        lockViewer.Click+=(_,_)=>LockPersonalView();
        fixedActions.Children.Add(lockViewer);
        bar.SizeChanged+=(_,args)=>fixedActions.Orientation=args.NewSize.Width<450?Orientation.Vertical:Orientation.Horizontal;
        Grid.SetColumn(fixedActions,1);bar.Children.Add(fixedActions);
        Grid.SetRow(bar,3);_personalPreviewPane.Children.Add(bar);
        layout.Children.Add(files);layout.Children.Add(_personalPreviewPane);

        ArrangePersonalViewer();
        layout.SizeChanged+=(_,args)=>{bool wide=args.NewSize.Width>=650;if(wide!=_personalWideLayout){_personalWideLayout=wide;ArrangePersonalViewer();}};
        return layout;
    }

    private bool PreviewCurrent(long rev,long view,CancellationToken cancel)=>!cancel.IsCancellationRequested&&
        rev==_personalPreviewRevision&&PersonalCurrent(view)&&!_personalOperationBusy;

    private void ReleasePersonalPlayer()
    {
        var player=_personalPrivatePlayer;_personalPrivatePlayer=null;
        ResetPersonalAudio();
        var source=_personalPrivateSource;_personalPrivateSource=null;
        var stream=_personalPrivateStream;_personalPrivateStream=null;
        try{if(player!=null){player.IsMuted=true;player.Volume=0;player.Pause();}}catch(Exception){}
        try{if(player!=null)player.Source=null;}catch(Exception){}
        try{_personalPreviewMedia?.SetMediaPlayer(null);}catch(Exception){}
        try{player?.Dispose();}catch(Exception){}
        try{source?.Dispose();}catch(Exception){}
        try{stream?.Dispose();}catch(Exception){}
        if(_personalPreviewMedia!=null)_personalPreviewMedia.Visibility=Visibility.Collapsed;
    }

    private void ClearPersonalPreview()
    {
        ++_personalPreviewRevision;
        try{_personalPreviewCancel?.Cancel();}catch(ObjectDisposedException){}
        _personalPreviewCancel=null;
        ReleasePersonalPlayer();
        if(_personalPreviewImage!=null){_personalPreviewImage.Source=null;_personalPreviewImage.Visibility=Visibility.Visible;}
        if(_personalImageZoom!=null){_personalImageZoom.Visibility=Visibility.Visible;try{_personalImageZoom.ChangeView(0,0,1f,true);}catch(Exception){}}
        if(_personalPreviewName!=null)_personalPreviewName.Text="";
        if(_personalPreviewStatus!=null)_personalPreviewStatus.Text=PT(PersonalLabel.PreviewSelect);
        UpdatePersonalPreviewControls(false,false);
    }

    private void UpdatePersonalPreviewControls(bool playable,bool playing)
    {
        if(_personalPreviewPlay==null)return;
        _personalPreviewPlay.IsEnabled=playable;
        _personalPreviewPause!.IsEnabled=_personalPreviewStop!.IsEnabled=playing;
        _personalPreviewBack!.IsEnabled=_personalPreviewForward!.IsEnabled=playing;
        UpdatePersonalViewerControls();
    }

    private async Task RefreshPersonalPreviewAsync()
    {
        ClearPersonalPreview();
        if(PersonalPlaylistMode){RefreshPersonalStreamSelection();return;}
        if(PersonalCbMode){RefreshPersonalCbSelection();return;}
        var selection=PersonalSelection();
        if(selection.Length!=1||_personalPreviewName==null||!PersonalCurrent(_personalViewRevision)||_personalOperationBusy)return;
        var item=selection[0];var format=PersonalPreviewPolicy.Format(item.Name);
        _personalPreviewName.Text=item.Name;
        bool playable=format.Kind is PersonalPreviewKind.Video or PersonalPreviewKind.Audio;
        UpdatePersonalPreviewControls(playable,false);
        if(format.Kind is PersonalPreviewKind.None or PersonalPreviewKind.Audio)
        {_personalPreviewStatus!.Text=PT(playable?PersonalLabel.PreviewReady:PersonalLabel.PreviewUnavailable);return;}
        long revision=_personalPreviewRevision,view=_personalViewRevision;
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        _personalPreviewCancel=cts;cts.CancelAfter(TimeSpan.FromSeconds(15));
        var cancel=cts.Token;bool acquired=false;
        _personalPreviewStatus!.Text=PT(PersonalLabel.Working);
        try
        {
            await Task.Delay(250,cancel);await _personalPreviewSerial.WaitAsync(cancel);acquired=true;
            if(!PreviewCurrent(revision,view,cancel))return;
            string path=_personalStore!.OpenInternal(item);
            var file=await StorageFile.GetFileFromPathAsync(path).AsTask(cancel);
            if(!PreviewCurrent(revision,view,cancel))return;
            ImageSource? image;
            if(format.Kind==PersonalPreviewKind.Image)
            {
                if(!PersonalPreviewPolicy.ImageBytesAllowed(item.Bytes))throw new InvalidDataException();
                using var stream=await file.OpenReadAsync().AsTask(cancel);
                var decoder=await BitmapDecoder.CreateAsync(stream).AsTask(cancel);
                if(!PersonalPreviewPolicy.TryDimensions(decoder.PixelWidth,decoder.PixelHeight,out uint w,out uint h))throw new InvalidDataException();
                var transform=new BitmapTransform{ScaledWidth=w,ScaledHeight=h};
                using var bitmap=await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,transform,
                    ExifOrientationMode.RespectExifOrientation,ColorManagementMode.DoNotColorManage).AsTask(cancel);
                var source=new SoftwareBitmapSource();
                await source.SetBitmapAsync(bitmap).AsTask(cancel);image=source;
            }
            else
            {
                var clip=await MediaClip.CreateFromFileAsync(file).AsTask(cancel);
                var dimensions=clip.GetVideoEncodingProperties();
                if(!PersonalPreviewPolicy.TryDimensions(dimensions.Width,dimensions.Height,out uint w,out uint h))throw new InvalidDataException();
                var composition=new MediaComposition();composition.Clips.Add(clip);
                using var frame=await composition.GetThumbnailAsync(PersonalPreviewPolicy.ThumbnailTime(clip.OriginalDuration),
                    w>=h?(int)w:0,w<h?(int)h:0,VideoFramePrecision.NearestKeyFrame).AsTask(cancel);
                if(frame.Size>16L*1024*1024)throw new InvalidDataException();
                var source=new BitmapImage{AutoPlay=false};
                if(w>=h)source.DecodePixelWidth=(int)w;else source.DecodePixelHeight=(int)h;
                await source.SetSourceAsync(frame).AsTask(cancel);image=source;
            }
            // Revalidate both ownership and original file identity before rendering.
            if(!PreviewCurrent(revision,view,cancel))return;
            _personalStore.OpenInternal(item);
            _personalPreviewImage!.Source=image;
            _personalPreviewStatus.Text=PT(PersonalLabel.PreviewReady);UpdatePersonalViewerControls();
        }
        catch(Exception)
        {
            if(revision==_personalPreviewRevision&&PersonalCurrent(view)&&!_personalOperationBusy)
                _personalPreviewStatus!.Text=PT(PersonalLabel.PreviewUnavailable);
        }
        finally
        {
            if(acquired)_personalPreviewSerial.Release();
            if(ReferenceEquals(_personalPreviewCancel,cts))_personalPreviewCancel=null;
        }
    }

    private async Task PlayPersonalPreviewAsync()
    {
        if(!PersonalCurrent(_personalViewRevision)||_personalOperationBusy)return;
        if(_personalPrivatePlayer!=null){try{_personalPrivatePlayer.Play();}catch(Exception){}return;}
        if(PersonalPlaylistMode){PlayPersonalStream();return;}
        if(PersonalCbMode){await PlayPersonalCbAsync();return;}
        var items=PersonalSelection();if(items.Length!=1)return;
        var item=items[0];var format=PersonalPreviewPolicy.Format(item.Name);
        if(format.Kind is not (PersonalPreviewKind.Video or PersonalPreviewKind.Audio))return;
        ClearPersonalPreview();_personalPreviewName!.Text=item.Name;
        _personalPreviewStatus!.Text=PT(PersonalLabel.Working);
        long revision=_personalPreviewRevision,view=_personalViewRevision;
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        _personalPreviewCancel=cts;cts.CancelAfter(TimeSpan.FromSeconds(15));
        var cancel=cts.Token;bool acquired=false;
        IRandomAccessStream? stream=null;MediaSource? source=null;
        try
        {
            await _personalPreviewSerial.WaitAsync(cancel);acquired=true;
            if(!PreviewCurrent(revision,view,cancel))return;
            var file=await StorageFile.GetFileFromPathAsync(_personalStore!.OpenInternal(item)).AsTask(cancel);
            stream=await file.OpenReadAsync().AsTask(cancel);
            if(!PreviewCurrent(revision,view,cancel))return;
            _personalStore.OpenInternal(item);
            source=MediaSource.CreateFromStream(stream,format.Mime);
            var ownedSource=source;var ownedStream=stream;
            source=null;stream=null;
            StartPersonalPlayback(ownedSource,ownedStream,revision);
        }
        catch(Exception)
        {
            if(revision==_personalPreviewRevision&&PersonalCurrent(view))
            {ReleasePersonalPlayer();UpdatePersonalPreviewControls(true,false);_personalPreviewStatus!.Text=PT(PersonalLabel.PreviewUnavailable);}
        }
        finally
        {
            try{source?.Dispose();}catch(Exception){}
            try{stream?.Dispose();}catch(Exception){}
            if(acquired)_personalPreviewSerial.Release();
            if(ReferenceEquals(_personalPreviewCancel,cts))_personalPreviewCancel=null;
        }
    }

    // Shared local player/controls for app-owned media and explicit Personal
    // stream choices. Ownership of source and optional stream transfers here.
    private void StartPersonalPlayback(MediaSource source,IRandomAccessStream? stream,long revision)
    {
        _personalPrivateSource=source;_personalPrivateStream=stream;
        StopRadio();StopMusic();StopDivx();if(_liveStation!=null)StopLive();
        ResetPersonalAudio();_personalStretchMode=VideoAspectMode.Fit;
        var player=new MediaPlayer{AutoPlay=false,IsMuted=true,Volume=0};_personalPrivatePlayer=player;
        player.CommandManager.IsEnabled=false;
        player.SystemMediaTransportControls.IsEnabled=false;
        player.MediaFailed+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
        {
            if(!ReferenceEquals(_personalPrivatePlayer,player)||revision!=_personalPreviewRevision)return;
            ReleasePersonalPlayer();UpdatePersonalPreviewControls(true,false);
            _personalPreviewStatus!.Text=PT(PersonalLabel.PreviewUnavailable);
        });
        player.MediaEnded+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
        {
            if(ReferenceEquals(_personalPrivatePlayer,player)&&revision==_personalPreviewRevision)_=RefreshPersonalPreviewAsync();
        });
        _personalPreviewMedia!.SetMediaPlayer(player);
        ApplyPersonalAspect();_personalPreviewMedia.Visibility=Visibility.Visible;
        _personalPreviewImage!.Visibility=Visibility.Collapsed;
        if(_personalImageZoom!=null)_personalImageZoom.Visibility=Visibility.Collapsed;
        player.Source=source;player.Play();
        _personalPreviewStatus!.Text=PT(PersonalLabel.AudioMutedHint);UpdatePersonalPreviewControls(true,true);
    }

    private void SeekPersonalPreview(int delta)
    {
        try
        {
            if(!PersonalCurrent(_personalViewRevision)||_personalPrivatePlayer?.PlaybackSession is not {} session||!session.CanSeek)return;
            session.Position=TimeSpan.FromSeconds(Math.Clamp(session.Position.TotalSeconds+delta,0,session.NaturalDuration.TotalSeconds));
        }
        catch(Exception){}
    }
}
