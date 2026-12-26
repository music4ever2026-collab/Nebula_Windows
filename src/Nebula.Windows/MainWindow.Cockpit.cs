using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Playback;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private readonly DispatcherTimer _cockpitClock=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly DispatcherTimer _cockpitSpectrumTimer=new(){Interval=TimeSpan.FromMilliseconds(80)};
    private readonly float[] _cockpitBands=new float[Spectrum24.BandCount];
    private readonly float[] _cockpitWave=new float[Spectrum24.WaveCount];
    private CockpitSkinView? _cockpitSkin;
    private EqLocalPlayback? _cockpitAnalyzedPlayer;
    private RadioGraphPlayback? _cockpitAnalyzedRadio;
    private string? _cockpitMode;
    private bool _cockpitClosing,_cockpitInit;
    private ComboBox? _cockpitSelect;
    private TextBlock? _cockpitTime,_cockpitTitle,_cockpitInfo,_cockpitSignal;
    private Button? _cockpitPlay,_cockpitStop,_cockpitRadioSpectrum;
    private Slider? _cockpitRadioVolume;
    private Grid? _cockpitPanel;
    private StackPanel? _cockpitMeta,_cockpitActions;
    private ScrollViewer? _cockpitActionScroll;
    private VikingControlPanel? _vikingPanel;
    private string CockpitPath(string mode)=>Path.Combine(Path.GetDirectoryName(_liveCache)!,mode+"-skin.txt");

    private void InitializeCockpit()
    {
        _cockpitClock.Tick+=(_,_)=>RefreshCockpit();
        _cockpitSpectrumTimer.Tick+=(_,_)=>ReadCockpitSpectrum();
        Closed+=(_,_)=>{_cockpitClosing=true;CloseCockpit();};
    }

    private string CockpitT(string key)=>_resources.GetString(key);

    private void RadioCockpitOpen_Click(object sender,RoutedEventArgs e)=>OpenCockpit("radio");
    private void MusicCockpitOpen_Click(object sender,RoutedEventArgs e)=>OpenCockpit("music");

    private void OpenCockpit(string mode)
    {
        if(_cockpitClosing)return;
        CloseCockpit();_cockpitMode=mode;
        var panel=new Grid{RowSpacing=8,Padding=new Thickness(10),Background=new SolidColorBrush(new global::Windows.UI.Color{A=255,R=2,G=7,B=17}),RequestedTheme=ElementTheme.Dark};
        _cockpitPanel=panel;
        panel.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        panel.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        panel.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        panel.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var top=new Grid{ColumnSpacing=8};
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var back=new Button{Content=CockpitT("CockpitBack"),MinHeight=42};
        back.Click+=(_,_)=>CloseCockpit();top.Children.Add(back);
        var title=new TextBlock{Text=_resources.GetString("PageDefault"),Foreground=new SolidColorBrush(new global::Windows.UI.Color{A=255,R=105,G=201,B=255}),FontSize=22,
            TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        Grid.SetColumn(title,1);top.Children.Add(title);
        _cockpitTime=new TextBlock{FontSize=22,VerticalAlignment=VerticalAlignment.Center,Foreground=title.Foreground};
        Grid.SetColumn(_cockpitTime,2);top.Children.Add(_cockpitTime);panel.Children.Add(top);

        _cockpitSkin=new CockpitSkinView(CockpitT("VikingLoading"),CockpitT("VikingUnavailable"));Grid.SetRow(_cockpitSkin.Root,1);panel.Children.Add(_cockpitSkin.Root);
        var meta=new StackPanel{Spacing=3};_cockpitMeta=meta;
        _cockpitTitle=new TextBlock{FontSize=20,Foreground=new SolidColorBrush(new global::Windows.UI.Color{A=255,R=255,G=255,B=255}),TextWrapping=TextWrapping.Wrap,MaxLines=2};
        _cockpitInfo=new TextBlock{FontSize=13,TextWrapping=TextWrapping.Wrap,Opacity=.8};
        _cockpitSignal=new TextBlock{FontSize=13,TextWrapping=TextWrapping.Wrap,Foreground=title.Foreground};
        meta.Children.Add(_cockpitTitle);meta.Children.Add(_cockpitInfo);meta.Children.Add(_cockpitSignal);
        Grid.SetRow(meta,2);panel.Children.Add(meta);

        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};_cockpitActions=actions;
        Button Add(string text,RoutedEventHandler handler)
        {
            var button=new Button{Content=text,MinHeight=44,Padding=new Thickness(12,6,12,6)};
            button.Click+=handler;actions.Children.Add(button);return button;
        }
        _cockpitPlay=Add(CockpitT("MusicEqPlay"),(_,args)=>CockpitTogglePlayback(args));
        _cockpitStop=Add(CockpitT("CockpitStop"),(_,_)=>{if(mode=="radio")StopRadio();else StopMusic();RefreshCockpit();});
        _cockpitSelect=new ComboBox{Header=CockpitT("CockpitSkins"),ItemsSource=RadioSkinCatalog.Choices,DisplayMemberPath=nameof(RadioSkinChoice.Label),MinWidth=160,VerticalAlignment=VerticalAlignment.Center};
        actions.Children.Add(_cockpitSelect);
        Add(CockpitT("SleepName"),(sender,_)=>{if(sender is FrameworkElement anchor)SleepButton.Flyout?.ShowAt(anchor);});
        Add(CockpitT("CockpitAlarm"),(_,_)=>OpenCockpitAlarm());
        if(mode=="radio")
        {
            _cockpitRadioSpectrum=Add(CockpitT("RadioSpectrumEnable"),(_,_)=>ToggleRadioSpectrum());
            _cockpitRadioVolume=new Slider{Header=CockpitT("MusicAppVolume/Header"),Width=150,MinHeight=44,Minimum=0,Maximum=100,Value=RadioVolume.Value};
            _cockpitRadioVolume.ValueChanged+=(_,args)=>{if(Math.Abs(RadioVolume.Value-args.NewValue)>.1)RadioVolume.Value=args.NewValue;};
            actions.Children.Add(_cockpitRadioVolume);
        }
        if(mode=="music")
        {
            Add("◀◀",(_,args)=>{MusicPrevious_Click(this,args);RefreshCockpit();});
            Add("▶▶",(_,args)=>{MusicNext_Click(this,args);RefreshCockpit();});
        }
        var actionScroll=new ScrollViewer{Content=actions,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        _cockpitActionScroll=actionScroll;Grid.SetRow(actionScroll,3);panel.Children.Add(actionScroll);
        var host=mode=="radio"?RadioCockpitHost:MusicCockpitHost;
        var standard=mode=="radio"?RadioStandardContent:MusicStandardContent;
        host.Children.Add(panel);standard.Visibility=Visibility.Collapsed;host.Visibility=Visibility.Visible;
        if(mode=="music")_musicEqUiTimer.Stop();

        string chosen;
        try{chosen=RadioSkinCatalog.Read(CockpitPath(mode));}catch(Exception){chosen=RadioSkinCatalog.Names[0];}
        _cockpitInit=true;_cockpitSelect.SelectedItem=RadioSkinCatalog.Choices.First(x=>x.Key==chosen);_cockpitInit=false;
        _cockpitSelect.SelectionChanged+=CockpitSelectionChanged;
        _=ChangeCockpitSkinAsync(chosen);
        _cockpitClock.Start();RefreshCockpit();
        back.Loaded+=(_,_)=>back.Focus(FocusState.Programmatic);
    }

    private async void CockpitSelectionChanged(object sender,SelectionChangedEventArgs e)
    {
        if(_cockpitInit||_cockpitMode==null||!ReferenceEquals(sender,_cockpitSelect)||_cockpitSelect?.SelectedItem is not RadioSkinChoice choice)return;
        try{RadioSkinCatalog.Save(CockpitPath(_cockpitMode),choice.Key);}
        catch(Exception){}
        await ChangeCockpitSkinAsync(choice.Key);
    }

    private async Task ChangeCockpitSkinAsync(string choice)
    {
        var skin=_cockpitSkin;if(skin==null)return;
        DisableCockpitAnalyzer();
        if(!RadioMiniVisible)ClearRadioLogo();
        bool measured=RadioSkinCatalog.UsesSpectrum(choice);
        if(_cockpitMode=="radio")SetRadioSkinAnalysis(measured);
        else if(_cockpitMode=="music")SetMusicSkinAnalysis(measured);
        SetVikingControls(choice=="NEBULA VIKING");
        try{await skin.SetSkinAsync(choice);}
        catch(Exception){}
        if(skin!=_cockpitSkin||_cockpitClosing)return;
        RefreshCockpit();
    }

    private void SyncCockpitRadioVolume()
    {
        if(_cockpitRadioVolume is {} slider&&Math.Abs(slider.Value-RadioVolume.Value)>.1)slider.Value=RadioVolume.Value;
    }

    private string CockpitTrackTitle()=>_cockpitMode=="radio"?(_currentStation?.Name??CockpitT("CockpitSelectStation")):
        (_queue.Current?.Title??CockpitT("CockpitSelectTrack"));
    private string CockpitTrackDetails()=>_cockpitMode=="radio"?RadioCurrentDetails.Text:
        (_queue.Current is {} song?string.Join(" · ",new[]{song.Artist,song.Album}.Where(x=>!string.IsNullOrWhiteSpace(x))):"");

    private bool CockpitPlaying()
    {
        try
        {
            return _cockpitMode=="radio"?RadioActuallyPlaying():
                _musicEqPlayer!=null?_musicEqUserPlaying:_musicPlayer?.PlaybackSession.PlaybackState==MediaPlaybackState.Playing;
        }
        catch(Exception){return false;}
    }

    private void RefreshCockpit()
    {
        if(_cockpitMode==null||_cockpitSkin==null||_cockpitClosing)return;
        string title=CockpitTrackTitle(),details=CockpitTrackDetails();
        if(_cockpitTime!=null)_cockpitTime.Text=DateTime.Now.ToString("HH:mm");
        if(_cockpitTitle!=null)_cockpitTitle.Text=title;
        if(_cockpitInfo!=null)_cockpitInfo.Text=details;
        SyncRadioLogo();
        bool playing=CockpitPlaying(),selected=_cockpitMode=="radio"?_currentStation!=null:_queue.Current!=null;
        bool playIntent=_cockpitMode=="radio"?_radioIntent.Current.Play:MusicPlaybackIntent();
        if(_cockpitPlay!=null){_cockpitPlay.IsEnabled=selected;_cockpitPlay.Content=(_vikingPanel!=null?(playIntent?"Ⅱ ":"▶ "):"")+CockpitT(playIntent?"MusicEqPause":"MusicEqPlay");}
        if(_cockpitStop!=null)_cockpitStop.IsEnabled=selected;
        bool wantsSpectrum=RadioSkinCatalog.UsesSpectrum(_cockpitSkin.Skin);
        if(_cockpitRadioSpectrum!=null)
        {
            _cockpitRadioSpectrum.Visibility=wantsSpectrum?Visibility.Visible:Visibility.Collapsed;
            _cockpitRadioSpectrum.IsEnabled=selected&&!RadioMiniVisible;
            _cockpitRadioSpectrum.Content=CockpitT(_radioIntent.Current.Graph?"RadioSpectrumDisable":"RadioSpectrumEnable");
        }
        var music=wantsSpectrum&&playing&&_cockpitMode=="music"?_musicEqPlayer:null;
        var radio=wantsSpectrum&&playing&&_cockpitMode=="radio"?_radioGraph:null;
        if(music!=_cockpitAnalyzedPlayer||radio!=_cockpitAnalyzedRadio)
        {
            DisableCockpitAnalyzer();
            try
            {
                if(music!=null){if(!ReferenceEquals(music,_miniAnalyzedPlayer))music.EnableSpectrum(true);_cockpitAnalyzedPlayer=music;_cockpitSpectrumTimer.Start();}
                else if(radio!=null){if(!ReferenceEquals(radio,_miniAnalyzedRadio))radio.EnableAnalysis(true);_cockpitAnalyzedRadio=radio;_cockpitSpectrumTimer.Start();}
            }
            catch(Exception){}
        }
        if(_cockpitAnalyzedPlayer==null&&_cockpitAnalyzedRadio==null&&_cockpitSignal!=null)
        {
            _cockpitSignal.Text=_cockpitMode=="radio"&&_radioPlaybackFailed?CockpitT("RadioPlaybackError"):
                _cockpitMode=="radio"&&_radioStarting?CockpitT("RadioSpectrumStarting"):
                _cockpitMode=="radio"&&_radioSpectrumFallback?CockpitT("RadioSpectrumFallback"):
                wantsSpectrum&&playing?CockpitT("CockpitNoPcm"):string.Empty;
            _cockpitSkin.Signal(ReadOnlySpan<float>.Empty,false,0);
        }
    }

    private void ReadCockpitSpectrum()
    {
        if(_cockpitSkin==null){DisableCockpitAnalyzer();return;}
        bool actual,retro=false;float bass,first=0,second=0;int channels=0;
        bool wantsRetro=RadioSkinCatalog.UsesRetro(_cockpitSkin.Skin);
        if(_cockpitMode=="radio"&&_cockpitAnalyzedRadio is {} radio&&ReferenceEquals(radio,_radioGraph)&&radio.IsPlaying)
        {
            actual=radio.TryCopySpectrum(_cockpitBands,out bass);
            if(actual&&wantsRetro)retro=radio.TryCopyRetro(_cockpitWave,out first,out second,out channels);
        }
        else if(_cockpitMode=="music"&&_cockpitAnalyzedPlayer is {} eq&&ReferenceEquals(eq,_musicEqPlayer)&&_musicEqUserPlaying)
        {
            actual=eq.TryCopySpectrum(_cockpitBands);bass=eq.BassRms;
            if(actual&&wantsRetro)retro=eq.TryCopyRetro(_cockpitWave,out first,out second,out channels);
        }
        else{DisableCockpitAnalyzer();RefreshCockpit();return;}
        _cockpitSkin.SetRetroFrame(_cockpitWave,retro,first,second,channels);
        _cockpitSkin.Signal(_cockpitBands,actual,bass);
        if(_cockpitSignal!=null)_cockpitSignal.Text=actual?CockpitT("CockpitLivePcm"):CockpitT("CockpitNoPcm");
    }

    private void DisableCockpitAnalyzer()
    {
        _cockpitSpectrumTimer.Stop();
        var eq=_cockpitAnalyzedPlayer;_cockpitAnalyzedPlayer=null;
        if(eq!=null&&!ReferenceEquals(eq,_miniAnalyzedPlayer))try{eq.EnableSpectrum(false);}catch(Exception){}
        var radio=_cockpitAnalyzedRadio;_cockpitAnalyzedRadio=null;
        if(radio!=null&&!ReferenceEquals(radio,_miniAnalyzedRadio))try{radio.EnableAnalysis(false);}catch(Exception){}
        Array.Clear(_cockpitBands);Array.Clear(_cockpitWave);_cockpitSkin?.Signal(ReadOnlySpan<float>.Empty,false,0);
    }

    private void CockpitTogglePlayback(RoutedEventArgs args)
    {
        if(_cockpitMode=="radio")RadioPlayPauseButton_Click(this,args);
        else if(_cockpitMode=="music")
        {
            if(_musicEqPlayer!=null)MusicEqPlayPause_Click(this,args);
            else if(MusicPlaybackIntent()&&_musicPlayer!=null)
            {try{PauseNativeMusic();}catch(Exception){}}
            else MusicResume_Click(this,args);
        }
        RefreshCockpit();
    }

    private void OpenCockpitAlarm()
    {
        CloseCockpit();
        var settings=AppNavigation.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i=>i.Tag as string=="settings");
        if(settings!=null)AppNavigation.SelectedItem=settings;
        DispatcherQueue.TryEnqueue(()=>{SettingsAlarmExpander.IsExpanded=true;AlarmList.StartBringIntoView();});
    }

    private void SetVikingControls(bool active)
    {
        if(active&&_vikingPanel!=null)return;
        if(_vikingPanel!=null)
        {
            _cockpitPanel?.Children.Remove(_vikingPanel.Root);_vikingPanel.Dispose();_vikingPanel=null;
        }
        if(_cockpitMeta!=null)_cockpitMeta.Visibility=active?Visibility.Collapsed:Visibility.Visible;
        if(_cockpitActionScroll!=null)_cockpitActionScroll.Visibility=active?Visibility.Collapsed:Visibility.Visible;
        if(active&&_cockpitPanel!=null&&_cockpitActions!=null&&_cockpitActionScroll!=null&&_cockpitSelect!=null)
        {
            try
            {
                _vikingPanel=new VikingControlPanel(_cockpitActions,_cockpitActionScroll,_cockpitSelect,SleepButton.Flyout,CockpitT("VikingControls"));
                Grid.SetRow(_vikingPanel.Root,1);_cockpitPanel.Children.Add(_vikingPanel.Root);
            }
            catch(Exception)
            {
                if(_vikingPanel!=null){_cockpitPanel.Children.Remove(_vikingPanel.Root);_vikingPanel.Dispose();_vikingPanel=null;}
                if(_cockpitActions.Parent is Panel parent)parent.Children.Remove(_cockpitActions);
                _cockpitActions.Orientation=Orientation.Horizontal;_cockpitActionScroll.Content=_cockpitActions;
                _cockpitActionScroll.Visibility=Visibility.Visible;if(_cockpitMeta!=null)_cockpitMeta.Visibility=Visibility.Visible;
            }
        }
    }

    private void CloseCockpit()
    {
        if(_windowPresentation.Audio&&!_cockpitClosing)SetAudioFullscreen(false);
        SetVikingControls(false);if(!RadioMiniVisible)ClearRadioLogo();
        if(_cockpitMode=="radio")LeaveRadioSpectrum();
        _cockpitClock.Stop();DisableCockpitAnalyzer();
        if(_cockpitMode=="music")SetMusicSkinAnalysis(false);
        if(_cockpitSelect!=null)_cockpitSelect.SelectionChanged-=CockpitSelectionChanged;
        _cockpitSelect=null;_cockpitPanel=null;_cockpitMeta=_cockpitActions=null;_cockpitActionScroll=null;_cockpitSkin?.Dispose();_cockpitSkin=null;
        _cockpitTime=_cockpitTitle=_cockpitInfo=_cockpitSignal=null;_cockpitPlay=_cockpitStop=_cockpitRadioSpectrum=null;_cockpitRadioVolume=null;_cockpitMode=null;
        if(RadioCockpitHost!=null){RadioCockpitHost.Children.Clear();RadioCockpitHost.Visibility=Visibility.Collapsed;RadioStandardContent.Visibility=Visibility.Visible;}
        if(MusicCockpitHost!=null){MusicCockpitHost.Children.Clear();MusicCockpitHost.Visibility=Visibility.Collapsed;MusicStandardContent.Visibility=Visibility.Visible;}
        if(!_cockpitClosing&&!_musicClosing&&_musicPage)RefreshMusicEqControls();
    }
}
