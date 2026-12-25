using System.Collections.ObjectModel;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.ApplicationModel.Resources;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private static readonly HttpClient RadioHttp = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10) }) { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly ResourceLoader _resources = new();
    private readonly ObservableCollection<RadioStation> _radioResults = new();
    private readonly ObservableCollection<RadioStation> _radioFavorites = new();
    private readonly MediaPlayer _radioPlayer = new();
    private readonly string _favoritesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NEBULA", "Windows", "radio-favorites.json");
    private bool _isInitializingLanguageSelector = true;
    private RadioStation? _currentStation;

    public MainWindow()
    {
        InitializeComponent();
        InitializeWindowPresentation();
        InitializeCockpit();
        var language = LanguagePreferenceStore.Load() ?? LanguagePreferenceStore.GetSystemLanguage();
        LanguageSelector.SelectedValue = language;
        _isInitializingLanguageSelector = false;
        RootLayout.FlowDirection = language is "ar" or "fa" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        RadioResultsList.ItemsSource = _radioResults;
        RadioFavoritesList.ItemsSource = _radioFavorites;
        RadioMediaElement.SetMediaPlayer(_radioPlayer);
        InitializeLive();
        InitializeMusic();
        InitializeBrowser();
        InitializeDivx();
        InitializeCommander();
        InitializeEbook();
        InitializeDiscovery();
        InitializeSleep();
        LoadRadioFavorites();
        InitializeAlarm();
        RadioPlaybackStatus.Text = _resources.GetString("RadioPlaybackReady");
        AppNavigation.SelectedItem = AppNavigation.MenuItems[0];
        ShowPage("home");
    }

    private void AppNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string page) ShowPage(page);
    }

    private void LanguageSelector_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isInitializingLanguageSelector || LanguageSelector.SelectedValue is not string language) return;
        LanguagePreferenceStore.Save(language);
    }

    private void ShowPage(string page)
    {
        if((page!="radio"&&_cockpitMode=="radio")||(page!="music"&&_cockpitMode=="music"))CloseCockpit();
        if (page != "commander") LeaveCommanderPage();
        if (page != "ebook") LeaveEbookPage();
        if (page != "discovery") LeaveDiscoveryPage();
        var isHome = page == "home";
        var isSettings = page == "settings";
        var isRadio = page == "radio";
        HomeContent.Visibility = isHome ? Visibility.Visible : Visibility.Collapsed;
        SettingsContent.Visibility = isSettings ? Visibility.Visible : Visibility.Collapsed;
        RadioContent.Visibility = isRadio ? Visibility.Visible : Visibility.Collapsed;
        LiveContent.Visibility = page == "live" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "live" && !_liveStarted) _ = LoadLiveAsync(true);
        if (page != "live") GuidePanel.Visibility = Visibility.Collapsed;
        if (page != "live" && _liveStation != null) StopLive();
        MusicContent.Visibility = page == "music" ? Visibility.Visible : Visibility.Collapsed;
        if(page=="music")OpenMusicPage();else LeaveMusicPage();
        BrowserContent.Visibility = page == "browser" ? Visibility.Visible : Visibility.Collapsed;
        DivxContent.Visibility = page == "divx" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "divx") OpenDivxPage(); else LeaveDivxPage();
        if (page != "browser" && _web != null) CloseWeb();
        CommanderContent.Visibility = page == "commander" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "commander") OpenCommanderPage();
        EbookContent.Visibility = page == "ebook" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "ebook") OpenEbookPage();
        DiscoveryContent.Visibility = page == "discovery" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "discovery") OpenDiscoveryPage();
        var resourceKey = page switch
        {
            "home" => "PageHome", "live" => "PageLive", "radio" => "PageRadio",
            "music" => "PageMusic", "divx" => "PageDivx", "commander" => "PageCommander", "ebook" => "PageEbook", "discovery" => "PageDiscovery", "browser" => "PageBrowser", "settings" => "PageSettings",
            _ => "PageDefault"
        };
        PageTitle.Text = _resources.GetString(resourceKey);
    }

    private async void RadioSearchButton_Click(object sender, RoutedEventArgs e) => await SearchRadioStations();

    private async void RadioSearchBox_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == global::Windows.System.VirtualKey.Enter) { e.Handled = true; await SearchRadioStations(); }
    }

    private async Task SearchRadioStations()
    {
        var term = RadioSearchBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(term)) { RadioErrorText.Text = _resources.GetString("RadioSearchEmpty"); return; }
        RadioErrorText.Text = string.Empty;
        _radioResults.Clear();
        var encoded = Uri.EscapeDataString(term);
        var path = "/json/stations/search?name=" + encoded + "&limit=60&hidebroken=true&order=clickcount&reverse=true";
        var endpoints = await DiscoverRadioBrowserEndpoints();
        foreach (var endpoint in endpoints)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint + path);
                request.Headers.UserAgent.ParseAdd("NEBULA-Stream/1.0 (Windows)");
                request.Headers.Accept.ParseAdd("application/json");
                using var response = await RadioHttp.SendAsync(request);
                if (!response.IsSuccessStatusCode) continue;
                await using var stream = await response.Content.ReadAsStreamAsync();
                var stations = await JsonSerializer.DeserializeAsync<List<RadioBrowserStation>>(stream, JsonOptions);
                foreach (var station in stations ?? [])
                {
                    var address = string.IsNullOrWhiteSpace(station.UrlResolved) ? station.Url : station.UrlResolved;
                    if (!Uri.TryCreate(address, UriKind.Absolute, out var streamUri) || streamUri.Scheme is not ("http" or "https")) continue;
                    _radioResults.Add(new RadioStation
                    {
                        Name = string.IsNullOrWhiteSpace(station.Name) ? streamUri.Host : station.Name.Trim(),
                        Url = streamUri.ToString(), Country = station.Country ?? string.Empty,
                        Bitrate = station.Bitrate > 0 ? $"{station.Bitrate} kbps" : string.Empty,
                        StationUuid = station.StationUuid ?? string.Empty, Language = station.Language ?? string.Empty,
                        Tags = station.Tags ?? string.Empty, Favicon = station.Favicon ?? string.Empty
                    });
                }
                if (_radioResults.Count == 0) RadioErrorText.Text = _resources.GetString("RadioNoResults");
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or SocketException)
            {
                // Try the next discovered mirror or stable fallback.
            }
        }
        RadioErrorText.Text = _resources.GetString("RadioSearchError");
    }

    private static async Task<IReadOnlyList<string>> DiscoverRadioBrowserEndpoints()
    {
        var discovered = new List<string>();
        try
        {
            var addresses = await Dns.GetHostAddressesAsync("all.api.radio-browser.info");
            foreach (var address in addresses)
            {
                try
                {
                    var host = await Dns.GetHostEntryAsync(address);
                    var canonicalName = host.HostName.Trim().TrimEnd('.').ToLowerInvariant();
                    if (canonicalName.EndsWith(".api.radio-browser.info", StringComparison.Ordinal))
                        discovered.Add("https://" + canonicalName);
                }
                catch (SocketException) { }
            }
        }
        catch (SocketException) { }
        return discovered.Append("https://de1.api.radio-browser.info")
            .Append("https://all.api.radio-browser.info")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(_ => Guid.NewGuid()).ToArray();
    }

    private async void RadioAddCustomButton_Click(object sender, RoutedEventArgs e)
    {
        var nameBox = new TextBox { PlaceholderText = _resources.GetString("RadioCustomNamePlaceholder"), MinWidth = 320 };
        var urlBox = new TextBox { PlaceholderText = _resources.GetString("RadioCustomUrlPlaceholder"), MinWidth = 320 };
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(nameBox); panel.Children.Add(urlBox);
        var dialog = new ContentDialog { XamlRoot = RootLayout.XamlRoot, Title = _resources.GetString("RadioCustomDialogTitle"), Content = panel, PrimaryButtonText = _resources.GetString("RadioDialogAdd"), CloseButtonText = _resources.GetString("RadioDialogCancel"), DefaultButton = ContentDialogButton.Primary };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (!Uri.TryCreate(urlBox.Text?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        { RadioErrorText.Text = _resources.GetString("RadioCustomInvalid"); return; }
        AddFavorite(new RadioStation { Name = string.IsNullOrWhiteSpace(nameBox.Text) ? uri.Host : nameBox.Text.Trim(), Url = uri.ToString() });
        RadioErrorText.Text = _resources.GetString("RadioCustomAdded");
    }

    private void RadioPlayButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RadioStation station) PlayStation(station);
    }

    private void PlayStation(RadioStation station)
    {
        if(_ringingAlarm!=null){StopAlarm();}
        if (!Uri.TryCreate(station.Url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        { RadioErrorText.Text = _resources.GetString("RadioCustomInvalid"); return; }
        try
        {
            StopMusic();
            StopDivx();
            _currentStation = station;
            RadioCurrentName.Text = station.Name;
            RadioCurrentDetails.Text = string.Join(" • ", new[] { station.Country, station.Bitrate }.Where(s => !string.IsNullOrWhiteSpace(s)));
            RadioMediaElement.SetMediaPlayer(_radioPlayer);
            _radioPlayer.Source = MediaSource.CreateFromUri(uri);
            _radioPlayer.Play();
            RadioPlaybackStatus.Text = _resources.GetString("RadioPlaybackPlaying");
            RadioPlayPauseButton.Content = _resources.GetString("RadioPauseButton");
            RadioErrorText.Text = string.Empty;
        }
        catch (Exception) { RadioPlaybackStatus.Text = _resources.GetString("RadioPlaybackError"); }
    }

    private void RadioPlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentStation is null) return;
        if (_radioPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Playing)
        {
            _radioPlayer.Pause();
            RadioPlaybackStatus.Text = _resources.GetString("RadioPlaybackPaused");
            RadioPlayPauseButton.Content = _resources.GetString("RadioResumeButton");
        }
        else if (_radioPlayer.Source is null) PlayStation(_currentStation);
        else
        {
            _radioPlayer.Play();
            RadioPlaybackStatus.Text = _resources.GetString("RadioPlaybackPlaying");
            RadioPlayPauseButton.Content = _resources.GetString("RadioPauseButton");
        }
    }

    private void RadioStopButton_Click(object sender, RoutedEventArgs e) => StopRadio();

    private void StopRadio()
    {
        _radioPlayer.Pause(); _radioPlayer.Source = null; _currentStation = null;
        RadioCurrentName.Text = string.Empty; RadioCurrentDetails.Text = string.Empty;
        RadioPlaybackStatus.Text = _resources.GetString("RadioPlaybackStopped");
        RadioPlayPauseButton.Content = _resources.GetString("RadioPlayButton");
    }

    private void RadioAddFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RadioStation station) { AddFavorite(station); RadioErrorText.Text = _resources.GetString("RadioFavoriteAdded"); }
    }

    private void RadioRemoveFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RadioStation station)
        {
            var existing = _radioFavorites.FirstOrDefault(item => string.Equals(item.Url, station.Url, StringComparison.OrdinalIgnoreCase));
            if (existing is not null) { _radioFavorites.Remove(existing); SaveRadioFavorites(); RadioErrorText.Text = _resources.GetString("RadioFavoriteRemoved"); }
        }
    }

    private void AddFavorite(RadioStation station)
    {
        if (_radioFavorites.Any(item => string.Equals(item.Url, station.Url, StringComparison.OrdinalIgnoreCase))) return;
        _radioFavorites.Add(station); SaveRadioFavorites();
    }

    private void LoadRadioFavorites()
    {
        try
        {
            if (!File.Exists(_favoritesPath)) return;
            var favorites = JsonSerializer.Deserialize<List<RadioStation>>(File.ReadAllText(_favoritesPath), JsonOptions);
            foreach (var station in favorites ?? [])
                if (Uri.TryCreate(station.Url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https") _radioFavorites.Add(station);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private void SaveRadioFavorites()
    {
        try
        {
            var directory = Path.GetDirectoryName(_favoritesPath)!;
            Directory.CreateDirectory(directory);
            var temporaryPath = _favoritesPath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(_radioFavorites.ToList()));
            File.Move(temporaryPath, _favoritesPath, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private sealed class RadioBrowserStation
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("url_resolved")] public string? UrlResolved { get; set; }
        [JsonPropertyName("country")] public string? Country { get; set; }
        [JsonPropertyName("bitrate")] public int Bitrate { get; set; }
        [JsonPropertyName("stationuuid")] public string? StationUuid { get; set; }
        [JsonPropertyName("language")] public string? Language { get; set; }
        [JsonPropertyName("tags")] public string? Tags { get; set; }
        [JsonPropertyName("favicon")] public string? Favicon { get; set; }
    }

    private sealed class RadioStation
    {
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Bitrate { get; set; } = string.Empty;
        public string StationUuid { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public string Tags { get; set; } = string.Empty;
        public string Favicon { get; set; } = string.Empty;
    }
}