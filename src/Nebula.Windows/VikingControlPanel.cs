using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;

namespace Nebula.Windows;

// Moves the same cockpit buttons into a sliding left rail. The video surface
// is a sibling, so menu/animation never recreates or pauses its player.
internal sealed class VikingControlPanel : IDisposable
{
    private const double PanelWidth=174;
    private readonly StackPanel actions,vertical;
    private readonly ScrollViewer originalHost;
    private readonly ComboBox select;
    private readonly FlyoutBase? timerFlyout;
    private readonly Grid rail=new(){Width=PanelWidth+34,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
    private readonly TranslateTransform slide=new(){X=-PanelWidth};
    private readonly Button grip;
    private readonly Dictionary<Button,object> captions=new();
    private readonly object? originalHeader;
    private readonly Border wood;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(3)};
    private Storyboard? animation;
    private bool shown,menuOpen,timerOpen,disposed;
    public Grid Root{get;}=new(){Background=new SolidColorBrush(new global::Windows.UI.Color{A=0,R=0,G=0,B=0}),FlowDirection=FlowDirection.LeftToRight};

    private static SolidColorBrush Brush(uint rgb)=>new(new global::Windows.UI.Color{A=255,R=(byte)(rgb>>16),G=(byte)(rgb>>8),B=(byte)rgb});
    public VikingControlPanel(StackPanel actions,ScrollViewer originalHost,ComboBox select,FlyoutBase? timerFlyout,string openLabel)
    {
        this.actions=actions;this.originalHost=originalHost;this.select=select;this.timerFlyout=timerFlyout;
        originalHost.Content=null;actions.Orientation=Orientation.Vertical;
        int index=0;
        originalHeader=select.Header;select.Header="✧ "+select.Header;
        foreach(var control in actions.Children.OfType<Control>())
        {
            control.HorizontalAlignment=HorizontalAlignment.Stretch;control.Background=Brush(0x38271A);
            control.BorderBrush=Brush(0x9A7544);control.Foreground=Brush(0xE8D6B6);
            if(control is Button button)
            {
                captions[button]=button.Content;
                string prefix=index switch{0=>"▶ ",1=>"■ ",3=>"◷ ",4=>"⏰ ",_=>""};
                button.Content=prefix+button.Content;button.Click+=OnControlClick;
            }
            index++;
        }
        vertical=new StackPanel{Spacing=8};
        vertical.Children.Add(new TextBlock{Text="ᚾ  VIKING  ᚾ",Foreground=Brush(0xE0BD78),FontSize=14,
            FontWeight=Microsoft.UI.Text.FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center});
        vertical.Children.Add(actions);
        var scroll=new ScrollViewer{Content=vertical,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollMode=ScrollMode.Disabled};
        wood=new Border{Child=scroll,Width=PanelWidth,Padding=new Thickness(9),BorderBrush=Brush(0xC49A55),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(0,14,14,0),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,
            Background=Brush(0x24170F),IsHitTestVisible=false};
        rail.Children.Add(wood);
        grip=new Button{Content="ᚱ",Width=34,Height=76,Padding=new Thickness(3),HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Center,Foreground=Brush(0x087BFF),Background=Brush(0x07182A),
            BorderBrush=Brush(0x087BFF),BorderThickness=new Thickness(1),FontSize=21};
        AutomationProperties.SetName(grip,openLabel);
        grip.Click+=(_,_)=>SetOpen(!shown);
        rail.Children.Add(grip);rail.RenderTransform=slide;
        var touchSurface=new Grid{Background=new SolidColorBrush(new global::Windows.UI.Color{A=0,R=0,G=0,B=0})};
        touchSurface.PointerPressed+=OnPointerPressed;Root.Children.Add(touchSurface);Root.Children.Add(rail);
        Root.SizeChanged+=(_,args)=>
        {
            Root.Clip=new RectangleGeometry{Rect=new Rect(0,0,args.NewSize.Width,args.NewSize.Height)};
            wood.MaxHeight=Math.Max(50,args.NewSize.Height-8);
        };
        wood.PointerEntered+=OnPointerEntered;wood.KeyDown+=OnKeyDown;
        select.DropDownOpened+=OnDropDownOpened;select.DropDownClosed+=OnDropDownClosed;
        if(timerFlyout!=null){timerFlyout.Opened+=OnTimerOpened;timerFlyout.Closed+=OnTimerClosed;}
        timer.Tick+=(_,_)=>{timer.Stop();if(!menuOpen&&!timerOpen)SetOpen(false);};
    }
    private void OnControlClick(object sender,RoutedEventArgs args)=>Touch();
    private void OnPointerPressed(object sender,PointerRoutedEventArgs args){if(!shown)SetOpen(true);else Touch();}
    private void OnPointerEntered(object sender,PointerRoutedEventArgs args){if(shown)Touch();}
    private void OnKeyDown(object sender,KeyRoutedEventArgs args)=>Touch();
    private void OnDropDownOpened(object? sender,object args){menuOpen=true;timer.Stop();}
    private void OnDropDownClosed(object? sender,object args){menuOpen=false;Touch();}
    private void OnTimerOpened(object? sender,object args){timerOpen=true;timer.Stop();}
    private void OnTimerClosed(object? sender,object args){timerOpen=false;Touch();}
    private void Touch()
    {
        if(disposed||!shown)return;
        timer.Stop();if(!menuOpen&&!timerOpen)timer.Start();
    }
    private void SetOpen(bool open)
    {
        if(disposed||(!open&&(menuOpen||timerOpen)))return;
        if(open==shown){Touch();return;}
        shown=open;timer.Stop();grip.Content=open?"‹":"ᚱ";wood.IsHitTestVisible=open;
        animation?.Stop();var storyboard=new Storyboard();
        var motion=new DoubleAnimation{To=open?0:-PanelWidth,Duration=new Duration(TimeSpan.FromMilliseconds(180))};
        Storyboard.SetTarget(motion,slide);Storyboard.SetTargetProperty(motion,"X");storyboard.Children.Add(motion);
        animation=storyboard;
        storyboard.Completed+=(_,_)=>{if(!disposed&&ReferenceEquals(animation,storyboard)){slide.X=shown?0:-PanelWidth;storyboard.Stop();}};
        try{storyboard.Begin();}catch(Exception){slide.X=open?0:-PanelWidth;}
        if(open)Touch();
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;timer.Stop();animation?.Stop();
        select.DropDownOpened-=OnDropDownOpened;select.DropDownClosed-=OnDropDownClosed;select.Header=originalHeader;
        if(timerFlyout!=null){timerFlyout.Opened-=OnTimerOpened;timerFlyout.Closed-=OnTimerClosed;}
        foreach(var control in actions.Children.OfType<Control>())
        {
            if(control is Button button){button.Click-=OnControlClick;if(captions.TryGetValue(button,out var caption))button.Content=caption;}
            control.ClearValue(Control.BackgroundProperty);control.ClearValue(Control.BorderBrushProperty);
            control.ClearValue(Control.ForegroundProperty);control.ClearValue(FrameworkElement.HorizontalAlignmentProperty);
        }
        vertical.Children.Remove(actions);actions.Orientation=Orientation.Horizontal;originalHost.Content=actions;
        Root.Children.Clear();
    }
}
