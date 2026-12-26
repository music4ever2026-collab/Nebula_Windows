using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;
using Windows.Graphics;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private WindowPresentationState _windowPresentation;
    private AppWindowPresenter? _savedWindowPresenter;
    private OverlappedPresenterState? _savedWindowState;
    private RectInt32? _savedWindowBounds;
    private bool _windowPresentationClosing;
    private bool _changingPresentation;
    private bool _audioPaneWasOpen;
    private void InitializeWindowPresentation()
    {
        AppWindow.Changed+=WindowPresenterChanged;
        RootLayout.Loaded+=(_,_)=>TryApplyMainTitleBar();
        InitializeFocusedVideo();
        Closed+=(_,_)=>{_windowPresentationClosing=true;DetachFocusedVideo(false);DetachFocusedBrowser(false);try{AppWindow.Changed-=WindowPresenterChanged;}catch(Exception){}_savedWindowPresenter=null;_savedWindowBounds=null;};
        UpdateFullscreenButton();
    }
    private bool NativeFullscreen=>AppWindow.Presenter.Kind==AppWindowPresenterKind.FullScreen;
    private bool NativeCompact=>AppWindow.Presenter.Kind==AppWindowPresenterKind.CompactOverlay;
    private void WindowPresenterChanged(AppWindow sender,AppWindowChangedEventArgs args)
    {
        if(!args.DidPresenterChange||_changingPresentation||_windowPresentationClosing)return;
        DispatcherQueue.TryEnqueue(()=>
        {
            if(_windowPresentationClosing||_changingPresentation)return;
            if(_windowPresentation.Compact&&!NativeCompact)SetDivxCompact(false);
            else UpdateFullscreenButton();
        });
    }
    private void UpdateFullscreenButton()
    {
        if(_windowPresentationClosing||WindowFullscreenButton==null)return;
        SyncFocusedVideo();SyncFocusedBrowser();
        bool returnAtBottom=FocusedVideoRoot.Visibility==Visibility.Visible||FocusedBrowserRoot.Visibility==Visibility.Visible;
        bool focused=_windowPresentation.FocusedMedia;
#if NEBULA_PERSONAL
        focused|=_personalExpanded;
        returnAtBottom|=_personalExpanded&&_personalExpand!=null;
#endif
        WindowFullscreenBar.Visibility=returnAtBottom?Visibility.Collapsed:Visibility.Visible;
        // The global return control overlays content instead of reserving a grey row.
        WindowHeaderBrand.Visibility=focused?Visibility.Collapsed:Visibility.Visible;
        Grid.SetRow(WindowFullscreenBar,focused?2:0);
        WindowFullscreenBar.HorizontalAlignment=focused?HorizontalAlignment.Right:HorizontalAlignment.Stretch;
        WindowFullscreenBar.VerticalAlignment=focused?VerticalAlignment.Top:VerticalAlignment.Stretch;
        bool full=_windowPresentation.FullScreen||NativeFullscreen;
        var label=_resources.GetString(_windowPresentation.Compact||NativeCompact?"DivxCompactExit":full?"WindowFullscreenExit":"WindowFullscreenEnter");
        WindowFullscreenButton.Content=label;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(WindowFullscreenButton,label);
        ToolTipService.SetToolTip(WindowFullscreenButton,label);
        UpdateWeatherHeader();
    }
    private bool ApplyWindowPresentation()
    {
        if(_windowPresentationClosing||_changingPresentation)return false;
        _changingPresentation=true;
        try
        {
            var desired=_windowPresentation.Mode;
            var kind=AppWindow.Presenter.Kind;
            bool nativeImmersive=kind is AppWindowPresenterKind.FullScreen or AppWindowPresenterKind.CompactOverlay;
            if(desired!=WindowMode.Normal)
            {
                if(!nativeImmersive&&_savedWindowPresenter==null)
                {
                    // Record the ordinary presenter once, not the intervening fullscreen/compact presenter.
                    _savedWindowPresenter=AppWindow.Presenter;
                    _savedWindowState=(_savedWindowPresenter as OverlappedPresenter)?.State;
                    var position=AppWindow.Position;var size=AppWindow.Size;
                    _savedWindowBounds=_savedWindowState==OverlappedPresenterState.Restored
                        ?new RectInt32(position.X,position.Y,size.Width,size.Height):null;
                }
                if(desired==WindowMode.Compact&&!NativeCompact)
                {
                    var compact=CompactOverlayPresenter.Create();
                    compact.InitialSize=CompactOverlaySize.Medium;
                    AppWindow.SetPresenter(compact);
                    if(!NativeCompact)throw new InvalidOperationException();
                }
                else if(desired==WindowMode.FullScreen&&!NativeFullscreen)
                {
                    AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
                    if(!NativeFullscreen)throw new InvalidOperationException();
                }
            }
            else if(nativeImmersive||_savedWindowPresenter!=null)
            {
                if(nativeImmersive)
                {
                    if(_savedWindowPresenter is OverlappedPresenter presenter)AppWindow.SetPresenter(presenter);
                    else AppWindow.SetPresenter(AppWindowPresenterKind.Default);
                }
                if(AppWindow.Presenter is OverlappedPresenter overlapped)
                {
                    if(_savedWindowState==OverlappedPresenterState.Maximized&&overlapped.State!=OverlappedPresenterState.Maximized)
                        overlapped.Maximize();
                    else if(_savedWindowState==OverlappedPresenterState.Restored)
                    {
                        if(overlapped.State!=OverlappedPresenterState.Restored)overlapped.Restore();
                        if(_savedWindowBounds is RectInt32 bounds&&bounds.Width>0&&bounds.Height>0&&
                            DisplayArea.GetFromRect(bounds,DisplayAreaFallback.None) is {} display&&
                            WindowPresentationState.FitsWorkArea(bounds.X,bounds.Y,bounds.Width,bounds.Height,
                                display.OuterBounds.X,display.OuterBounds.Y,display.WorkArea.X,display.WorkArea.Y,display.WorkArea.Width,display.WorkArea.Height))
                            AppWindow.MoveAndResize(bounds);
                    }
                }
                else throw new InvalidOperationException();
                _savedWindowPresenter=null;_savedWindowState=null;_savedWindowBounds=null;
            }
            WindowPresentationError.Visibility=Visibility.Collapsed;
            return true;
        }
        catch(Exception)
        {
            if(_windowPresentation.Mode==WindowMode.Normal&&(NativeFullscreen||NativeCompact))
                try{AppWindow.SetPresenter(AppWindowPresenterKind.Default);}catch(Exception){}
            if(!NativeFullscreen&&!_windowPresentation.Compact&&_windowPresentation.App&&!_windowPresentation.FocusedMedia)
                _windowPresentation=_windowPresentation.WithApp(false);
            WindowPresentationError.Text=_resources.GetString("WindowFullscreenError");
            WindowPresentationError.Visibility=Visibility.Visible;
            return false;
        }
        finally{_changingPresentation=false;UpdateFullscreenButton();}
    }
    private void ToggleWindowFullscreen()
    {
        if(_windowPresentationClosing||_changingPresentation)return;
#if NEBULA_PERSONAL
        if(_personalExpanded){SetPersonalExpanded(false);if(!NativeFullscreen&&!_windowPresentation.FullScreen)return;}
#endif
        if(_windowPresentation.Compact||NativeCompact){SetDivxCompact(false);return;}
        if(_windowPresentation.FullScreen||NativeFullscreen)
        {
            // A global exit returns to ordinary windowed navigation, even
            // when a video/document temporarily requested focused media mode.
            _windowPresentation=_windowPresentation.WithApp(false);
            if(_windowPresentation.Live)SetLiveFullScreen(false);
            if(_windowPresentation.Audio)SetAudioFullscreen(false);
            if(_videoFullScreen)SetDivxFullScreen(false);
            if(_webFullScreen)
            {
                var core=_web?.CoreWebView2;
                BrowserFullScreen(false);
                if(core!=null)_=ExitDocumentFullscreenAsync(core);
            }
            _windowPresentation=_windowPresentation.ExitAll();
        }
        else if(LiveContent.Visibility==Visibility.Visible&&_livePlayback.Current!=null){SetLiveFullScreen(true);return;}
        else if(DivxContent.Visibility==Visibility.Visible&&_videoPlayer!=null){SetDivxFullScreen(true);return;}
        else if(BrowserContent.Visibility==Visibility.Visible&&_web!=null){BrowserFullScreen(true);return;}
        else if(_cockpitMode!=null){SetAudioFullscreen(true);return;}
        else _windowPresentation=_windowPresentation.WithApp(true);
        ApplyWindowPresentation();
    }
    private void SetAudioFullscreen(bool enabled)
    {
        if(_windowPresentationClosing||_windowPresentation.Audio==enabled)return;
        if(enabled)_audioPaneWasOpen=AppNavigation.IsPaneOpen;
        _windowPresentation=_windowPresentation.WithAudio(enabled);
        AppNavigation.IsPaneOpen=!enabled&&_audioPaneWasOpen;
        AppNavigation.IsPaneVisible=!enabled;
        PageTitle.Visibility=FooterLabel.Visibility=enabled?Visibility.Collapsed:Visibility.Visible;
        if(enabled){PageLayout.Padding=new Thickness(0);PageLayout.RowSpacing=0;}
        else ApplyStandardShellSpacing();
        if(!ApplyWindowPresentation()&&enabled){SetAudioFullscreen(false);WindowPresentationError.Text=_resources.GetString("WindowFullscreenError");WindowPresentationError.Visibility=Visibility.Visible;}
    }
    private static async Task ExitDocumentFullscreenAsync(CoreWebView2 core)
    {
        try{await core.ExecuteScriptAsync("if(document.fullscreenElement){document.exitFullscreen().catch(()=>{});}");}
        catch(Exception){/* Browser address/navigation remains reachable. */}
    }
    private void WindowFullscreen_Click(object sender,RoutedEventArgs e)=>ToggleWindowFullscreen();
    private bool WindowPopupOpen()=>RootLayout.XamlRoot!=null&&VisualTreeHelper.GetOpenPopupsForXamlRoot(RootLayout.XamlRoot).Count>0;
    private void WindowF12_Invoked(KeyboardAccelerator sender,KeyboardAcceleratorInvokedEventArgs args)
    {
        if(args.Handled||_windowPresentationClosing||WindowPopupOpen())return;
        args.Handled=true;ToggleWindowFullscreen();
    }
    private void WindowEscape_Invoked(KeyboardAccelerator sender,KeyboardAcceleratorInvokedEventArgs args)
    {
        // Dialogs own Escape; otherwise leave any immersive player mode.
        if(args.Handled||_windowPresentationClosing||WindowPopupOpen())return;
#if NEBULA_PERSONAL
        if(_personalExpanded){args.Handled=true;SetPersonalExpanded(false);return;}
#endif
        if(_windowPresentation.Compact||NativeCompact){args.Handled=true;SetDivxCompact(false);return;}
        if(!_windowPresentation.FullScreen&&!NativeFullscreen)return;
        args.Handled=true;ToggleWindowFullscreen();
    }
    private void AddBrowserWindowAccelerator(WebView2 web)
    {
        // WebView2 focus may route accelerators differently from native XAML
        // controls. Keep the independent touch return button reachable.
        web.KeyboardAcceleratorPlacementMode=KeyboardAcceleratorPlacementMode.Hidden;
        var f12=new KeyboardAccelerator{Key=global::Windows.System.VirtualKey.F12,ScopeOwner=web};
        f12.Invoked+=WindowF12_Invoked;web.KeyboardAccelerators.Add(f12);
    }
}
