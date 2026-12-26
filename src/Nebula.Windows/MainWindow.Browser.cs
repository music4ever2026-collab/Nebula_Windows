using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Web.WebView2.Core;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private WebView2? _web;
    private List<Bookmark> _bookmarks = [];
    private bool _browserBusy,_bookmarksCanSave=true;
    private readonly DeferredSetup _browserSetup=new();
    private string BookmarkPath => Path.Combine(Path.GetDirectoryName(_liveCache)!, "browser-favorites.json");

    private void InitializeBrowser()
    {
        Closed+=(_,_)=>{if(_web!=null)CloseWeb();};
    }
    private void OpenBrowserPage()
    {
        if(_liveClosing)return;
        _browserSetup.Ensure(()=>
        {
            try
            {
                _bookmarks=BrowserLibrary.Read(BookmarkPath);
                WebFavorites.ItemsSource=_bookmarks;
            }
            catch(Exception){_bookmarksCanSave=false;WebStatus.Text=_resources.GetString("LiveLoadError");}
        });
    }

    private void CloseWeb()
    {
        InvalidateBrowserSource();_browserDocumentReady=false;
        BrowserFullScreen(false);
        DetachFocusedBrowser(false);
        var web = _web;
        _web = null;
        web?.Close();
        WebHost.Children.Clear();
        FocusedBrowserSurface.Children.Clear();
        WebLoading.Visibility = Visibility.Collapsed;
        WebStart.Visibility = Visibility.Visible;
        WebBack.IsEnabled = WebForward.IsEnabled = false;
    }

    private async Task<WebView2?> EnsureBrowserAsync()
    {
        if (_web != null) return _web;
        var web = new WebView2();
        AddBrowserWindowAccelerator(web);
        _web = web;
        WebHost.Children.Add(web);
        await web.EnsureCoreWebView2Async();
        if (web != _web) return null;
        var core = web.CoreWebView2;
        core.ContainsFullScreenElementChanged += (_, _) =>
        {
            // Finish the WebView2 callback before changing its visual parent.
            var full=core.ContainsFullScreenElement;
            DispatcherQueue.TryEnqueue(()=>{if(web==_web)BrowserFullScreen(full);});
        };
        core.NavigationStarting += (_, args) =>
        {
            if (web != _web || !BrowserLibrary.WebUrl(args.Uri))
            {
                args.Cancel = true;
                return;
            }
            _browserDocumentReady=false;_browserSourceNavigationId=args.NavigationId;
            BrowserSourceNavigationStarted(args.NavigationId,args.Uri);
            WebAddress.Text = args.Uri;
            WebLoading.Visibility = Visibility.Visible;
            WebStatus.Text = "";
        };
        core.NavigationCompleted += (_, args) =>
        {
            if (web != _web) return;
            if(args.NavigationId!=_browserSourceNavigationId)return;
            _browserDocumentReady=args.IsSuccess;
            BrowserSourceNavigationCompleted(args.NavigationId,args.IsSuccess,core.Source);
            WebLoading.Visibility = Visibility.Collapsed;
            if (!args.IsSuccess && args.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
            {
                LogDiagnostic(DiagnosticModule.Browser,DiagnosticCode.Failed);
                WebStatus.Text = _resources.GetString("WebError");
            }
        };
        core.SourceChanged+=(_,_)=>{if(web==_web)BrowserSourceAddressChanged(core);};
        core.HistoryChanged += (_, _) =>
        {
            if (web != _web) return;
            WebBack.IsEnabled = core.CanGoBack;
            WebForward.IsEnabled = core.CanGoForward;
        };
        core.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            if (web == _web && BrowserLibrary.WebUrl(args.Uri)) core.Navigate(args.Uri);
        };
        return web;
    }

    private async Task NavigateWebAsync(string input)
    {
        if (_browserBusy||_liveClosing) return;
        OpenBrowserPage();
        var uri = BrowserLibrary.Address(input);
        if (uri == null)
        {
            WebStatus.Text = _resources.GetString("WebError");
            return;
        }
        _browserBusy = true;
        try
        {
            WebStart.Visibility = Visibility.Collapsed;
            var web = await EnsureBrowserAsync();
            if(web!=null){web.CoreWebView2.Navigate(uri.AbsoluteUri);LogDiagnostic(DiagnosticModule.Browser,DiagnosticCode.Opened);}
        }
        catch (Exception)
        {
            LogDiagnostic(DiagnosticModule.Browser,DiagnosticCode.Failed);
            CloseWeb();
            WebStatus.Text = _resources.GetString("WebError");
        }
        finally { _browserBusy = false; }
    }

    private async void WebGo_Click(object sender, RoutedEventArgs e) => await NavigateWebAsync(WebAddress.Text);
    private async void WebAddress_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != global::Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        await NavigateWebAsync(WebAddress.Text);
    }

    private void WebHome_Click(object sender, RoutedEventArgs e)
    {
        CloseWeb();
        WebAddress.Text = WebStatus.Text = "";
    }

    private void WebBack_Click(object sender, RoutedEventArgs e)
    {
        if (_web?.CanGoBack == true) _web.GoBack();
    }

    private void WebForward_Click(object sender, RoutedEventArgs e)
    {
        if (_web?.CanGoForward == true) _web.GoForward();
    }

    private void WebReload_Click(object sender, RoutedEventArgs e)
    {
        if (!_browserBusy) _web?.Reload();
    }

    private async void WebFavorites_Click(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Bookmark bookmark) await NavigateWebAsync(bookmark.Address);
    }

    private void StoreBookmarks(List<Bookmark> items, string key)
    {
        if(!_browserSetup.IsReady||!_bookmarksCanSave){WebStatus.Text=_resources.GetString("LiveLoadError");return;}
        try
        {
            BrowserLibrary.Save(BookmarkPath, items);
            WebFavorites.ItemsSource = _bookmarks = items;
            WebStatus.Text = _resources.GetString(key);
        }
        catch (Exception) { WebStatus.Text = _resources.GetString("LiveLoadError"); }
    }

    private void WebFavorite_Click(object sender, RoutedEventArgs e)
    {
        if (_browserBusy || _web?.CoreWebView2 is not { } core || !BrowserLibrary.WebUrl(core.Source)) return;
        if (_bookmarks.Any(b => b.Address == core.Source)) return;
        if (_bookmarks.Count >= BrowserLibrary.Limit)
        {
            WebStatus.Text = _resources.GetString("WebLimit");
            return;
        }
        var title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? core.Source : core.DocumentTitle;
        StoreBookmarks([.. _bookmarks, new Bookmark(title, core.Source)], "WebAdded");
    }

    private async Task<bool> ConfirmWebAsync(string key, string details)
    {
        var dialog = new ContentDialog
        {
            XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Title = _resources.GetString(key), Content = details,
            PrimaryButtonText = _resources.GetString(key),
            CloseButtonText = _resources.GetString("RadioDialogCancel"), DefaultButton = ContentDialogButton.Close
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async void WebRemove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is Bookmark item &&
            await ConfirmWebAsync("GuideRemove", item.Title))
            StoreBookmarks(_bookmarks.Where(b => b != item).ToList(), "WebRemoved");
    }

    private async void WebClear_Click(object sender, RoutedEventArgs e)
    {
        if (_browserBusy || !await ConfirmWebAsync("WebClearLabel", _resources.GetString("WebClearInfo"))) return;
        _browserBusy = true;
        try
        {
            CloseWeb();
            var web = await EnsureBrowserAsync();
            if (web == null) return;
            await web.CoreWebView2.Profile.ClearBrowsingDataAsync();
            WebAddress.Text = "";
            WebStatus.Text = _resources.GetString("WebCleared");
        }
        catch (Exception) { WebStatus.Text = _resources.GetString("WebError"); }
        finally { CloseWeb(); _browserBusy = false; }
    }
}
