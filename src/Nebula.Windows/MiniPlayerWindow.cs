using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Graphics;

namespace Nebula.Windows;

internal sealed record MiniPlayerChoice(string Key,string Label);

// Two independently movable WinUI windows, no owned MediaPlayer. They
// dispatch explicit controls to the main application's single playback owner.
internal sealed class MiniPlayerWindow : IDisposable
{
    private readonly Window window=new();
    private readonly AppWindow appWindow;
    private readonly Grid root;
    private readonly TextBlock title,details,status,position;
    private readonly Slider? seek;
    private readonly DispatcherTimer seekDebounce=new(){Interval=TimeSpan.FromMilliseconds(250)};
    private bool seekUpdating,seekPending;
    private long seekGeneration=-1,seekDuration;
    private readonly Image artwork;
    private readonly SymbolIcon fallback;
    private readonly Button play,stop,choose,timerButton;
    private readonly Button? previous,next;
    private readonly Slider? volume;
    private readonly TextBlock? meterLabel;
    private readonly Border[] meterSegments=[];
    private readonly SolidColorBrush meterOff=Brush(0x172C42),meterOn=Brush(0x00A8FF),meterPeak=Brush(0x69C9FF);
    private bool volumeUpdating;
    private int shownSegments=-1;
    private readonly ComboBox choices;
    private readonly NumberBox minutes;
    private readonly Button timerStart,timerCancel,timerExtend15,timerExtend30;
    private readonly string labelPlay,labelPause,labelTimer;
    private readonly Flyout timerFlyout;
    private readonly MiniPlayback mode;
    private bool closed,configured;
    private MiniPlayerChoice[] options=[];
    public bool Visible
    {
        get
        {
            if(closed)return false;
            try{return appWindow.IsVisible&&
                (appWindow.Presenter is not OverlappedPresenter p||p.State!=OverlappedPresenterState.Minimized);}
            catch(Exception){return false;}
        }
    }
    public event Action? Changed;
    public event Action? Closed;
    public event Action? PlayPause;
    public event Action? Stop;
    public event Action? Previous;
    public event Action? Next;
    public event Action<string>? Pick;
    public event Action<int>? SetTimer;
    public event Action<double>? VolumeChanged;
    public event Action<long,long>? SeekRequested;
    public event Action? CancelTimer;
    public event Action<int>? ExtendTimer;

    private static SolidColorBrush Brush(uint rgb)=>new(new global::Windows.UI.Color{A=255,R=(byte)(rgb>>16),G=(byte)(rgb>>8),B=(byte)rgb});
    private static TextBlock Text(string text,double size)=>new(){Text=text,FontSize=size,Foreground=Brush(0xF4FBFF),TextTrimming=TextTrimming.CharacterEllipsis};
    private static Button Button(string label)=>new(){Content=label,MinHeight=38,Padding=new Thickness(9,4,9,4)};

