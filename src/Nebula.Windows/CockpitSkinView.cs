using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage;

namespace Nebula.Windows;

// Reusable visual-only panel: measured PCM shapes and one silent local video.
// No audio capture, network source or background timer.
// The owner supplies 24 measured bands; with no source the panel stays neutral.
internal sealed class CockpitSkinView : IDisposable
{
    private static SolidColorBrush Brush(uint rgb)=>new(new global::Windows.UI.Color{A=255,R=(byte)(rgb>>16),G=(byte)(rgb>>8),B=(byte)rgb});
    private readonly SolidColorBrush _blue=Brush(0x00A8FF),_soft=Brush(0x65E6FF),_white=Brush(0xF4FBFF),_dark=Brush(0x01040A),
        _orange=Brush(0xFFA52E),_red=Brush(0xFF4B36),_navy=Brush(0x071D35);
    private readonly Canvas _canvas=new(){IsHitTestVisible=false};
    private readonly Grid _art=new();
    private readonly SkinSpectrumFrame _frame=new();
    private readonly Rectangle[] _bars=new Rectangle[24],_peaks=new Rectangle[24];
    private readonly Line[] _segments=new Line[14];
    private readonly Ellipse[] _rings=new Ellipse[3];
    private readonly Polyline[] _pulses=new Polyline[4];
    private readonly Line[] _needles=new Line[2];
    private readonly TextBlock[] _meterLabels=new TextBlock[2];
    private readonly float[] _wave=new float[Spectrum24.WaveCount];
    private float _firstRms,_secondRms;
    private int _pcmChannels;
    private bool _retroValid;
    private TextBlock? _station,_details;
    private VikingLoopView? _viking;
    private readonly string _videoLoading,_videoUnavailable;
    private Image? _skull,_dabLogo;
    private ImageSource? _dabFallback,_dabCover;
    private CompositeTransform? _skullTransform;
    private int _revision;
    private bool _disposed,_signalActive;
    private float _bass;
    private string _skin="DAB SPACE";
    public Grid Root{get;}=new(){Background=Brush(0x020711)};
    public string Skin=>_skin;

    public CockpitSkinView(string videoLoading,string videoUnavailable)
    {
        _videoLoading=videoLoading;_videoUnavailable=videoUnavailable;
        Root.Children.Add(_art);Root.Children.Add(_canvas);
        _canvas.SizeChanged+=(_,_)=>Draw();
    }

    private static TextBlock Label(string text,double size)=>new()
    {Text=text,FontSize=size,Foreground=Brush(0xF4FBFF),TextWrapping=TextWrapping.Wrap,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold};

    public void SetMetadata(string title,string details,ImageSource? cover=null)
    {
        if(_station!=null)_station.Text=title;
        if(_details!=null)_details.Text=details;
        _dabCover=cover;
        if(_dabLogo!=null&&!ReferenceEquals(_dabLogo.Source,cover??_dabFallback))_dabLogo.Source=cover??_dabFallback;
    }

