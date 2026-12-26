using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Nebula.Windows.Personal;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private CancellationTokenSource? _personalAudioCancel;
    private ContentDialog? _personalAudioDialog;
    private bool _personalViewerPaneWasOpen;

    private void AddPersonalViewerControls(StackPanel controls)
    {
        _personalExpand=PersonalActionButton(PersonalLabel.ViewerExpand,"\uE740",()=>SetPersonalExpanded(!_personalExpanded));
        _personalPreviousImage=PersonalButton(PersonalLabel.ViewerPrevious);_personalPreviousImage.Click+=(_,_)=>NavigatePersonalImage(-1);
        _personalNextImage=PersonalButton(PersonalLabel.ViewerNext);_personalNextImage.Click+=(_,_)=>NavigatePersonalImage(1);
        _personalZoomIn=PersonalButton(PersonalLabel.ViewerZoomIn);_personalZoomIn.Click+=(_,_)=>ZoomPersonalImage(.5f);
        _personalZoomOut=PersonalButton(PersonalLabel.ViewerZoomOut);_personalZoomOut.Click+=(_,_)=>ZoomPersonalImage(-.5f);
        _personalFit=PersonalButton(PersonalLabel.ViewerFit);
        _personalFit.Click+=(_,_)=>ChangePersonalStretch();
        _personalAudio=PersonalButton(PersonalLabel.AudioUnlock);_personalAudio.Click+=async(_,_)=>await TogglePersonalAudioAsync();
        _personalVolume=new Slider{Minimum=0,Maximum=100,Value=0,StepFrequency=5,Width=110,Header=PT(PersonalLabel.AudioVolume),IsEnabled=false};
        _personalVolume.ValueChanged+=(_,args)=>
        {
            if(_personalVolumeUpdating||_personalPrivatePlayer==null||!_personalAudioGate.Allowed)return;
            try{float v=_personalAudioGate.Volume(args.NewValue/100);_personalPrivatePlayer.Volume=v;_personalPrivatePlayer.IsMuted=v==0;}catch(Exception){}
        };
        foreach(var item in new FrameworkElement[]{_personalPreviousImage,_personalNextImage,_personalZoomOut,_personalZoomIn,_personalFit,_personalAudio,_personalVolume})
            controls.Children.Add(item);
        UpdatePersonalViewerControls();
    }

    private void ArrangePersonalViewer()
    {
        if(_personalPreviewLayout==null||_personalPreviewPane==null||_personalPreviewList==null)return;
        var layout=_personalPreviewLayout;
        layout.ColumnDefinitions.Clear();layout.RowDefinitions.Clear();
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        if(!_personalExpanded)
        {
            if(_personalWideLayout)layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
            else layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(2,GridUnitType.Star)});
        }
        _personalPreviewList.Visibility=_personalExpanded?Visibility.Collapsed:Visibility.Visible;
        Grid.SetRow(_personalPreviewPane,_personalExpanded||_personalWideLayout?0:1);
        Grid.SetColumn(_personalPreviewPane,!_personalExpanded&&_personalWideLayout?1:0);
    }

    private void SetPersonalExpanded(bool expand)
    {
        if(expand&&(!PersonalCurrent(_personalViewRevision)||_personalOperationBusy||
            (_personalPreviewImage?.Source==null&&_personalPrivatePlayer==null)))return;
        if(_personalExpanded==expand)return;
        _personalExpanded=expand;
        if(_personalToolbar!=null)_personalToolbar.Visibility=expand?Visibility.Collapsed:Visibility.Visible;
        if(_personalHost!=null)_personalHost.RowSpacing=expand?0:8;
        if(_personalManager!=null)_personalManager.RowSpacing=expand?0:8;
        if(_personalPreviewPane!=null)_personalPreviewPane.RowSpacing=expand?0:6;
        if(_personalCategory!=null)_personalCategory.Visibility=expand?Visibility.Collapsed:Visibility.Visible;
        if(_personalManagerActions!=null)_personalManagerActions.Visibility=expand?Visibility.Collapsed:Visibility.Visible;
        if(_personalListStatus!=null)_personalListStatus.Visibility=expand?Visibility.Collapsed:Visibility.Visible;
        ArrangePersonalViewer();UpdatePersonalViewerControls();
        if(expand)
        {
            _personalViewerPaneWasOpen=AppNavigation.IsPaneOpen;
            AppNavigation.IsPaneOpen=false;AppNavigation.IsPaneVisible=false;
            PageTitle.Visibility=FooterLabel.Visibility=Visibility.Collapsed;
            PageLayout.Padding=new Thickness(0);PageLayout.RowSpacing=0;
            _personalOwnFullscreen=!NativeFullscreen&&!_windowPresentation.FullScreen&&!_windowPresentation.Compact;
            if(_personalOwnFullscreen){_windowPresentation=_windowPresentation.WithApp(true);if(!ApplyWindowPresentation()){_personalOwnFullscreen=false;SetPersonalExpanded(false);return;}}
            else UpdateFullscreenButton();
        }
        else
        {
            if(_personalActive&&!_personalClosing&&!_windowPresentationClosing)
            {
                AppNavigation.IsPaneVisible=true;AppNavigation.IsPaneOpen=_personalViewerPaneWasOpen;
                PageTitle.Visibility=FooterLabel.Visibility=Visibility.Visible;ApplyStandardShellSpacing();
            }
            else if(!_personalClosing&&!_windowPresentationClosing&&!_windowPresentation.FocusedMedia)
            {
                FooterLabel.Visibility=Visibility.Visible;
                if(!_commanderPage){AppNavigation.IsPaneVisible=true;AppNavigation.IsPaneOpen=_personalViewerPaneWasOpen;PageTitle.Visibility=Visibility.Visible;ApplyStandardShellSpacing();}
            }
            bool restore=_personalOwnFullscreen;_personalOwnFullscreen=false;
            if(restore&&!_personalClosing&&!_windowPresentationClosing)
            {_windowPresentation=_windowPresentation.WithApp(false);ApplyWindowPresentation();}
            else UpdateFullscreenButton();
        }
    }

    private PersonalItem[] PersonalImages()=>_personalFiles?.Items.OfType<PersonalItem>()
        .Where(x=>PersonalPreviewPolicy.Format(x.Name).Kind==PersonalPreviewKind.Image).ToArray()??[];

    private void NavigatePersonalImage(int delta)
    {
        if(!PersonalCurrent(_personalViewRevision)||_personalOperationBusy||PersonalPlaylistMode||_personalFiles==null)return;
        var selected=PersonalSelection();if(selected.Length!=1)return;
        var images=PersonalImages();int index=Array.IndexOf(images,selected[0]),next=index+delta;
        if(index<0||next<0||next>=images.Length)return;
        _personalFiles.SelectedItems.Clear();_personalFiles.SelectedItems.Add(images[next]);
    }

    private void ZoomPersonalImage(float delta)
    {
        if(_personalImageZoom==null||_personalPreviewImage?.Source==null||_personalPrivatePlayer!=null)return;
        try{_personalImageZoom.ChangeView(null,null,Math.Clamp(_personalImageZoom.ZoomFactor+delta,1f,5f));}catch(Exception){}
    }

    private void ChangePersonalStretch()
    {
        if(_personalPreviewMedia==null||_personalPrivatePlayer==null)return;
        _personalStretchMode=VideoTransportMath.Next(_personalStretchMode);
        ApplyPersonalAspect();UpdatePersonalViewerControls();
    }

    private void ApplyPersonalAspect()
    {
        if(_personalPreviewMedia!=null&&_personalVideoSurface!=null)
            FitVideoView(_personalPreviewMedia,_personalVideoSurface,_personalStretchMode);
    }

    private void UpdatePersonalViewerControls()
    {
        if(_personalExpand==null)return;
        bool current=PersonalCurrent(_personalViewRevision)&&!_personalOperationBusy;
        bool player=current&&_personalPrivatePlayer!=null;
        bool image=current&&!PersonalPlaylistMode&&_personalPreviewImage?.Source!=null&&PersonalSelection() is {Length:1} photos&&
            PersonalPreviewPolicy.Format(photos[0].Name).Kind==PersonalPreviewKind.Image;
        _personalExpand.Content=PT(_personalExpanded?PersonalLabel.ViewerExit:PersonalLabel.ViewerExpand);
        _personalExpand.IsEnabled=_personalExpanded||current&&(_personalPreviewImage?.Source!=null||player);
        if(image)
        {
            var images=PersonalImages();int index=Array.IndexOf(images,PersonalSelection()[0]);
            _personalPreviousImage!.IsEnabled=index>0;_personalNextImage!.IsEnabled=index>=0&&index<images.Length-1;
        }
        else if(_personalPreviousImage!=null)_personalPreviousImage.IsEnabled=_personalNextImage!.IsEnabled=false;
        _personalZoomIn!.IsEnabled=_personalZoomOut!.IsEnabled=image;
        _personalFit!.IsEnabled=player;
        _personalFit.Content=_personalStretchMode switch{VideoAspectMode.FourThree=>"4:3",VideoAspectMode.SixteenNine=>"16:9",
            VideoAspectMode.Fill=>PT(PersonalLabel.ViewerFill),VideoAspectMode.Zoom=>PT(PersonalLabel.ViewerZoom),_=>PT(PersonalLabel.ViewerFit)};
        _personalAudio!.Content=PT(_personalAudioGate.Allowed?PersonalLabel.AudioMute:PersonalLabel.AudioUnlock);
        _personalAudio.IsEnabled=player&&!_personalAudioBusy;
        _personalVolume!.IsEnabled=player&&_personalAudioGate.Allowed&&!_personalAudioBusy;
    }

    private void ResetPersonalAudio()
    {
        _personalAudioGate.Mute();
        try{_personalAudioCancel?.Cancel();}catch(ObjectDisposedException){}
        try{_personalAudioDialog?.Hide();}catch(Exception){}
        if(_personalVolume!=null)
        {
            _personalVolumeUpdating=true;_personalVolume.Value=0;_personalVolumeUpdating=false;
        }
    }

    private async Task TogglePersonalAudioAsync()
    {
        if(_personalPrivatePlayer is not {} player||!PersonalCurrent(_personalViewRevision)||_personalAudioBusy)return;
        if(_personalAudioGate.Allowed)
        {
            _personalAudioGate.Mute();player.IsMuted=true;player.Volume=0;_personalPreviewStatus!.Text=PT(PersonalLabel.AudioMutedHint);
            if(_personalVolume!=null){_personalVolumeUpdating=true;_personalVolume.Value=0;_personalVolumeUpdating=false;}
            UpdatePersonalViewerControls();return;
        }
        long view=_personalViewRevision,revision=_personalPreviewRevision;
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        _personalAudioCancel=cts;_personalAudioBusy=true;_personalAudioGate.Begin();UpdatePersonalViewerControls();
        try
        {
            for(int step=1;step<=PersonalAudioGate.Required;step++)
            {
                if(cts.IsCancellationRequested||!PersonalCurrent(view)||revision!=_personalPreviewRevision||!ReferenceEquals(player,_personalPrivatePlayer))return;
                var label=step switch{1=>PersonalLabel.AudioConfirm1,2=>PersonalLabel.AudioConfirm2,_=>PersonalLabel.AudioConfirm3};
                var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=PT(PersonalLabel.AudioUnlock),
                    Content=PersonalTextBlock(label),PrimaryButtonText=PT(step==PersonalAudioGate.Required?PersonalLabel.AudioUnlock:PersonalLabel.AudioContinue),
                    CloseButtonText=PT(PersonalLabel.AudioMute),DefaultButton=ContentDialogButton.Close};
                _personalAudioDialog=dialog;
                bool approved;
                try{approved=await dialog.ShowAsync()==ContentDialogResult.Primary;}
                finally{if(ReferenceEquals(_personalAudioDialog,dialog))_personalAudioDialog=null;}
                if(!approved||cts.IsCancellationRequested||!PersonalCurrent(view)||revision!=_personalPreviewRevision||!ReferenceEquals(player,_personalPrivatePlayer))
                    return;
                _personalAudioGate.Confirm(true);
            }
            if(!_personalAudioGate.Allowed)return;
            float volume=_personalAudioGate.Volume(.35);
            player.Volume=volume;player.IsMuted=false;_personalPreviewStatus!.Text=PT(PersonalLabel.PreviewReady);
            _personalVolumeUpdating=true;_personalVolume!.Value=volume*100;_personalVolumeUpdating=false;
        }
        catch(Exception){_personalAudioGate.Mute();}
        finally
        {
            if(!_personalAudioGate.Allowed&&ReferenceEquals(player,_personalPrivatePlayer))
            {_personalAudioGate.Mute();try{player.IsMuted=true;player.Volume=0;}catch(Exception){}}
            if(ReferenceEquals(_personalAudioCancel,cts))_personalAudioCancel=null;
            _personalAudioBusy=false;UpdatePersonalViewerControls();
        }
    }
}
