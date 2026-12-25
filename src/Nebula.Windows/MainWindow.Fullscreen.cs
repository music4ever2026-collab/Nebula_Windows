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
    private void InitializeWindowPresentation()
    {
        Closed+=(_,_)=>{_windowPresentationClosing=true;_savedWindowPresenter=null;_savedWindowBounds=null;};
        UpdateFullscreenButton();
    }
    private bool NativeFullscreen=>AppWindow.Presenter.Kind==AppWindowPresenterKind.FullScreen;
    private void UpdateFullscreenButton()
    {
        if(_windowPresentationClosing||WindowFullscreenButton==null)return;
        bool full=_windowPresentation.FullScreen||NativeFullscreen;
        var label=_resources.GetString(full?"WindowFullscreenExit":"WindowFullscreenEnter");
        WindowFullscreenButton.Content=label;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(WindowFullscreenButton,label);
        ToolTipService.SetToolTip(WindowFullscreenButton,label);
    }
    private void ApplyWindowPresentation()
    {
        if(_windowPresentationClosing||_changingPresentation)return;
        _changingPresentation=true;
        try
        {
            if(_windowPresentation.FullScreen&&!NativeFullscreen)
            {
                _savedWindowPresenter=AppWindow.Presenter;
                _savedWindowState=(_savedWindowPresenter as OverlappedPresenter)?.State;
                var position=AppWindow.Position;var size=AppWindow.Size;
                _savedWindowBounds=_savedWindowState==OverlappedPresenterState.Restored
                    ?new RectInt32(position.X,position.Y,size.Width,size.Height):null;
                AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
            }
            else if(!_windowPresentation.FullScreen&&NativeFullscreen)
            {
                if(_savedWindowPresenter is {} presenter)AppWindow.SetPresenter(presenter);
                else AppWindow.SetPresenter(AppWindowPresenterKind.Default);
                if(AppWindow.Presenter is OverlappedPresenter overlapped)
                {
                    if(_savedWindowState==OverlappedPresenterState.Maximized&&overlapped.State!=OverlappedPresenterState.Maximized)
                        overlapped.Maximize();
                    else if(_savedWindowState==OverlappedPresenterState.Restored)
                    {
                        if(overlapped.State!=OverlappedPresenterState.Restored)overlapped.Restore();
                        // Restore the prior normal bounds only if that monitor/work area still exists.
                        if(_savedWindowBounds is RectInt32 bounds&&bounds.Width>0&&bounds.Height>0&&
                            DisplayArea.GetFromRect(bounds,DisplayAreaFallback.None) is {} display&&
                            WindowPresentationState.FitsWorkArea(bounds.X,bounds.Y,bounds.Width,bounds.Height,
                                display.OuterBounds.X,display.OuterBounds.Y,display.WorkArea.X,display.WorkArea.Y,display.WorkArea.Width,display.WorkArea.Height))
                            AppWindow.MoveAndResize(bounds);
                    }
                }
                _savedWindowPresenter=null;_savedWindowState=null;_savedWindowBounds=null;
            }
            WindowPresentationError.Visibility=Visibility.Collapsed;
        }
        catch(Exception)
        {
            // Recover to normal resizable chrome where possible; the touch
            // button always remains visible even if a presenter operation failed.
            if(!_windowPresentation.FullScreen&&NativeFullscreen)
                try{AppWindow.SetPresenter(AppWindowPresenterKind.Default);}catch(Exception){}
            if(!NativeFullscreen&&_windowPresentation.App&&!_windowPresentation.Video&&!_windowPresentation.Browser)
                _windowPresentation=_windowPresentation.WithApp(false);
            WindowPresentationError.Text=_resources.GetString("WindowFullscreenError");
            WindowPresentationError.Visibility=Visibility.Visible;
        }
        finally{_changingPresentation=false;UpdateFullscreenButton();}
    }
    private void ToggleWindowFullscreen()
    {
        if(_windowPresentationClosing||_changingPresentation)return;
        if(_windowPresentation.FullScreen||NativeFullscreen)
        {
            // A global exit returns to ordinary windowed navigation, even
            // when a video/document temporarily requested focused media mode.
            _windowPresentation=_windowPresentation.WithApp(false);
            if(_videoFullScreen)SetDivxFullScreen(false);
            if(_webFullScreen)
            {
                var core=_web?.CoreWebView2;
                BrowserFullScreen(false);
                if(core!=null)_=ExitDocumentFullscreenAsync(core);
            }
            _windowPresentation=_windowPresentation.ExitAll();
        }
        else _windowPresentation=_windowPresentation.WithApp(true);
        ApplyWindowPresentation();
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
        // Never steal Escape from a dialog, or the browser's/video's own
        // focused-media mode. F12 and the visible button always provide exit.
        if(args.Handled||_windowPresentationClosing||WindowPopupOpen()||!_windowPresentation.App||_windowPresentation.Video||_windowPresentation.Browser)return;
        args.Handled=true;ToggleWindowFullscreen();
    }
    private void AddBrowserWindowAccelerator(WebView2 web)
    {
        // WebView2 focus may route accelerators differently from native XAML
        // controls. Keep the independent, non-overlaid touch button reachable.
        var f12=new KeyboardAccelerator{Key=global::Windows.System.VirtualKey.F12,ScopeOwner=web};
        f12.Invoked+=WindowF12_Invoked;web.KeyboardAccelerators.Add(f12);
    }
}
