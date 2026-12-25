using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Windows.ApplicationModel.Resources;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Nebula.Windows;

internal sealed class TvLogoGalleryDialog
{
    private sealed record Card(string File,ToggleButton Button,Image Image);
    private readonly ResourceLoader _resources;
    private readonly TvLogoGalleryState _state;
    private readonly CancellationToken _lifetime;
    private readonly Grid _tiles=new(){ColumnSpacing=6,RowSpacing=6};
    private readonly TextBlock _count=new(){VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBlock _selected=new(){TextWrapping=TextWrapping.Wrap};
    private readonly TextBlock _empty=new(){TextWrapping=TextWrapping.Wrap,Visibility=Visibility.Collapsed};
    private readonly Button _previous=new(){Content=new FontIcon{Glyph="\uE72B"}};
    private readonly Button _next=new(){Content=new FontIcon{Glyph="\uE72A"}};
    private readonly List<Card> _cards=[];
    private readonly ContentDialog _dialog;
    private CancellationTokenSource? _cancel;
    private Task _worker=Task.CompletedTask;
    private bool _closed;

    internal TvLogoGalleryDialog(ResourceLoader resources,XamlRoot root,string name,string? manual,CancellationToken lifetime,FlowDirection direction)
    {
        _resources=resources;_state=new(manual);_lifetime=lifetime;
        var search=new TextBox{PlaceholderText=resources.GetString("TvLogoSearch"),MaxLength=128};
        var toolbar=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10,HorizontalAlignment=HorizontalAlignment.Center};
        void Label(Button button,string key)
        {
            string label=resources.GetString(key);
            AutomationProperties.SetName(button,label);ToolTipService.SetToolTip(button,label);
        }
        Label(_previous,"EbookPdfPreviousLabel");Label(_next,"EbookPdfNextLabel");
        toolbar.Children.Add(_previous);toolbar.Children.Add(_count);toolbar.Children.Add(_next);
        _empty.Text=resources.GetString("TvLogoNoMatches");
        for(int i=0;i<3;i++)_tiles.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        for(int i=0;i<3;i++)_tiles.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var scroll=new ScrollViewer{MaxHeight=318,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=_tiles};
        var panel=new StackPanel{Spacing=8};
        panel.Children.Add(search);panel.Children.Add(_selected);panel.Children.Add(toolbar);
        panel.Children.Add(_empty);panel.Children.Add(scroll);
        _dialog=new ContentDialog
        {
            XamlRoot=root,FlowDirection=direction,Title=name,Content=panel,
            PrimaryButtonText=resources.GetString("ChooseLogo"),SecondaryButtonText=resources.GetString("AutoLogo"),
            CloseButtonText=resources.GetString("RadioDialogCancel"),IsPrimaryButtonEnabled=_state.Selected!=null
        };
        search.TextChanged+=(_,_)=>{_state.Filter(search.Text);DrawPage();};
        _previous.Click+=(_,_)=>{_state.Move(-1);DrawPage();};
        _next.Click+=(_,_)=>{_state.Move(1);DrawPage();};
    }

    internal string? Selected=>_state.Selected;

    internal async Task<ContentDialogResult> ShowAsync()
    {
        try
        {
            DrawPage();
            return await _dialog.ShowAsync();
        }
        finally
        {
            _closed=true;
            CancelImages();
            ClearCards();
            // The cancellable single worker owns any remaining stream/decoder until completion.
        }
    }

    private void CancelImages()
    {
        var old=_cancel;_cancel=null;
        try{old?.Cancel();}catch(ObjectDisposedException){}
    }
    private void ClearCards()
    {
        foreach(var card in _cards)card.Image.Source=null;
        _cards.Clear();_tiles.Children.Clear();
    }
    private void UpdateSelection()
    {
        _selected.Text=_resources.GetString("TvLogoSelected")+" "+
            (_state.Selected is {} file?Path.GetFileNameWithoutExtension(file):_resources.GetString("AutoLogo"));
        _dialog.IsPrimaryButtonEnabled=_state.Selected!=null;
        foreach(var card in _cards)card.Button.IsChecked=card.File==_state.Selected;
    }

