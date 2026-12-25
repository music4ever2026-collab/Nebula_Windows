using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using global::Windows.Foundation;
using global::Windows.Graphics.Imaging;
using global::Windows.Storage;

namespace Nebula.Windows.Personal;

// Original Android artwork, landscape portrait kept completely visible.
// Driven only by the existing cockpit's measured PCM frame; no extra timer,
// sound generator, scene animation, music source, or network activity.
internal sealed class PersonalDjaneSkin:IDisposable
{
    private static global::Windows.UI.Color Color(uint rgb,byte alpha=255)=>new(){A=alpha,R=(byte)(rgb>>16),G=(byte)(rgb>>8),B=(byte)rgb};
    private readonly Image _background=new(){Stretch=Stretch.UniformToFill,Opacity=.20};
    private readonly Image _portrait=new(){Stretch=Stretch.Uniform};
    private readonly Canvas _overlay=new(){IsHitTestVisible=false};
    private readonly Rectangle[] _bars=new Rectangle[24];
    private readonly Rectangle _bottomGlow;
    private readonly Ellipse _highGlow;
    private readonly TextBlock _title=new(){FontSize=15,TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,MaxLines=1};
    private readonly Border _card;
    private readonly float[] _levels=new float[24];
    private bool _disposed;
    internal Grid Root{get;}=new(){Background=new SolidColorBrush(Color(0x000000))};

    internal PersonalDjaneSkin(string title)
    {
        Root.Children.Add(_background);Root.Children.Add(_portrait);
        var bottomBrush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
        bottomBrush.GradientStops.Add(new GradientStop{Color=Color(0x087BFF,0),Offset=0});
        bottomBrush.GradientStops.Add(new GradientStop{Color=Color(0x087BFF,0),Offset=.65});
        bottomBrush.GradientStops.Add(new GradientStop{Color=Color(0x087BFF),Offset=1});
        _bottomGlow=new Rectangle{Fill=bottomBrush,Opacity=.035,IsHitTestVisible=false};
        Root.Children.Add(_bottomGlow);
        _highGlow=new Ellipse{Fill=new SolidColorBrush(Color(0x35C8FF)),Opacity=0};
        _overlay.Children.Add(_highGlow);
        var blue=new SolidColorBrush(Color(0x35C8FF));
        for(int i=0;i<24;i++)
        {
            var bar=new Rectangle{Fill=blue,RadiusX=2,RadiusY=2,Opacity=0};
            _bars[i]=bar;_overlay.Children.Add(bar);
        }
        Root.Children.Add(_overlay);
        _overlay.SizeChanged+=(_,_)=>Draw();
        _title.Text=title;_title.Foreground=new SolidColorBrush(Color(0xFFFFFF));
        _card=new Border{Child=_title,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,
            Background=new SolidColorBrush(Color(0x080B12,184)),BorderBrush=new SolidColorBrush(Color(0x087BFF,100)),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(14),Padding=new Thickness(12,7,12,7),Margin=new Thickness(8,8,8,32),MaxWidth=500,MinWidth=140};
        Root.Children.Add(_card);
    }

    internal async Task LoadAsync()
    {
        try
        {
            string path=System.IO.Path.Combine(AppContext.BaseDirectory,"Assets","Personal","nebula_djane.png");
            if(_disposed||!File.Exists(path))return;
            var file=await StorageFile.GetFileFromPathAsync(path);
            using var stream=await file.OpenReadAsync();
            if(stream.Size==0||stream.Size>4*1024*1024)return;
            var decoder=await BitmapDecoder.CreateAsync(stream);
            if(decoder.PixelWidth==0||decoder.PixelHeight==0||decoder.PixelWidth>4096||decoder.PixelHeight>4096)return;
            stream.Seek(0);var bitmap=new BitmapImage();
            if(decoder.PixelWidth>=decoder.PixelHeight)bitmap.DecodePixelWidth=(int)Math.Min(1280u,decoder.PixelWidth);
            else bitmap.DecodePixelHeight=(int)Math.Min(1280u,decoder.PixelHeight);
            await bitmap.SetSourceAsync(stream);
            if(_disposed)return;
            _background.Source=bitmap;_portrait.Source=bitmap;
        }
        catch(Exception){/* missing native artwork: dark panel, no external fallback */}
    }

    internal void SetMetadata(string title){if(!_disposed)_title.Text=title;}
    internal void Signal(ReadOnlySpan<float> levels,bool actual)
    {
        if(_disposed)return;
        for(int i=0;i<24;i++)_levels[i]=actual?PersonalSkinCatalog.Band(levels,i):0;
        Draw();
    }
    private void Draw()
    {
        if(_disposed)return;
        double w=_overlay.ActualWidth,h=_overlay.ActualHeight;
        if(w<=2||h<=2)return;
        double bass=PersonalSkinCatalog.Mean(_levels,0,6),mids=PersonalSkinCatalog.Mean(_levels,6,10),highs=PersonalSkinCatalog.Mean(_levels,16,8);
        _bottomGlow.Opacity=.035+bass*.12+mids*.025;
        double diameter=Math.Min(w,h)*(.32+highs*.16);
        _highGlow.Width=_highGlow.Height=diameter;_highGlow.Opacity=highs*.08;
        Canvas.SetLeft(_highGlow,(w-diameter)/2);Canvas.SetTop(_highGlow,Math.Max(0,h*.30-diameter/2));
        double gap=w*.003,side=w*.12,bw=Math.Max(0,(w-side*2-gap*23)/24);
        for(int i=0;i<24;i++)
        {
            var bar=_bars[i];double value=_levels[i],height=h*(.004+value*.026);
            bar.Width=bw;bar.Height=height;bar.Opacity=value>0?.18+value*.48:0;
            Canvas.SetLeft(bar,side+i*(bw+gap));Canvas.SetTop(bar,h-height);
        }
        if(_card.BorderBrush is SolidColorBrush brush)brush.Color=Color(0x087BFF,(byte)(77+bass*89));
    }

    public void Dispose()
    {
        _disposed=true;Array.Clear(_levels);_background.Source=_portrait.Source=null;_title.Text="";Root.Children.Clear();
    }
}
