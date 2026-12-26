using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Net.Http;
using System.Text.Json;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private static readonly HttpClient LiveHttp = new(new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(12)
    }) { Timeout = TimeSpan.FromSeconds(45), MaxResponseContentBufferSize = 64 * 1024 * 1024 };
    private readonly CancellationTokenSource _liveLifetime = new();
    private readonly LivePlaybackSlot<LivePlaybackSession> _livePlayback = new();
    private bool _liveClosing;
    private readonly string _liveCache = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NEBULA", "Windows", "live-tv.json");
    private bool _liveStarted;
    private List<TvEntry> _channels = [];
    private TvGuide? _guide;
    private TvEntry? _liveStation;
    private bool _livePaneWasOpen;

    private void InitializeLive()
    {
        InitializeGuide();
        LiveFullscreenButton.Content=_resources.GetString("DivxFullScreen");
        ApplyLiveAspect(_liveVideoAspect);
        Closed += (_, _) =>
        {
            _liveClosing=true;
            _liveLifetime.Cancel();
            ReleaseLivePlayback();
        };
    }

    private static async Task DownloadLiveFileAsync(string url,string path,CancellationToken token)
    {
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(45));
        using var request=new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.UserAgent.ParseAdd("NebulaStream/1.0 (Windows)");
        using var response=await LiveHttp.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,budget.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength is >LiveFeedStorage.MaxBytes)throw new InvalidDataException("Media list size limit.");
        await using var source=await response.Content.ReadAsStreamAsync(budget.Token).ConfigureAwait(false);
        await using var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous);
        await LiveFeedStorage.CopyBoundedAsync(source,target,LiveFeedStorage.MaxBytes,budget.Token).ConfigureAwait(false);
        await target.FlushAsync(budget.Token).ConfigureAwait(false);
    }

    private async void RefreshLive_Click(object sender, RoutedEventArgs e) => await LoadLiveAsync(false);

    private async Task LoadLiveAsync(bool initial)
    {
        _liveStarted = true;
        RefreshLive.IsEnabled = false;
        var token = _liveLifetime.Token;
        LiveStatus.Text = _resources.GetString("LiveLoading");
        try
        {
            if (initial)
            {
                await EnsurePlaylistLibraryAsync();
                if (_library.Active != null)
                {
                    LiveStatus.Text = "";
                    return;
                }
            }
            if (_channels.Count == 0 && File.Exists(_liveCache))
            {
                try
                {
                    var saved=await LiveFeedStorage.ReadCatalogAsync(_liveCache,token);
                    _channels=saved;
                    if(_library.Active==null)UpdateGroups();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { }
            }
            var entries = new List<TvEntry>();
            var failures = new List<string>();
            foreach (var feed in LiveCatalog.Feeds)
            {
                string? temporary=null;
                try
                {
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(18));
                    temporary=LiveFeedStorage.TempFor(_liveCache);
                    await DownloadLiveFileAsync(feed.Url,temporary,timeout.Token);
                    var parsed=await Task.Run(()=>LiveFeedStorage.ParseFile(temporary,feed.Provider,token),token);
                    if(parsed.Count>LiveFeedStorage.MaxEntries-entries.Count)throw new InvalidDataException("Merged television list limit.");
                    entries.AddRange(parsed);
                }
                catch(Exception ex) when(ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException or UnauthorizedAccessException)
                {
                    token.ThrowIfCancellationRequested();failures.Add(feed.Provider);
                }
                finally{if(temporary!=null)LiveFeedStorage.DeleteTemp(temporary);}
            }
            var fresh = await Task.Run(() => LiveCatalog.Merge(entries), token);
            entries.Clear();
            if (fresh.Count == 0)
            {
                if (_library.Active == null) LiveStatus.Text = _resources.GetString(_channels.Count > 0 ? "LiveCached" : "RadioSearchError");
                return;
            }
            _channels = fresh;
            if (_library.Active == null) UpdateGroups();
            if (_library.Active == null) LiveStatus.Text = failures.Count == 0 ? "" : _resources.GetString("RadioSearchError") + " " + string.Join(", ", failures);
            if (failures.Count == 0)
            {
                await LiveFeedStorage.SaveCatalogAsync(_liveCache,fresh,token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception) { LiveStatus.Text = _resources.GetString("LiveLoadError"); }
        finally { if (!token.IsCancellationRequested) RefreshLive.IsEnabled = true; }
    }

    private void LiveQuery_Changed(object sender, TextChangedEventArgs e)
    {
        if (LiveStations != null) FilterLive();
    }

    private void FilterLive()
    {
        var query = LiveQuery.Text.Trim();
        var group = LiveGroup.SelectedIndex > 0 ? LiveGroup.SelectedItem as string : null;
        LiveStations.ItemsSource = _groupChannels
            .Where(c => group == null || c.Group == group)
            .Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                c.Group.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(c=>new StationLabel(c)).ToList();
    }

    private sealed class StationLabel(TvEntry station)
    {
        public TvEntry Station { get; } = station;
        public override string ToString() => Station.Name;
    }

    private void LiveStations_Click(object sender, ItemClickEventArgs e)
    {
        if (_liveClosing||e.ClickedItem is not StationLabel selected) return;
        LiveSources.SelectedIndex = -1;
        _liveStation = selected.Station;
        LiveTitle.Text = _liveStation.Name;
        UpdateLiveLogo();
        LiveSources.ItemsSource = _liveStation.Sources.Select((s, i) => $"{i + 1} · {s.Provider}").ToList();
        LiveSources.SelectedIndex = 0;
        if(!TabletLayoutPolicy.SplitVideo(LiveMediaScroll.ActualWidth))
            LiveMediaScroll.ChangeView(null,0,null,true);
        ShowGuide();
    }

    private void LiveSources_Changed(object sender, SelectionChangedEventArgs e)
    {
        int index = LiveSources.SelectedIndex;
        if (_liveClosing||_liveStation == null || index < 0 || index >= _liveStation.Sources.Length) return;
        ReleaseLivePlayback();
        if(_ringingAlarm!=null)StopAlarm();
        try
        {
            StopRadio();
            StopMusic();
            StopDivx();
            LiveStatus.Text = "";
            var session=new LivePlaybackSession(new Uri(_liveStation.Sources[index].Url));
            session.Player.Volume=VideoTransportMath.Volume(_liveVideoVolume);
            _livePlayback.Own(session);
            UpdateWeatherHeader();
            // Create the view and native player only for an explicitly selected source.
            session.View=new MediaPlayerElement {AreTransportControlsEnabled=true,AutoPlay=false,Stretch=Microsoft.UI.Xaml.Media.Stretch.Uniform};
            session.View.SetMediaPlayer(session.Player);
            LiveVideoHost.Children.Add(session.View);
            ApplyLiveAspect(_liveVideoAspect);
            LiveAspectButton.IsEnabled=LiveFullscreenButton.IsEnabled=true;
            session.Player.MediaFailed+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(_liveClosing||!_livePlayback.IsCurrent(session))return;
                LogDiagnostic(DiagnosticModule.LiveTv,DiagnosticCode.Failed);
                ReleaseLivePlayback();
                LiveStatus.Text=_resources.GetString("RadioPlaybackError");
            });
            session.Player.Source=session.Source;
            session.Player.Play();
            LogDiagnostic(DiagnosticModule.LiveTv,DiagnosticCode.Started);
        }
        catch(Exception)
        {
            LogDiagnostic(DiagnosticModule.LiveTv,DiagnosticCode.Failed);
            ReleaseLivePlayback();
            if(!_liveClosing)LiveStatus.Text=_resources.GetString("RadioPlaybackError");
        }
    }

    private void LiveFullscreen_Click(object sender,RoutedEventArgs e)=>SetLiveFullScreen(!_windowPresentation.Live);

    private void SetLiveFullScreen(bool enabled)
    {
        if(_liveClosing||_windowPresentationClosing||_windowPresentation.Live==enabled||enabled&&_livePlayback.Current==null)return;
        if(enabled)_livePaneWasOpen=AppNavigation.IsPaneOpen;
        _windowPresentation=_windowPresentation.WithLive(enabled);
        AppNavigation.IsPaneOpen=!enabled&&_livePaneWasOpen;
        AppNavigation.IsPaneVisible=!enabled;
        var show=enabled?Visibility.Collapsed:Visibility.Visible;
        PageTitle.Visibility=FooterLabel.Visibility=LiveListPane.Visibility=LiveTitleRow.Visibility=LiveVideoControls.Visibility=LiveShows.Visibility=show;
        AdaptVideoLayout(true);
        LiveVideoPane.RowSpacing=enabled?0:10;
        LiveGuideRow.Height=enabled?new GridLength(0):new GridLength(2,GridUnitType.Star);
        if(enabled){PageLayout.Padding=new Thickness(0);PageLayout.RowSpacing=0;}
        else ApplyStandardShellSpacing();
        if(!ApplyWindowPresentation()&&enabled){SetLiveFullScreen(false);WindowPresentationError.Text=_resources.GetString("WindowFullscreenError");WindowPresentationError.Visibility=Visibility.Visible;}
    }

    private void LiveStop_Click(object sender, RoutedEventArgs e) => StopLive();

    private void StopLive()
    {
        if(_livePlayback.Current!=null)LogDiagnostic(DiagnosticModule.LiveTv,DiagnosticCode.Stopped);
        _liveStation = null;
        ReleaseLivePlayback();
        if(_liveClosing)return;
        UpdateLiveLogo();
        LiveSources.ItemsSource = null;
        LiveTitle.Text = "";
        LiveShows.ItemsSource = null;
    }

    private void ReleaseLivePlayback()
    {
        if(!_liveClosing){if(_windowPresentation.Live)SetLiveFullScreen(false);LiveAspectButton.IsEnabled=LiveFullscreenButton.IsEnabled=false;}
        if(_livePlayback.Current==null)return;
        try{_liveVideoVolume=VideoTransportMath.Volume(_livePlayback.Current.Player.Volume);}catch(Exception){}
        // The slot invalidates pending callbacks before Pause/Dispose.
        try{_livePlayback.Clear();}
        finally
        {
            try{LiveVideoHost.Children.Clear();}catch(Exception){}
            UpdateWeatherHeader();
        }
    }

    private sealed class LivePlaybackSession:IDisposable
    {
        internal MediaSource Source {get;}
        internal MediaPlayer Player {get;}
        internal MediaPlayerElement? View {get;set;}

        internal LivePlaybackSession(Uri uri)
        {
            Source=MediaSource.CreateFromUri(uri);
            try{Player=new MediaPlayer();}
            catch
            {
                try{Source.Dispose();}catch(Exception){}
                throw;
            }
        }
        public void Dispose()
        {
            // Each cleanup is independent: a failing control must not retain audio or source.
            try{Player.Pause();}catch(Exception){}
            try{Player.Source=null;}catch(Exception){}
            try{View?.SetMediaPlayer(null);}catch(Exception){}
            View=null;
            try{Player.Dispose();}catch(Exception){}
            try{Source.Dispose();}catch(Exception){}
        }
    }

    private void ShowGuide()
    {
        if (_guide == null) return;
        var now = DateTimeOffset.Now;
        var id = _liveStation == null ? null : _guide.Resolve(_liveStation);
        var rows = _guide.Shows.Where(s => s.End > now && s.Channel.Equals(id, StringComparison.OrdinalIgnoreCase))
            .Select(s => $"{s.Start.LocalDateTime:g} – {s.End.LocalDateTime:t}   {s.Title}").ToList();
        if (rows.Count == 0) rows.Add(_resources.GetString("LiveNoGuide"));
        LiveShows.ItemsSource = rows;
    }
}