    public async Task SetSkinAsync(string requested,string title,string details)
    {
        if(_disposed)return;
        int rev=++_revision;
        _skin=RadioSkinCatalog.Normalize(requested);
        _viking?.Dispose();_viking=null;
        _art.Children.Clear();_art.ColumnDefinitions.Clear();_canvas.Children.Clear();_station=null;_details=null;
        _skull=null;_dabLogo=null;_dabFallback=null;_dabCover=null;_skullTransform=null;_frame.Clear();_bass=0;_signalActive=false;ClearRetro();
        Root.Background=_dark;
        switch(_skin)
        {
            case "DAB SPACE":
            {
                var background=new Image{Stretch=Stretch.UniformToFill,Opacity=.78};
                var logo=new Image{Stretch=Stretch.Uniform,MaxWidth=340,MaxHeight=340,Margin=new Thickness(10)};
                _dabLogo=logo;
                var logoBox=new Grid{Background=Brush(0x0B1628)};
                logoBox.Children.Add(new SymbolIcon{Symbol=Symbol.Audio,Foreground=_soft,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
                logoBox.Children.Add(logo);
                var card=new Border{BorderBrush=_blue,BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(18),Child=logoBox,Margin=new Thickness(12)};
                var front=new Grid{ColumnSpacing=12,Padding=new Thickness(18)};
                front.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
                front.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(5,GridUnitType.Star)});
                front.Children.Add(card);
                var stack=new StackPanel{Spacing=8,VerticalAlignment=VerticalAlignment.Center};
                _station=Label(title,32);_details=Label(details,18);
                stack.Children.Add(_station);stack.Children.Add(_details);Grid.SetColumn(stack,1);front.Children.Add(stack);
                _art.Children.Add(background);_art.Children.Add(front);
                await LoadLocalAsync(background,"nebula_radio_landscape_background.png",1280,rev);
                await LoadLocalAsync(logo,"nebula_radio_placeholder.png",480,rev);
                if(!_disposed&&rev==_revision){_dabFallback=logo.Source;logo.Source=_dabCover??_dabFallback;}
                break;
            }
            case "NEON BARS":
                Root.Background=Brush(0x000000);
                for(int i=0;i<24;i++)
                {
                    _bars[i]=new Rectangle{Fill=_blue};_peaks[i]=new Rectangle{Fill=_orange,Height=3};
                    _canvas.Children.Add(_bars[i]);_canvas.Children.Add(_peaks[i]);
                }
                for(int i=0;i<_segments.Length;i++)
                {
                    _segments[i]=new Line{Stroke=Brush(0x000000),StrokeThickness=3};
                    _canvas.Children.Add(_segments[i]);
                }
                break;
            case "NEBULA MUSIC":
                Root.Background=_navy;
                AddRings(3);
                var note=Label("♫",48);note.Foreground=_blue;note.HorizontalAlignment=HorizontalAlignment.Center;note.VerticalAlignment=VerticalAlignment.Center;
                _art.Children.Add(note);
                break;
            case "NEBULA PULSE":
                for(int i=0;i<4;i++)
                {
                    _pulses[i]=new Polyline{Stroke=i<2?_blue:_white,StrokeThickness=i<2?6:1.8,Opacity=i<2 ? .65 : 1,Points=new PointCollection()};
                    _canvas.Children.Add(_pulses[i]);
                }
                break;
            case "RETRO LCD":
                Root.Background=Brush(0x161D09);
                for(int i=0;i<24;i++)
                {
                    _bars[i]=new Rectangle{Fill=Brush(0xA8CE36)};
                    _peaks[i]=new Rectangle{Fill=Brush(0xE2F59A),Height=3};
                    _canvas.Children.Add(_bars[i]);_canvas.Children.Add(_peaks[i]);
                }
                for(int i=0;i<_segments.Length;i++)
                {
                    _segments[i]=new Line{Stroke=Brush(0x161D09),StrokeThickness=2};
                    _canvas.Children.Add(_segments[i]);
                }
                break;
            case "ANALOG RMS":
                Root.Background=Brush(0x251A10);
                for(int i=0;i<_segments.Length;i++)
                {
                    _segments[i]=new Line{Stroke=Brush(i%7>=5?0xFA7050u:0xE3C38Fu),StrokeThickness=2};
                    _canvas.Children.Add(_segments[i]);
                }
                for(int i=0;i<2;i++)
                {
                    _needles[i]=new Line{Stroke=Brush(0xF5AE42),StrokeThickness=3};
                    _meterLabels[i]=Label("",20);_meterLabels[i].Foreground=Brush(0xFFF0D0);
                    _canvas.Children.Add(_needles[i]);_canvas.Children.Add(_meterLabels[i]);
                }
                break;
            case "CRT SCOPE":
                Root.Background=Brush(0x03150E);
                for(int i=0;i<_segments.Length;i++)
                {
                    _segments[i]=new Line{Stroke=Brush(0x17402B),StrokeThickness=1};
                    _canvas.Children.Add(_segments[i]);
                }
                _pulses[0]=new Polyline{Stroke=Brush(0x80F3A1),StrokeThickness=2,Points=new PointCollection()};
                _canvas.Children.Add(_pulses[0]);
                break;
            case "NEBULA VIKING":
                Root.Background=Brush(0x000000);_viking=new VikingLoopView(_videoLoading,_videoUnavailable);
                _art.Children.Add(_viking.Root);
                break;
            case "NEBULA SKULL BASS":
                Root.Background=_navy;
                _skullTransform=new CompositeTransform();
                _skull=new Image{Stretch=Stretch.Uniform,RenderTransformOrigin=new Point(.5,.5),RenderTransform=_skullTransform};
                _art.Children.Add(_skull);AddRings(2);
                await LoadLocalAsync(_skull,"nebula_skull_bass.png",1280,rev);
                break;
        }
        if(!_disposed&&rev==_revision)Draw();
    }

    private void AddRings(int count)
    {
        for(int i=0;i<count;i++)
        {
            _rings[i]=new Ellipse{Stroke=i==0?_blue:_soft,StrokeThickness=i==0?1:2};
            _canvas.Children.Add(_rings[i]);
        }
    }

