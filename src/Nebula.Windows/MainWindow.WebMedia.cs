using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Net.Http;
using System.Text.Json;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private bool _webFullScreen=>_windowPresentation.Browser;
    private bool _paneWasOpen;
    private WebView2? _focusedBrowser;
    private bool _movingFocusedBrowser;

    // Preserve the single existing browser session, moving its visual only
    // after fullscreen is requested and the native presenter is confirmed.
    private void SyncFocusedBrowser()
    {
        if(_windowPresentationClosing||_movingFocusedBrowser)return;
        if(!_webFullScreen||!NativeFullscreen||_web==null||BrowserContent.Visibility!=Visibility.Visible)
        {DetachFocusedBrowser(true);return;}
        if(ReferenceEquals(_focusedBrowser,_web))return;
        if(_focusedBrowser!=null)DetachFocusedBrowser(true);
        var web=_web;
        int originalIndex=WebHost.Children.IndexOf(web);
        if(originalIndex<0)return;
        _movingFocusedBrowser=true;
        try
        {
            WebHost.Children.RemoveAt(originalIndex);
            FocusedBrowserSurface.Children.Add(web);_focusedBrowser=web;
            var label=_resources.GetString("WindowFullscreenExit");
            FocusedBrowserExit.Content=label;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(FocusedBrowserExit,label);
            FocusedBrowserRoot.Visibility=Visibility.Visible;
        }
        catch(Exception)
        {
            _focusedBrowser=web;DetachFocusedBrowser(true);
        }
        finally{_movingFocusedBrowser=false;}
    }

    private void DetachFocusedBrowser(bool restore)
    {
        var web=_focusedBrowser;
        _focusedBrowser=null;
        if(FocusedBrowserRoot==null)return;
        FocusedBrowserRoot.Visibility=Visibility.Collapsed;
        if(web==null)return;
        try
        {
            int index=FocusedBrowserSurface.Children.IndexOf(web);
            if(index>=0)FocusedBrowserSurface.Children.RemoveAt(index);
            if(restore&&ReferenceEquals(web,_web)&&WebHost.Children.IndexOf(web)<0)WebHost.Children.Add(web);
        }
        catch(Exception)
        {
            // Keep the normal shell return control usable even when a native
            // visual transition failed. Explicit browser close can recover.
        }
    }

    private void BrowserFullScreen(bool enabled)
    {
        if (_webFullScreen == enabled) return;
        _windowPresentation=_windowPresentation.WithBrowser(enabled);
        if (enabled) _paneWasOpen = AppNavigation.IsPaneOpen;
        AppNavigation.IsPaneOpen = !enabled && _paneWasOpen;
        AppNavigation.IsPaneVisible = !enabled;
        PageTitle.Visibility = FooterLabel.Visibility = AddressRow.Visibility =
            BrowserHeaderScroll.Visibility = BrowserTools.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        if(enabled){PageLayout.Padding=new Thickness(0);PageLayout.RowSpacing=0;}
        else ApplyStandardShellSpacing();
        BrowserContent.RowSpacing = enabled ? 0 : 6;
        if(!ApplyWindowPresentation()&&enabled)
        {
            BrowserFullScreen(false);
            WindowPresentationError.Visibility=Visibility.Visible;
        }
    }

    private async void WebMedia_Click(object sender, RoutedEventArgs e)
    {
        if (_web?.CoreWebView2 is not { } core || _browserBusy) return;
        const string scan = """
            (() => Array.from(document.querySelectorAll('audio,video'))
              .filter(m => !m.mediaKeys && m.getClientRects().length > 0)
              .slice(0, 100).map(m => ({
                Url: (m.currentSrc || m.src || '').slice(0, 8192),
                Height: m.videoHeight || 0,
                Duration: Number.isFinite(m.duration) ? m.duration : 0
              })))()
            """;
        try
        {
            var json = await core.ExecuteScriptAsync(scan);
            if (_web?.CoreWebView2 != core) return;
            var media = (JsonSerializer.Deserialize<PageMedia[]>(json) ?? [])
                .Where(m => m?.Kind != null).DistinctBy(m => m.Url).Take(12).ToList();
            var content = new StackPanel { Spacing = 10 };
            if (media.Count == 0) content.Children.Add(new TextBlock
                { Text = _resources.GetString("WebMediaEmpty"), TextWrapping = TextWrapping.Wrap });
            var dialog = new ContentDialog
            {
                XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Title = _resources.GetString("WebMediaTitle"),
                CloseButtonText = _resources.GetString("GuideClose"),
                Content = new ScrollViewer { MaxHeight=Math.Min(420,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)), Content = content }
            };
            PageMedia? chosen = null;
            foreach (var item in media)
            {
                var uri = new Uri(item.Url);
                content.Children.Add(new TextBlock
                {
                    Text = $"{_resources.GetString("WebKind" + item.Kind)}  {item.Details}",
                    TextWrapping = TextWrapping.Wrap
                });
                content.Children.Add(new TextBlock
                {
                    Text=$"{uri.Host}{uri.AbsolutePath}",FlowDirection=FlowDirection.LeftToRight,
                    TextWrapping=TextWrapping.Wrap,MaxLines=4
                });
                if (item.Kind == "Stream") continue;
                var download = new Button { Content = _resources.GetString("WebDownload") };
                download.Click += (_, _) => { chosen = item; dialog.Hide(); };
                content.Children.Add(download);
            }
            await dialog.ShowAsync();
            if (chosen != null) await SaveWebMediaAsync(chosen);
        }
        catch (Exception) { WebStatus.Text = _resources.GetString("WebError"); }
    }

    private async Task SaveWebMediaAsync(PageMedia item)
    {
        if (item.Kind is not ("Video" or "Audio")) return;
        var uri = new Uri(item.Url);
        var extension = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
        var picker = new FileSavePicker
        {
            SuggestedFileName = System.Text.RegularExpressions.Regex.Replace(
                Path.GetFileNameWithoutExtension(uri.AbsolutePath), "[^a-zA-Z0-9_-]", "_")
        };
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeChoices.Add(_resources.GetString("WebKind" + item.Kind), new List<string> { extension });
        var file = await picker.PickSaveFileAsync();
        if (file == null || !Path.GetExtension(file.Path).Equals(extension, StringComparison.OrdinalIgnoreCase)) return;
        var temp = file.Path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            WebStatus.Text = _resources.GetString("LiveLoading");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(30));
            using var http = new HttpClient(new HttpClientHandler { UseCookies = false });
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            var type = response.Content.Headers.ContentType?.MediaType;
            if (type == null || !type.StartsWith(item.Kind + "/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
                await response.Content.CopyToAsync(stream, timeout.Token);
            File.Move(temp, file.Path, true);
            WebStatus.Text = file.Name;
        }
        finally { File.Delete(temp); }
    }
}
