using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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
    private readonly ProgressBar progress;
    private readonly Image artwork;
    private readonly SymbolIcon fallback;
    private readonly Button play,stop,choose,timerButton;
    private readonly Button? previous,next;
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
        root=new Grid{RequestedTheme=ElementTheme.Dark,FlowDirection=flow,Background=Brush(0x07121F),Padding=new Thickness(10),RowSpacing=6};
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var card=new Grid{ColumnSpacing=9};
        card.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(80)});
        card.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var art=new Grid{Height=80,Width=80,Background=Brush(0x173247)};
        fallback=new SymbolIcon{Symbol=mode==MiniPlayback.Radio?Symbol.Audio:Symbol.MusicInfo,Foreground=Brush(0x65E6FF)};
        artwork=new Image{Stretch=Stretch.UniformToFill,Visibility=Visibility.Collapsed};art.Children.Add(fallback);art.Children.Add(artwork);
        var border=new Border{Child=art,BorderBrush=Brush(0x087BFF),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),HorizontalAlignment=HorizontalAlignment.Center};card.Children.Add(border);
        var info=new StackPanel{Spacing=3};
        title=Text(window.Title,18);title.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        details=Text("",13);status=Text("",12);status.Foreground=Brush(0x65E6FF);
        position=Text("",12);position.FlowDirection=FlowDirection.LeftToRight;progress=new ProgressBar{Minimum=0,Maximum=1000,Height=5,Foreground=Brush(0x087BFF)};
        info.Children.Add(title);info.Children.Add(details);info.Children.Add(status);
        if(mode==MiniPlayback.Music){info.Children.Add(progress);info.Children.Add(position);}
        Grid.SetColumn(info,1);card.Children.Add(info);root.Children.Add(card);

        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=5};
        if(mode==MiniPlayback.Music)
        {
            previous=Button("◀◀");previous.Click+=(_,_)=>Previous?.Invoke();actions.Children.Add(previous);
        }
        play=Button(labelPlay);play.Click+=(_,_)=>PlayPause?.Invoke();actions.Children.Add(play);
        if(mode==MiniPlayback.Music)
        {
            next=Button("▶▶");next.Click+=(_,_)=>Next?.Invoke();actions.Children.Add(next);
        }
        stop=Button(t("CockpitStop"));stop.Click+=(_,_)=>Stop?.Invoke();actions.Children.Add(stop);
        timerButton=Button(labelTimer);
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
        timerActions.Children.Add(timerExtend15);timerActions.Children.Add(timerExtend30);timerActions.Children.Add(timerCancel);timerStack.Children.Add(timerActions);
        timerFlyout=new Flyout{Content=timerStack};timerButton.Flyout=timerFlyout;actions.Children.Add(timerButton);
        var pin=new CheckBox{Content=t("MiniAlwaysTop")};
        pin.Click+=(_,_)=>{try{if(appWindow.Presenter is OverlappedPresenter p)p.IsAlwaysOnTop=pin.IsChecked==true;}catch(Exception){pin.IsChecked=false;}};
        actions.Children.Add(pin);
        var actionScroll=new ScrollViewer{Content=actions,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        Grid.SetRow(actionScroll,1);root.Children.Add(actionScroll);

        var pickerRow=new Grid{ColumnSpacing=6};
        pickerRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        pickerRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        choices=new ComboBox{PlaceholderText=t(mode==MiniPlayback.Radio?"MiniFavorites":"MiniPlaylists"),HorizontalAlignment=HorizontalAlignment.Stretch,
            DisplayMemberPath=nameof(MiniPlayerChoice.Label),SelectedValuePath=nameof(MiniPlayerChoice.Key)};
        choose=Button(t("MusicEqPlay"));choose.IsEnabled=false;
        choices.SelectionChanged+=(_,_)=>choose.IsEnabled=choices.SelectedItem is MiniPlayerChoice;
        choose.Click+=(_,_)=>{if(choices.SelectedItem is MiniPlayerChoice option)Pick?.Invoke(option.Key);};
        pickerRow.Children.Add(choices);Grid.SetColumn(choose,1);pickerRow.Children.Add(choose);Grid.SetRow(pickerRow,2);root.Children.Add(pickerRow);
        window.Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollMode=ScrollMode.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        root.Loaded+=(_,_)=>Configure();
        window.Activated+=(_,_)=>Changed?.Invoke();
        appWindow.Changed+=OnWindowChanged;
        window.Closed+=(_,_)=>{if(closed)return;closed=true;try{appWindow.Changed-=OnWindowChanged;}catch(Exception){}artwork.Source=null;Closed?.Invoke();};
    }

    private void Configure()
    {
        if(configured||closed)return;configured=true;
        try
        {
            double scale=root.XamlRoot?.RasterizationScale??1;
            appWindow.Resize(new SizeInt32((int)(470*scale),(int)(255*scale)));
        }
        catch(Exception){}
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
    public void Render(string name,string subtitle,string state,bool hasSelection,bool canToggle,bool playing,long elapsed,long duration,ImageSource? cover,TimeSpan remaining)
    {
        if(!Visible)return;
        title.Text=name;details.Text=subtitle;status.Text=state;
        play.Content=playing?labelPause:labelPlay;play.IsEnabled=hasSelection&&canToggle;stop.IsEnabled=hasSelection;
        if(previous!=null)previous.IsEnabled=hasSelection;if(next!=null)next.IsEnabled=hasSelection;
        if(mode==MiniPlayback.Music)
        {
            progress.Value=duration>0?Math.Clamp(1000d*elapsed/duration,0,1000):0;
            position.Text=Time(elapsed)+" / "+(duration>0?Time(duration):"--:--");
        }
        if(!ReferenceEquals(artwork.Source,cover))artwork.Source=cover;
        artwork.Visibility=cover==null?Visibility.Collapsed:Visibility.Visible;
        fallback.Visibility=cover==null?Visibility.Visible:Visibility.Collapsed;
        bool active=remaining>TimeSpan.Zero;
        timerButton.Content=active?"◷ "+remaining.ToString(@"hh\:mm\:ss"):labelTimer;
        timerExtend15.IsEnabled=timerExtend30.IsEnabled=timerCancel.IsEnabled=active;
    }
    private static string Time(long ms)=>TimeSpan.FromMilliseconds(Math.Max(0,ms)).ToString(@"hh\:mm\:ss");
    public void Dispose()
    {
        if(closed)return;
        try{window.Close();}finally{closed=true;artwork.Source=null;}
    }
}