    private async Task LoadLocalAsync(Image target,string asset,int maxSide,int revision)
    {
        if(_disposed||revision!=_revision)return;
        try
        {
            string path=System.IO.Path.Combine(AppContext.BaseDirectory,"Assets","RadioSkins",asset);
            if(!File.Exists(path))return;
            var file=await StorageFile.GetFileFromPathAsync(path);
            using var stream=await file.OpenReadAsync();
            if(stream.Size==0||stream.Size>4*1024*1024)return;
            var decoder=await BitmapDecoder.CreateAsync(stream);
            if(decoder.PixelWidth==0||decoder.PixelHeight==0||decoder.PixelWidth>4096||decoder.PixelHeight>4096)return;
            stream.Seek(0);var bitmap=new BitmapImage();
            if(decoder.PixelWidth>=decoder.PixelHeight)bitmap.DecodePixelWidth=(int)Math.Min((uint)maxSide,decoder.PixelWidth);
            else bitmap.DecodePixelHeight=(int)Math.Min((uint)maxSide,decoder.PixelHeight);
            await bitmap.SetSourceAsync(stream);
            if(!_disposed&&revision==_revision)target.Source=bitmap;
        }
        catch(Exception){/* local development builds can lack CI artwork */}
    }

    private void ClearRetro()
    {Array.Clear(_wave);_firstRms=_secondRms=0;_pcmChannels=0;_retroValid=false;}

    public void SetRetroFrame(ReadOnlySpan<float> wave,bool valid,float first,float second,int channels)
    {
        if(!valid||channels<1||wave.Length<Spectrum24.WaveCount){ClearRetro();return;}
        wave[..Spectrum24.WaveCount].CopyTo(_wave);
        _firstRms=float.IsFinite(first)?Math.Clamp(first,0,1):0;
        _secondRms=float.IsFinite(second)?Math.Clamp(second,0,1):0;
        _pcmChannels=channels;_retroValid=true;
    }

    public void Signal(ReadOnlySpan<float> levels,bool actual,float bass)
    {
        if(_disposed)return;
        if(!actual&&!_signalActive)return;
        _signalActive=actual;
        if(actual){_frame.Update(levels);_bass=float.IsFinite(bass)?Math.Clamp(bass,0,1):0;}
        else{_frame.Clear();_bass=0;ClearRetro();}
        Draw();
    }

    private float Mean(int start,int count)
    {
        float total=0;for(int i=start;i<start+count;i++)total+=_frame.Levels[i];return total/count;
    }

