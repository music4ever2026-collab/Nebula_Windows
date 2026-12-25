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
    private List<TvEntry> _visibleChannels = [];
    private TvGuide? _guide;
    private TvEntry? _liveStation;

    private void InitializeLive()
    {
        InitializeGuide();
        Closed += (_, _) =>
        {
            _liveClosing=true;
            _liveLifetime.Cancel();
            ReleaseLivePlayback();
        };
    }

    private static async Task<byte[]> DownloadAsync(string url, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("NebulaStream/1.0 (Windows)");
        using var response = await LiveHttp.SendAsync(request, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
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
                await OpenLibraryAsync();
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
                    var cached = await File.ReadAllTextAsync(_liveCache, token);
                    var saved = JsonSerializer.Deserialize<List<TvEntry>>(cached);
                    if (saved is { Count: > 0 } && saved.All(c => c?.Name != null && c.Group != null &&
                        c.Sources is { Length: > 0 } && c.Sources.All(s =>
                            Uri.TryCreate(s?.Url, UriKind.Absolute, out var u) && u.Scheme == "https")))
                    {
                        _channels = saved;
                        if (_library.Active == null) UpdateGroups();
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            }
            var entries = new List<TvEntry>();
            var failures = new List<string>();
            foreach (var feed in LiveCatalog.Feeds)
            {
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(18));
                    var bytes = await DownloadAsync(feed.Url, timeout.Token);
                    entries.AddRange(await Task.Run(() =>
                        LiveCatalog.Parse(System.Text.Encoding.UTF8.GetString(bytes), feed.Provider), token));
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
                {
                    token.ThrowIfCancellationRequested();
                    failures.Add(feed.Provider);
                }
            }
            var fresh = await Task.Run(() => LiveCatalog.Merge(entries), token);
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
                Directory.CreateDirectory(Path.GetDirectoryName(_liveCache)!);
                await File.WriteAllTextAsync(_liveCache + ".tmp", JsonSerializer.Serialize(fresh), token);
                File.Move(_liveCache + ".tmp", _liveCache, true);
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
        _visibleChannels = _groupChannels
            .Where(c => group == null || c.Group == group)
            .Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                c.Group.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        LiveStations.ItemsSource = _visibleChannels.Select(c => new StationLabel(c)).ToList();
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
            _livePlayback.Own(session);
            // Create the view and native player only for an explicitly selected source.
            session.View=new MediaPlayerElement {AreTransportControlsEnabled=true,AutoPlay=false};
            session.View.SetMediaPlayer(session.Player);
            LiveVideoHost.Children.Add(session.View);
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
        if(_livePlayback.Current==null)return;
        // The slot invalidates pending callbacks before Pause/Dispose.
        try{_livePlayback.Clear();}
        finally
        {
            try{LiveVideoHost.Children.Clear();}catch(Exception){}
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
