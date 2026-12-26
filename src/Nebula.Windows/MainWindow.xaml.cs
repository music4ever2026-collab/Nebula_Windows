using System.Collections.ObjectModel;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.ApplicationModel.Resources;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private readonly SemaphoreSlim _radioSearchLease=new(1,1);
    private CancellationTokenSource? _radioSearchCancel;
    private bool _radioFavoritesCanSave=true;
    private readonly ResourceLoader _resources;
    private readonly ObservableCollection<RadioStation> _radioResults = new();
    private readonly ObservableCollection<RadioStation> _radioFavorites = new();
    private MediaPlayer? _radioPlayer;
    private readonly string _favoritesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NEBULA", "Windows", "radio-favorites.json");
    private bool _isInitializingLanguageSelector = true;
    private RadioStation? _currentStation;

    public MainWindow()
    {
        App.StartupStage="MainWindow.ResourceLoader";
        _resources=App.OpenResources();
        App.StartupStage="MainWindow.InitializeComponent";
        InitializeComponent();
        StartupTrace.Step("MainWindow.InitializeComponent returned");
        RootLayout.Loaded+=(_,_)=>StartupTrace.Step("MainWindow.RootLayout.Loaded");
        App.StartupStage="MainWindow.InitializeWindowPresentation";
        InitializeWindowPresentation();
        App.StartupStage="MainWindow.InitializeTabletLayout";
        InitializeTabletLayout();
        App.StartupStage="MainWindow.InitializeCockpit";
        InitializeCockpit();
        var language=App.EffectiveLanguage;
        LanguageSelector.SelectedValue = language;
        _isInitializingLanguageSelector = false;
        RootLayout.FlowDirection=LanguagePreferenceStore.IsRtl(language)?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
        RadioResultsList.ItemsSource = _radioResults;
        RadioFavoritesList.ItemsSource = _radioFavorites;
        App.StartupStage="MainWindow.InitializeRadioRoute";
        InitializeRadioRoute();
        Closed+=(_,_)=>CancelRadioSearch();
        App.StartupStage="MainWindow.InitializeLive";
        InitializeLive();
        App.StartupStage="MainWindow.InitializeMusic";
        InitializeMusic();
        App.StartupStage="MainWindow.InitializeBrowser";
        InitializeBrowser();
        App.StartupStage="MainWindow.InitializeDivx";
        InitializeDivx();
        App.StartupStage="MainWindow.InitializeCommander";
        InitializeCommander();
        App.StartupStage="MainWindow.InitializeEbook";
        InitializeEbook();
        App.StartupStage="MainWindow.InitializeDiscovery";
        InitializeDiscovery();
        App.StartupStage="MainWindow.InitializeSleep";
        InitializeSleep();
        App.StartupStage="MainWindow.LoadRadioFavorites";
        LoadRadioFavorites();
        App.StartupStage="MainWindow.InitializeAlarm";
        InitializeAlarm();
        App.StartupStage="MainWindow.InitializeMiniPlayers";
        InitializeMiniPlayers();
#if NEBULA_PERSONAL
        App.StartupStage="MainWindow.InitializePersonalEdition";
        InitializePersonalEdition();
#endif
        App.StartupStage="MainWindow.WeatherStatus";
        InitializeWeatherStatus();
        App.StartupStage="MainWindow.Home";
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
        if(LanguagePreferenceStore.Save(language))LanguageSettingsStatus.Text="";
        else
        {
            LanguageSettingsStatus.Text=_resources.GetString("LiveLoadError");
            _isInitializingLanguageSelector=true;LanguageSelector.SelectedValue=App.EffectiveLanguage;_isInitializingLanguageSelector=false;
        }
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
        if(!isRadio)CancelRadioSearch();
        HomeContent.Visibility = isHome ? Visibility.Visible : Visibility.Collapsed;
        SettingsContent.Visibility = isSettings ? Visibility.Visible : Visibility.Collapsed;
        MovePlaylistEditorToSettings(isSettings);
        RadioContent.Visibility = isRadio ? Visibility.Visible : Visibility.Collapsed;
        LiveContent.Visibility = page == "live" ? Visibility.Visible : Visibility.Collapsed;
        if(page=="live"){EnsureGuidePreferences();if(!_liveStarted||(_library.Active==null&&_channels.Count==0&&RefreshLive.IsEnabled))_=LoadLiveAsync(!_liveStarted);}
        if (page != "live") GuidePanel.Visibility = Visibility.Collapsed;
        if (page != "live" && _liveStation != null) StopLive();
        MusicContent.Visibility = page == "music" ? Visibility.Visible : Visibility.Collapsed;
        if(page=="music")OpenMusicPage();else LeaveMusicPage();
        BrowserContent.Visibility = page == "browser" ? Visibility.Visible : Visibility.Collapsed;
        if(page=="browser")OpenBrowserPage();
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
#if NEBULA_PERSONAL
        UpdatePersonalPage(page);
#endif
        ApplyStandardShellSpacing();
        UpdateWeatherHeader();
    }

    private async void RadioSearchButton_Click(object sender, RoutedEventArgs e) => await SearchRadioStations();

    private async void RadioSearchBox_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == global::Windows.System.VirtualKey.Enter) { e.Handled = true; await SearchRadioStations(); }
    }

    private void CancelRadioSearch()
    {
        var old=_radioSearchCancel;_radioSearchCancel=null;
        if(old!=null)try{old.Cancel();}catch(ObjectDisposedException){}
    }

    private async Task SearchRadioStations()
    {
        CancelRadioSearch();
        if(_radioClosing)return;
        var term=RadioSearchBox.Text?.Trim();
        if(string.IsNullOrWhiteSpace(term)){RadioErrorText.Text=_resources.GetString("RadioSearchEmpty");return;}
        if(term.Length>RadioBrowserClient.MaxTerm){RadioErrorText.Text=_resources.GetString("RadioSearchError");return;}
        LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Search);
        RadioErrorText.Text=string.Empty;
        _radioResults.Clear();
        var request=new CancellationTokenSource();_radioSearchCancel=request;
        bool entered=false;
        bool Current()=>!_radioClosing&&ReferenceEquals(_radioSearchCancel,request)&&!request.IsCancellationRequested;
        try
        {
            // New search cancels the last one. Only the newest request may
            // acquire the worker or publish a complete list to the UI.
            await _radioSearchLease.WaitAsync(request.Token);entered=true;
            if(!Current())return;
            var stations=await RadioBrowserClient.SearchAsync(term,request.Token);
            if(!Current())return;
            if(stations==null)
            {
                LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Failed);
                RadioErrorText.Text=_resources.GetString("RadioSearchError");return;
            }
            foreach(var station in stations)_radioResults.Add(station);
            if(stations.Count==0)RadioErrorText.Text=_resources.GetString("RadioNoResults");
        }
        catch(OperationCanceledException) when(!Current()){}
        catch(Exception)
        {
            if(Current()){LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Failed);RadioErrorText.Text=_resources.GetString("RadioSearchError");}
        }
        finally
        {
            if(entered)_radioSearchLease.Release();
            if(ReferenceEquals(_radioSearchCancel,request))_radioSearchCancel=null;
            request.Dispose();
        }
    }

    private async void RadioAddCustomButton_Click(object sender, RoutedEventArgs e)
    {
        var nameBox = new TextBox { PlaceholderText = _resources.GetString("RadioCustomNamePlaceholder"), MinWidth = 320 };
        var urlBox = new TextBox { PlaceholderText = _resources.GetString("RadioCustomUrlPlaceholder"), MinWidth = 320,FlowDirection=FlowDirection.LeftToRight };
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(nameBox); panel.Children.Add(urlBox);
        var dialog = new ContentDialog { XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Title = _resources.GetString("RadioCustomDialogTitle"), Content = panel, PrimaryButtonText = _resources.GetString("RadioDialogAdd"), CloseButtonText = _resources.GetString("RadioDialogCancel"), DefaultButton = ContentDialogButton.Primary };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (!Uri.TryCreate(urlBox.Text?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        { RadioErrorText.Text = _resources.GetString("RadioCustomInvalid"); return; }
        if(AddFavorite(new RadioStation { Name = string.IsNullOrWhiteSpace(nameBox.Text) ? uri.Host : nameBox.Text.Trim(), Url = uri.ToString() }))
            RadioErrorText.Text = _resources.GetString("RadioCustomAdded");
    }

    private void RadioPlayButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RadioStation station) PlayStation(station);
    }

    private void PlayStation(RadioStation station)
    {
        if(_radioClosing)return;
        if(!Uri.TryCreate(station.Url,UriKind.Absolute,out var uri)||uri.Scheme is not ("http" or "https"))
        {RadioErrorText.Text=_resources.GetString("RadioCustomInvalid");return;}
        if(_ringingAlarm!=null)StopAlarm();
        StopMusic();StopDivx();if(_liveStation!=null)StopLive();
        _currentStation=station;
        LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Started);
        RadioCurrentName.Text=station.Name;
        RadioCurrentDetails.Text=string.Join(" • ",new[]{station.Country,station.Bitrate}.Where(v=>!string.IsNullOrWhiteSpace(v)));
        RadioErrorText.Text=string.Empty;
        RequestRadioRoute(_radioSkinAnalysisRequested&&_cockpitMode=="radio",true);
    }

    private void RadioPlayPauseButton_Click(object sender,RoutedEventArgs e)=>ToggleRadioPlayback();

    private void RadioStopButton_Click(object sender,RoutedEventArgs e)=>StopRadio();

    private void StopRadio()
    {
        if(_currentStation!=null)LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Stopped);
        _currentStation=null;RequestRadioRoute(false,false);
        if(_radioClosing)return;
        RadioCurrentName.Text=string.Empty;RadioCurrentDetails.Text=string.Empty;RadioErrorText.Text=string.Empty;
        RadioPlaybackStatus.Text=_resources.GetString("RadioPlaybackStopped");
        RadioPlayPauseButton.Content=_resources.GetString("MusicEqPlay");
    }

    private void RadioAddFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RadioStation station&&AddFavorite(station)) RadioErrorText.Text = _resources.GetString("RadioFavoriteAdded");
    }

    private void RadioRemoveFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is RadioStation station)
        {
            var existing = _radioFavorites.FirstOrDefault(item => string.Equals(item.Url, station.Url, StringComparison.OrdinalIgnoreCase));
            if(existing!=null&&SaveRadioFavorites(_radioFavorites.Where(s=>!ReferenceEquals(s,existing)).ToList()))
            { _radioFavorites.Remove(existing);RadioErrorText.Text=_resources.GetString("RadioFavoriteRemoved"); }
        }
    }

    private bool AddFavorite(RadioStation station)
    {
        if(_radioFavorites.Any(item=>string.Equals(item.Url,station.Url,StringComparison.OrdinalIgnoreCase)))return true;
        if(!SaveRadioFavorites(_radioFavorites.Append(station).ToList()))return false;
        _radioFavorites.Add(station);return true;
    }

    private void LoadRadioFavorites()
    {
        try
        {
            foreach(var station in RadioFavoriteStore.Read(_favoritesPath))_radioFavorites.Add(station);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            // Preserve an unreadable or oversized original; a later Add/Remove
            // must not silently overwrite it with an empty list.
            _radioFavoritesCanSave=false;
            RadioErrorText.Text=_resources.GetString("LiveLoadError");
        }
    }

    private bool SaveRadioFavorites(IReadOnlyList<RadioStation> next)
    {
        try
        {
            if(!_radioFavoritesCanSave)throw new InvalidDataException("Radio favorites were not loaded.");
            RadioFavoriteStore.Save(_favoritesPath,next);return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            RadioErrorText.Text=_resources.GetString("LiveLoadError");
            LogDiagnostic(DiagnosticModule.Radio,DiagnosticCode.Failed);
            return false;
        }
    }
}