    private void Draw()
    {
        if(_disposed)return;
        double w=_canvas.ActualWidth,h=_canvas.ActualHeight;
        if(w<=2||h<=2)return;
        if(_skin=="NEON BARS")
        {
            double gap=Math.Clamp(w/125,2,6),side=Math.Min(18,w*.03),bw=Math.Max(0,(w-side*2-gap*23)/24),baseline=h-10,max=h*.66;
            if(_bars[0]==null)return;
            for(int i=0;i<24;i++)
            {
                double left=side+i*(bw+gap),height=max*_frame.Levels[i],peak=max*_frame.Peaks[i];
                var bar=_bars[i];bar.Width=bw;bar.Height=height;Canvas.SetLeft(bar,left);Canvas.SetTop(bar,baseline-height);
                var mark=_peaks[i];mark.Width=bw;mark.Fill=_frame.Peaks[i]>.75f?_red:_orange;mark.Visibility=peak>1.5?Visibility.Visible:Visibility.Collapsed;
                Canvas.SetLeft(mark,left);Canvas.SetTop(mark,baseline-peak);
            }
            for(int i=0;i<_segments.Length;i++)
            {
                var line=_segments[i];line.X1=side;line.X2=w-side;line.Y1=line.Y2=baseline-(i+1)*max/(_segments.Length+1);
            }
        }
        else if(_skin=="RETRO LCD"&&_bars[0]!=null)
        {
            double side=w*.045,gap=Math.Clamp(w/150,1,7),bw=Math.Max(0,(w-side*2-gap*23)/24),baseline=h*.88,max=h*.76;
            for(int i=0;i<24;i++)
            {
                double left=side+i*(bw+gap),level=max*_frame.Levels[i],peak=max*_frame.Peaks[i];
                var bar=_bars[i];bar.Width=bw;bar.Height=level;Canvas.SetLeft(bar,left);Canvas.SetTop(bar,baseline-level);
                var mark=_peaks[i];mark.Width=bw;mark.Visibility=peak>1.5?Visibility.Visible:Visibility.Collapsed;
                Canvas.SetLeft(mark,left);Canvas.SetTop(mark,baseline-peak);
            }
            for(int i=0;i<_segments.Length;i++)
            {var line=_segments[i];line.X1=side;line.X2=w-side;line.Y1=line.Y2=baseline-(i+1)*max/15;}
        }
        else if(_skin=="ANALOG RMS"&&_needles[0]!=null)
        {
            int panels=_retroValid&&_pcmChannels==1?1:2;
            for(int i=0;i<2;i++)
            {
                var visible=i<panels?Visibility.Visible:Visibility.Collapsed;
                double center=panels==1?w*.5:w*(.25+i*.5),cy=h*.78,r=Math.Min(w/(panels*2.35),h*.67);
                for(int t=0;t<7;t++)
                {
                    double a=(-150+t*20)*Math.PI/180;
                    var line=_segments[i*7+t];line.Visibility=visible;
                    line.X1=center+Math.Cos(a)*r*.85;line.Y1=cy+Math.Sin(a)*r*.85;
                    line.X2=center+Math.Cos(a)*r;line.Y2=cy+Math.Sin(a)*r;
                }
                float rms=i==0?_firstRms:_secondRms;
                // -48..0 dBFS RMS, not calibrated analog VU; no fabricated channels.
                double fraction=rms>0?Math.Clamp((20*Math.Log10(rms)+48)/48,0,1):0;
                double angle=(-150+fraction*120)*Math.PI/180;
                var needle=_needles[i];needle.Visibility=visible;
                needle.X1=center;needle.Y1=cy;needle.X2=center+Math.Cos(angle)*r*.80;needle.Y2=cy+Math.Sin(angle)*r*.80;
                var label=_meterLabels[i];label.Visibility=visible;label.FontSize=Math.Clamp(r*.15,11,26);
                label.Text=(_pcmChannels==1?"MONO":i==0?"CH 1":"CH 2")+"  RMS";
                Canvas.SetLeft(label,Math.Max(0,center-r*.45));Canvas.SetTop(label,h*.83);
            }
        }
        else if(_skin=="CRT SCOPE"&&_pulses[0]!=null)
        {
            double x0=w*.05,x1=w*.95,y0=h*.10,y1=h*.90,mid=(y0+y1)/2;
            for(int i=0;i<8;i++){var line=_segments[i];line.X1=line.X2=x0+(x1-x0)*i/7;line.Y1=y0;line.Y2=y1;}
            for(int i=0;i<6;i++){var line=_segments[i+8];line.X1=x0;line.X2=x1;line.Y1=line.Y2=y0+(y1-y0)*i/5;}
            var points=_pulses[0].Points;points.Clear();
            if(!_retroValid){points.Add(new Point(x0,mid));points.Add(new Point(x1,mid));}
            else for(int i=0;i<_wave.Length;i++)
            {float v=float.IsFinite(_wave[i])?Math.Clamp(_wave[i],-1,1):0;points.Add(new Point(x0+(x1-x0)*i/(_wave.Length-1),mid-v*(y1-y0)*.46));}
        }
        else if(_skin=="NEBULA MUSIC"&&_rings[0]!=null)
        {
            double d=Math.Min(w*.72,h*.70);
            Ring(_rings[0],d*(1+Mean(0,6)*.24),w,h,.30+Mean(0,6)*.42);
            Ring(_rings[1],d*.78*(1+Mean(6,10)*.16),w,h,.40+Mean(6,10)*.45);
            Ring(_rings[2],d*.56*(1+Mean(16,8)*.10),w,h,.55+Mean(16,8)*.40);
        }
        else if(_skin=="NEBULA PULSE"&&_pulses[0]!=null)
        {
            const int count=192;
            for(int i=0;i<4;i++)_pulses[i].Points.Clear();
            for(int i=0;i<=count;i++)
            {
                double p=i/(double)count,x=w*.025+p*w*.95,amplitude=h*.43*_frame.PulseAmplitude(p),center=h*.52;
                var top=new Point(x,center-amplitude);var bottom=new Point(x,center+amplitude);
                _pulses[0].Points.Add(top);_pulses[1].Points.Add(bottom);
                _pulses[2].Points.Add(top);_pulses[3].Points.Add(bottom);
            }
        }
        else if(_skin=="NEBULA SKULL BASS"&&_skullTransform!=null&&_rings[0]!=null)
        {
            double pulse=_bass*_bass,d=Math.Min(w,h)*(.8+pulse*.2);
            _skullTransform.ScaleX=_skullTransform.ScaleY=1+pulse*.04;_skullTransform.TranslateY=-_bass*12;
            Ring(_rings[0],d,w,h,.12+_bass*.28);Ring(_rings[1],d*(.82+pulse*.16),w,h,_bass*.24);
        }
    }

    private static void Ring(Ellipse shape,double diameter,double width,double height,double opacity)
    {
        shape.Width=shape.Height=Math.Max(0,diameter);shape.Opacity=Math.Clamp(opacity,0,1);
        Canvas.SetLeft(shape,(width-diameter)/2);Canvas.SetTop(shape,(height-diameter)/2);
    }

    public void Dispose()
    {
        _disposed=true;++_revision;_viking?.Dispose();_viking=null;
        _art.Children.Clear();_canvas.Children.Clear();_frame.Clear();ClearRetro();
    }
}
