using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private WeatherPreferences _weatherPreferences=WeatherPreferences.Default;
    private WeatherSnapshot? _weatherSnapshot;
    private DateTimeOffset _weatherLastAttempt=DateTimeOffset.MinValue;
    private CancellationTokenSource? _weatherRequest;
    private readonly DispatcherTimer _weatherClockTimer=new();
    private bool _weatherInitialized,_weatherReady,_weatherClosing,_weatherSettingsUpdating,_weatherPlaceBusy;
    private long _weatherRevision,_weatherGuideToken,_weatherBrowserToken;
    private string WeatherPath=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"weather-settings.json");

    private void InitializeWeatherStatus()
    {
        try{_weatherPreferences=WeatherPreferenceStore.Read(WeatherPath);}
        catch(Exception){_weatherPreferences=WeatherPreferences.Default;WeatherSettingsStatus.Text=_resources.GetString("WeatherSaveError");}
        _weatherInitialized=true;
        UpdateWeatherSettings();
        _weatherClockTimer.Tick+=(_,_)=>UpdateWeatherHeader();
        _weatherGuideToken=GuidePanel.RegisterPropertyChangedCallback(UIElement.VisibilityProperty,(_,_)=>UpdateWeatherHeader());
        _weatherBrowserToken=WebStart.RegisterPropertyChangedCallback(UIElement.VisibilityProperty,(_,_)=>UpdateWeatherHeader());
        RootLayout.Loaded+=(_,_)=>{_weatherReady=true;UpdateWeatherHeader();};
        Closed+=(_,_) =>
        {
            _weatherClosing=true;_weatherClockTimer.Stop();CancelWeatherRequest();
            try{GuidePanel.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty,_weatherGuideToken);}catch(Exception){}
            try{WebStart.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty,_weatherBrowserToken);}catch(Exception){}
        };
        if(RootLayout.IsLoaded){_weatherReady=true;UpdateWeatherHeader();}
    }

    private bool WeatherHeaderAllowed()
    {
        if(!_weatherInitialized||!_weatherReady||_weatherClosing||_windowPresentationClosing)return false;
        bool privateArea=false;
#if NEBULA_PERSONAL
        // No unrelated public weather network activity while in the private area.
        privateArea=_personalActive||_personalExpanded;
#endif
        // The WebView is content, not RMC's own menu; no page script or content inspection is required.
        return WeatherHeaderPolicy.Visible(_windowPresentation.FocusedMedia,_windowPresentation.Compact,
            LiveContent.Visibility==Visibility.Visible&&_livePlayback.Current!=null&&GuidePanel.Visibility!=Visibility.Visible,
            DivxContent.Visibility==Visibility.Visible&&_videoPlayer!=null,
            BrowserContent.Visibility==Visibility.Visible&&_web!=null&&WebStart.Visibility!=Visibility.Visible,
            privateArea);
    }
    private void CancelWeatherRequest()
    {
        ++_weatherRevision;
        try{_weatherRequest?.Cancel();}catch(ObjectDisposedException){}
    }
    private void UpdateWeatherHeader()
    {
        if(!_weatherInitialized||_weatherClosing||_windowPresentationClosing)return;
        if(!WeatherHeaderAllowed())
        {
            WeatherHeader.Visibility=Visibility.Collapsed;
            _weatherClockTimer.Stop();
            if(_weatherRequest!=null&&!_weatherRequest.IsCancellationRequested)CancelWeatherRequest();
            return;
        }
        WeatherHeader.Visibility=Visibility.Visible;
        var local=DateTime.Now;
        string time=local.ToString("HH:mm",CultureInfo.CurrentCulture);
        if(WeatherClock.Text!=time)WeatherClock.Text=time;
        // Align to the next minute, not a continuous rendering loop.
        _weatherClockTimer.Interval=TimeSpan.FromMilliseconds(Math.Max(1000,60000-local.Second*1000-local.Millisecond));
        if(!_weatherClockTimer.IsEnabled)_weatherClockTimer.Start();
        var now=DateTimeOffset.UtcNow;
        var preferences=_weatherPreferences;
        bool fresh=preferences.Enabled&&preferences.Place!=null&&_weatherSnapshot?.Fresh(now,preferences.RefreshMinutes)==true;
        WeatherSourceLink.Visibility=fresh?Visibility.Visible:Visibility.Collapsed;
        if(fresh&&_weatherSnapshot is {} snapshot)
        {
            WeatherIcon.Text=snapshot.Icon;
            WeatherTemperature.Text=snapshot.Temperature(CultureInfo.CurrentCulture);
            string label=preferences.Place!.Label+" · "+WeatherTemperature.Text+" · Open-Meteo";
            ToolTipService.SetToolTip(WeatherSourceLink,label);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(WeatherSourceLink,label);
        }
        if(preferences.Enabled&&preferences.Place is {} place&&_weatherRequest==null&&WeatherApi.Due(now,_weatherLastAttempt,preferences.RefreshMinutes))
            _=RefreshWeatherAsync(place,now);
    }
    private async Task RefreshWeatherAsync(WeatherPlace place,DateTimeOffset attempt)
    {
        if(_weatherClosing||_weatherRequest!=null||!WeatherHeaderAllowed())return;
        var request=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_weatherRequest=request;
        long revision=_weatherRevision;_weatherLastAttempt=attempt;
        try
        {
            var snapshot=await WeatherApi.CurrentAsync(place,request.Token);
            if(!_weatherClosing&&!request.IsCancellationRequested&&revision==_weatherRevision&&_weatherPreferences.Enabled&&Equals(_weatherPreferences.Place,place))
            {
                _weatherSnapshot=snapshot;WeatherSettingsStatus.Text=string.Empty;
            }
        }
        catch(OperationCanceledException) when(request.IsCancellationRequested){}
        catch(Exception)
        {
            if(!_weatherClosing&&!request.IsCancellationRequested&&revision==_weatherRevision)
                WeatherSettingsStatus.Text=_resources.GetString("WeatherUnavailable");
        }
        finally
        {
            if(ReferenceEquals(_weatherRequest,request))_weatherRequest=null;
            request.Dispose();
            if(!_weatherClosing)UpdateWeatherHeader();
        }
    }

    private void UpdateWeatherSettings()
    {
        _weatherSettingsUpdating=true;
        try
        {
            WeatherEnabled.IsChecked=_weatherPreferences.Enabled;
            WeatherInterval.ItemsSource=WeatherPreferences.Intervals.Select(x=>string.Format(CultureInfo.CurrentCulture,_resources.GetString("WeatherMinutes"),x)).ToArray();
            WeatherInterval.SelectedIndex=Array.IndexOf(WeatherPreferences.Intervals,_weatherPreferences.RefreshMinutes);
            WeatherPlaceLabel.Text=_weatherPreferences.Place?.Label??_resources.GetString("WeatherNoPlace");
        }
        finally{_weatherSettingsUpdating=false;}
    }
    private void SaveWeatherSettings(WeatherPreferences next)
    {
        next=next.Normalize();
        try{WeatherPreferenceStore.Save(WeatherPath,next);}
        catch(Exception){UpdateWeatherSettings();WeatherSettingsStatus.Text=_resources.GetString("WeatherSaveError");return;}
        bool reset=next.Enabled!=_weatherPreferences.Enabled||!Equals(next.Place,_weatherPreferences.Place);
        if(reset)
        {
            CancelWeatherRequest();_weatherSnapshot=null;_weatherLastAttempt=DateTimeOffset.MinValue;
        }
        _weatherPreferences=next;
        WeatherSettingsStatus.Text=string.Empty;
        UpdateWeatherSettings();UpdateWeatherHeader();
    }
    private void WeatherEnabled_Click(object sender,RoutedEventArgs e)
    {
        if(_weatherInitialized&&!_weatherSettingsUpdating)SaveWeatherSettings(_weatherPreferences with{Enabled=WeatherEnabled.IsChecked==true});
    }
    private void WeatherInterval_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(!_weatherInitialized||_weatherSettingsUpdating||WeatherInterval.SelectedIndex<0||WeatherInterval.SelectedIndex>=WeatherPreferences.Intervals.Length)return;
        SaveWeatherSettings(_weatherPreferences with{RefreshMinutes=WeatherPreferences.Intervals[WeatherInterval.SelectedIndex]});
    }

    private async void WeatherPlace_Click(object sender,RoutedEventArgs e)
    {
        if(_weatherClosing||_weatherPlaceBusy)return;
        _weatherPlaceBusy=true;
        CancellationTokenSource? active=null;bool closed=false,busy=false;
        try
        {
            string T(string key)=>_resources.GetString(key);
            double height=double.IsFinite(RootLayout.ActualHeight)&&RootLayout.ActualHeight>0?RootLayout.ActualHeight:600;
            var query=new TextBox{Header=T("WeatherSearchPlace"),MaxLength=100,MinHeight=44};
            var search=new Button{Content=T("WeatherSearch"),MinHeight=44,HorizontalAlignment=HorizontalAlignment.Stretch};
            var results=new ListView{SelectionMode=ListViewSelectionMode.Single,DisplayMemberPath=nameof(WeatherPlace.Label),
                MaxHeight=Math.Clamp(height*.45,120,320)};
            var note=new TextBlock{TextWrapping=TextWrapping.Wrap};
            var panel=new StackPanel{Spacing=8};
            panel.Children.Add(query);panel.Children.Add(search);panel.Children.Add(note);panel.Children.Add(results);
            panel.Children.Add(new HyperlinkButton{Content="GeoNames",NavigateUri=new Uri("https://www.geonames.org/"),Padding=new Thickness(2)});
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=T("WeatherChoosePlace/Content"),
                PrimaryButtonText=T("EpubApply"),CloseButtonText=T("RadioDialogCancel"),IsPrimaryButtonEnabled=false,
                Content=new ScrollViewer{Content=panel,MaxHeight=Math.Clamp(height-140,160,560),
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollMode=ScrollMode.Disabled}};
            results.SelectionChanged+=(_,_)=>dialog.IsPrimaryButtonEnabled=!busy&&results.SelectedItem is WeatherPlace;
            async Task Search()
            {
                if(closed||busy||_weatherClosing)return;
                string term=query.Text.Trim();
                if(term.Length<2){note.Text=T("WeatherSearchPlace");return;}
                busy=true;search.IsEnabled=false;query.IsEnabled=false;dialog.IsPrimaryButtonEnabled=false;
                results.ItemsSource=null;note.Text=T("LiveLoading");
                var request=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);active=request;
                try
                {
                    var found=await WeatherApi.SearchAsync(term,App.EffectiveLanguage,request.Token);
                    if(closed||request.IsCancellationRequested)return;
                    results.ItemsSource=found;note.Text=found.Count>0?string.Empty:T("WeatherNoResults");
                }
                catch(OperationCanceledException) when(request.IsCancellationRequested){}
                catch(Exception){if(!closed)note.Text=T("WeatherUnavailable");}
                finally
                {
                    request.Dispose();if(ReferenceEquals(active,request))active=null;busy=false;
                    if(!closed){search.IsEnabled=query.IsEnabled=true;dialog.IsPrimaryButtonEnabled=results.SelectedItem is WeatherPlace;}
                }
            }
            search.Click+=async(_,_)=>await Search();
            query.KeyDown+=async(_,args)=>{if(args.Key==global::Windows.System.VirtualKey.Enter){args.Handled=true;await Search();}};
            if(await dialog.ShowAsync()==ContentDialogResult.Primary&&results.SelectedItem is WeatherPlace selected&&!_weatherClosing)
                SaveWeatherSettings(_weatherPreferences with{Place=selected});
        }
        catch(Exception){if(!_weatherClosing)WeatherSettingsStatus.Text=_resources.GetString("WeatherUnavailable");}
        finally{closed=true;try{active?.Cancel();}catch(ObjectDisposedException){}_weatherPlaceBusy=false;}
    }
}