    public MiniPlayerWindow(MiniPlayback mode,Func<string,string> t,FlowDirection flow)
    {
        appWindow=window.AppWindow;this.mode=mode;labelPlay=t("MusicEqPlay");labelPause=t("MusicEqPause");labelTimer=t("SleepName");
        window.Title=t(mode==MiniPlayback.Radio?"MiniRadioTitle":"MiniMusicTitle");
        AppBrand.TryApply(window);
        bool music=mode==MiniPlayback.Music;
        Button Control(string label){var button=Button(label);button.MinHeight=44;button.CornerRadius=new CornerRadius(3);return button;}
        root=new Grid{RequestedTheme=ElementTheme.Dark,FlowDirection=flow,Background=Brush(0x03070E),Padding=new Thickness(10),RowSpacing=6};
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var card=new Grid{ColumnSpacing=9,Padding=new Thickness(7),Background=Brush(0x080F1B)};
        double artSize=68;
        card.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(artSize)});
        card.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var art=new Grid{Height=artSize,Width=artSize,Background=Brush(0x173247)};
        fallback=new SymbolIcon{Symbol=mode==MiniPlayback.Radio?Symbol.Audio:Symbol.MusicInfo,Foreground=Brush(0x65E6FF)};
        artwork=new Image{Stretch=music?Stretch.UniformToFill:Stretch.Uniform,Visibility=Visibility.Collapsed};art.Children.Add(fallback);art.Children.Add(artwork);
        var border=new Border{Child=art,BorderBrush=Brush(0x087BFF),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),HorizontalAlignment=HorizontalAlignment.Center};card.Children.Add(border);
        var info=new StackPanel{Spacing=3};
        title=Text(window.Title,18);title.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        details=Text("",13);status=Text("",12);status.Foreground=Brush(0x65E6FF);
        position=Text("",12);position.FlowDirection=FlowDirection.LeftToRight;
        info.Children.Add(title);info.Children.Add(details);info.Children.Add(status);
        {
            // Same original compact LCD face for local music and live radio.
            var mono=new FontFamily("Consolas");title.FontFamily=mono;title.Foreground=Brush(0x69C9FF);title.FontSize=18;title.TextWrapping=TextWrapping.Wrap;title.MaxLines=2;
            if(music)
            {
                position.FontFamily=mono;position.FontSize=17;position.Foreground=Brush(0xF4FBFF);position.TextWrapping=TextWrapping.Wrap;
                seek=new Slider{Minimum=0,Maximum=1,MinHeight=40,StepFrequency=1,SmallChange=1,LargeChange=10,
                    FlowDirection=FlowDirection.LeftToRight,IsEnabled=false,Foreground=Brush(0x00A8FF)};
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(seek,t("MusicEqSeekAction/Content"));
                seek.ValueChanged+=(_,args)=>
                {
                    if(seekUpdating||closed||!seek.IsEnabled)return;
                    seekPending=true;position.Text=Time(MiniPlayerLayout.SeekMilliseconds(args.NewValue,seekDuration))+" / "+Time(seekDuration);
                    seekDebounce.Stop();seekDebounce.Start();
                };
                seekDebounce.Tick+=(_,_) =>
                {
                    seekDebounce.Stop();
                    if(!closed&&seekPending&&seek.IsEnabled)
                    {
                        seekPending=false;SeekRequested?.Invoke(seekGeneration,MiniPlayerLayout.SeekMilliseconds(seek.Value,seekDuration));
                    }
                };
                info.Children.Add(position);info.Children.Add(seek);
            }
            var meter=new Grid{ColumnSpacing=6,FlowDirection=FlowDirection.LeftToRight};
            meter.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            meter.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            meterLabel=Text("—",11);meterLabel.FontFamily=mono;meterLabel.Foreground=Brush(0x69C9FF);meterLabel.MinWidth=38;
            meter.Children.Add(meterLabel);
            var lights=new Grid{ColumnSpacing=2,Height=7,VerticalAlignment=VerticalAlignment.Center};
            meterSegments=new Border[MiniPlayerLayout.Segments];
            for(int i=0;i<meterSegments.Length;i++)
            {
                lights.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                var led=new Border{Background=meterOff,CornerRadius=new CornerRadius(1)};
                Grid.SetColumn(led,i);lights.Children.Add(led);meterSegments[i]=led;
            }
            Grid.SetColumn(lights,1);meter.Children.Add(lights);info.Children.Add(meter);
        }
        Grid.SetColumn(info,1);card.Children.Add(info);
        root.Children.Add(new Border{Child=card,BorderBrush=Brush(0x19547B),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(4)});

        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=5};
        if(mode==MiniPlayback.Music)
        {
            previous=Control("◀◀");previous.MinWidth=48;previous.Click+=(_,_)=>Previous?.Invoke();actions.Children.Add(previous);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(previous,t("MusicPrevious"));ToolTipService.SetToolTip(previous,t("MusicPrevious"));
        }
        play=Control(labelPlay);if(music)play.MinWidth=90;play.Click+=(_,_)=>PlayPause?.Invoke();actions.Children.Add(play);
        if(mode==MiniPlayback.Music)
        {
            next=Control("▶▶");next.MinWidth=48;next.Click+=(_,_)=>Next?.Invoke();actions.Children.Add(next);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(next,t("MusicNext"));ToolTipService.SetToolTip(next,t("MusicNext"));
        }
        stop=Control(t("CockpitStop"));stop.Click+=(_,_)=>Stop?.Invoke();actions.Children.Add(stop);
        timerButton=Control(labelTimer);
        var timerStack=new StackPanel{Spacing=6,Width=260};
        var note=new TextBlock{Text=t("MiniTimerNote"),TextWrapping=TextWrapping.Wrap};
        timerStack.Children.Add(note);
        minutes=new NumberBox{Header=t("MiniMinutes"),Value=60,Minimum=1,Maximum=720,SmallChange=5,SpinButtonPlacementMode=NumberBoxSpinButtonPlacementMode.Inline,FlowDirection=FlowDirection.LeftToRight};
        timerStack.Children.Add(minutes);
        timerStart=Button(t("SleepStart"));timerStart.Click+=(_,_)=>
        {if(double.IsFinite(minutes.Value)&&minutes.Value>=1&&minutes.Value<=720)SetTimer?.Invoke((int)minutes.Value);};
        timerStack.Children.Add(timerStart);
        var timerActions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=5};
        timerExtend15=Button("+15");timerExtend30=Button("+30");timerCancel=Button(t("RadioDialogCancel"));
        timerExtend15.Click+=(_,_)=>ExtendTimer?.Invoke(15);timerExtend30.Click+=(_,_)=>ExtendTimer?.Invoke(30);
        timerCancel.Click+=(_,_)=>CancelTimer?.Invoke();
        timerActions.Children.Add(timerExtend15);timerActions.Children.Add(timerExtend30);timerActions.Children.Add(timerCancel);
        timerStack.Children.Add(new ScrollViewer{Content=timerActions,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
        timerFlyout=new Flyout{Content=new ScrollViewer{Content=timerStack,MaxHeight=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollMode=ScrollMode.Disabled}};timerButton.Flyout=timerFlyout;
        var pin=new CheckBox{Content=t("MiniAlwaysTop")};
        pin.Click+=(_,_)=>{try{if(appWindow.Presenter is OverlappedPresenter p)p.IsAlwaysOnTop=pin.IsChecked==true;}catch(Exception){pin.IsChecked=false;}};
        {
            actions.HorizontalAlignment=HorizontalAlignment.Center;
            var settings=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
            volume=new Slider{Header=t("MusicAppVolume/Header"),Width=135,Minimum=0,Maximum=100,Value=100,VerticalAlignment=VerticalAlignment.Center};
            volume.ValueChanged+=(_,args)=>{if(!volumeUpdating&&!closed)VolumeChanged?.Invoke(args.NewValue);};
            settings.Children.Add(volume);settings.Children.Add(timerButton);settings.Children.Add(pin);
            var settingsScroll=new ScrollViewer{Content=settings,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
            Grid.SetRow(settingsScroll,2);root.Children.Add(settingsScroll);
        }
        var actionScroll=new ScrollViewer{Content=actions,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        Grid.SetRow(actionScroll,1);root.Children.Add(actionScroll);

        var pickerRow=new Grid{ColumnSpacing=6};
        pickerRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        pickerRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        choices=new ComboBox{PlaceholderText=t(mode==MiniPlayback.Radio?"MiniFavorites":"MiniPlaylists"),HorizontalAlignment=HorizontalAlignment.Stretch,
            DisplayMemberPath=nameof(MiniPlayerChoice.Label),SelectedValuePath=nameof(MiniPlayerChoice.Key)};
        choose=Control(t("MusicEqPlay"));choose.IsEnabled=false;
        choices.SelectionChanged+=(_,_)=>choose.IsEnabled=choices.SelectedItem is MiniPlayerChoice;
        choose.Click+=(_,_)=>{if(choices.SelectedItem is MiniPlayerChoice option)Pick?.Invoke(option.Key);};
        pickerRow.Children.Add(choices);Grid.SetColumn(choose,1);pickerRow.Children.Add(choose);Grid.SetRow(pickerRow,3);root.Children.Add(pickerRow);
        window.Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollMode=ScrollMode.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        root.Loaded+=(_,_)=>Configure();
        window.Activated+=(_,_)=>Changed?.Invoke();
        appWindow.Changed+=OnWindowChanged;
        window.Closed+=(_,_)=>{if(closed)return;closed=true;seekDebounce.Stop();try{appWindow.Changed-=OnWindowChanged;}catch(Exception){}artwork.Source=null;Closed?.Invoke();};
    }

    private void Configure()
    {
        if(configured||closed)return;configured=true;
        try
        {
            double scale=root.XamlRoot?.RasterizationScale??1;
            var display=DisplayArea.GetFromWindowId(appWindow.Id,DisplayAreaFallback.Nearest);
            var work=display?.WorkArea;
            var size=MiniPlayerLayout.Size(mode,scale,work?.Width??0,work?.Height??0);
            appWindow.Resize(new SizeInt32(size.Width,size.Height));
        }
        catch(Exception){}
        {
            try
            {
                if(AppWindowTitleBar.IsCustomizationSupported()&&!new global::Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
                {
                    var bar=appWindow.TitleBar;var ink=global::Windows.UI.Color.FromArgb(255,5,12,22);
                    var bright=global::Windows.UI.Color.FromArgb(255,105,201,255);
                    bar.BackgroundColor=bar.ButtonBackgroundColor=ink;bar.ForegroundColor=bar.ButtonForegroundColor=bright;
                    bar.ButtonHoverBackgroundColor=global::Windows.UI.Color.FromArgb(255,21,53,75);
                    bar.ButtonHoverForegroundColor=global::Windows.UI.Color.FromArgb(255,255,255,255);
                }
            }
            catch(Exception){/* Windows 10 or system-managed contrast keeps its own title bar. */}
        }
        Changed?.Invoke();
    }
    private void OnWindowChanged(AppWindow sender,AppWindowChangedEventArgs args)=>Changed?.Invoke();
    public void Open(){if(!closed)window.Activate();}
    public void SetChoices(MiniPlayerChoice[] items)
    {
        if(closed||options.SequenceEqual(items))return;
        var key=choices.SelectedValue as string;options=items;choices.ItemsSource=options;
        if(key!=null&&items.Any(x=>x.Key==key))choices.SelectedValue=key;
        choose.IsEnabled=choices.SelectedItem is MiniPlayerChoice;
    }
    public void Render(string name,string subtitle,string state,bool hasSelection,bool canToggle,bool playing,long elapsed,long duration,ImageSource? cover,TimeSpan remaining,double volumePercent=100,double? signal=null,bool bass=false,bool canSeek=false,long generation=-1)
    {
        if(!Visible)return;
        if(title.Text!=name){title.Text=name;ToolTipService.SetToolTip(title,name);}
        if(details.Text!=subtitle)details.Text=subtitle;if(status.Text!=state)status.Text=state;
        play.Content=playing?labelPause:labelPlay;play.IsEnabled=hasSelection&&canToggle;stop.IsEnabled=hasSelection;
        if(previous!=null)previous.IsEnabled=hasSelection;if(next!=null)next.IsEnabled=hasSelection;
        if(seek!=null)
        {
            if(seekGeneration!=generation||!canSeek||duration<=0)
            {seekDebounce.Stop();seekPending=false;}
            seekGeneration=generation;seekDuration=duration;
            seekUpdating=true;
            try
            {
                seek.IsEnabled=canSeek&&duration>0;
                seek.Maximum=Math.Max(1,duration/1000d);
                if(!seekPending)seek.Value=Math.Clamp(elapsed/1000d,0,seek.Maximum);
            }
            finally{seekUpdating=false;}
            position.Text=Time(seekPending?MiniPlayerLayout.SeekMilliseconds(seek.Value,duration):elapsed)+" / "+(duration>0?Time(duration):"--:--");
        }
        if(volume!=null&&double.IsFinite(volumePercent)&&Math.Abs(volume.Value-volumePercent)>.1)
        {volumeUpdating=true;try{volume.Value=Math.Clamp(volumePercent,0,100);}finally{volumeUpdating=false;}}
        RenderMeter(signal,bass);
        if(!ReferenceEquals(artwork.Source,cover))artwork.Source=cover;
        artwork.Visibility=cover==null?Visibility.Collapsed:Visibility.Visible;
        fallback.Visibility=cover==null?Visibility.Visible:Visibility.Collapsed;
        bool active=remaining>TimeSpan.Zero;
        timerButton.Content=active?"◷ "+remaining.ToString(@"hh\:mm\:ss"):labelTimer;
        timerExtend15.IsEnabled=timerExtend30.IsEnabled=timerCancel.IsEnabled=active;
    }
    public void RenderMeter(double? signal,bool bass=false)
    {
        if(meterLabel==null)return;
        string label=signal.HasValue?(bass?"BASS":"RMS"):"—";
        if(meterLabel.Text!=label)meterLabel.Text=label;
        int count=MiniPlayerLayout.LevelSegments(signal);
        if(count==shownSegments)return;shownSegments=count;
        for(int i=0;i<meterSegments.Length;i++)meterSegments[i].Background=i>=count?meterOff:i>=8?meterPeak:meterOn;
    }
    private static string Time(long ms)=>TimeSpan.FromMilliseconds(Math.Max(0,ms)).ToString(@"hh\:mm\:ss");
    public void Dispose()
    {
        if(closed)return;
        try{window.Close();}finally{closed=true;seekDebounce.Stop();artwork.Source=null;}
    }
}