    private void DrawPage()
    {
        if(_closed||_lifetime.IsCancellationRequested)return;
        CancelImages();ClearCards();
        string[] names=_state.Visible;
        _count.Text=$"{_state.Index+1} / {_state.Pages} · {_state.Count}";
        _previous.IsEnabled=_state.Index>0;_next.IsEnabled=_state.Index+1<_state.Pages;
        _empty.Visibility=names.Length==0?Visibility.Visible:Visibility.Collapsed;
        for(int i=0;i<names.Length;i++)
        {
            string file=names[i],label=Path.GetFileNameWithoutExtension(file);
            var image=new Image{Height=48,Width=72,Stretch=Stretch.Uniform};
            var text=new TextBlock{Text=label,FontSize=12,TextWrapping=TextWrapping.Wrap,MaxLines=2,TextAlignment=TextAlignment.Center};
            var cardContent=new StackPanel{Spacing=4,HorizontalAlignment=HorizontalAlignment.Center};
            cardContent.Children.Add(image);cardContent.Children.Add(text);
            var button=new ToggleButton{Content=cardContent,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Center,
                MinHeight=96,Padding=new Thickness(4),IsChecked=file==_state.Selected};
            AutomationProperties.SetName(button,label);
            button.Click+=(_,_)=>{_state.Choose(file);UpdateSelection();};
            Grid.SetRow(button,i/3);Grid.SetColumn(button,i%3);
            _tiles.Children.Add(button);_cards.Add(new(file,button,image));
        }
        UpdateSelection();
        if(_cards.Count==0)return;
        var cancel=CancellationTokenSource.CreateLinkedTokenSource(_lifetime);_cancel=cancel;
        var previous=_worker;
        _worker=LoadPageAsync(previous,_cards.ToArray(),cancel);
    }

    private bool Current(CancellationTokenSource cancel)=>!_closed&&ReferenceEquals(_cancel,cancel)&&!cancel.IsCancellationRequested;
    private async Task LoadPageAsync(Task previous,Card[] cards,CancellationTokenSource cancel)
    {
        try
        {
            try{await previous;}catch(Exception){}
            if(!Current(cancel))return;
            cancel.CancelAfter(TimeSpan.FromSeconds(15));
            await Task.Delay(150,cancel.Token); // avoid a new network request per keystroke
            foreach(var card in cards)
            {
                if(!Current(cancel))return;
                try
                {
                    if(TvLogos.ImageUri(card.File) is not {} uri)continue;
                    var bytes=await RadioLogoClient.FetchAsync(uri,cancel.Token,allowRedirects:false);
                    if(bytes==null||!Current(cancel))continue;
                    using var stream=new InMemoryRandomAccessStream();
                    using(var writer=new DataWriter(stream))
                    {
                        writer.WriteBytes(bytes);await writer.StoreAsync();writer.DetachStream();
                    }
                    stream.Seek(0);
                    var decoder=await BitmapDecoder.CreateAsync(stream);
                    if(!RadioLogoPolicy.AcceptDimensions(decoder.PixelWidth,decoder.PixelHeight)||!Current(cancel))continue;
                    stream.Seek(0);
                    var bitmap=new BitmapImage();
                    if(decoder.PixelWidth>=decoder.PixelHeight)bitmap.DecodePixelWidth=(int)Math.Min(decoder.PixelWidth,144u);
                    else bitmap.DecodePixelHeight=(int)Math.Min(decoder.PixelHeight,144u);
                    await bitmap.SetSourceAsync(stream);
                    if(Current(cancel))card.Image.Source=bitmap;
                }
                catch(Exception){/* filename remains selectable when artwork is unavailable */}
            }
        }
        catch(OperationCanceledException){}
        finally
        {
            if(ReferenceEquals(_cancel,cancel))_cancel=null;
            cancel.Dispose();
        }
    }
}
