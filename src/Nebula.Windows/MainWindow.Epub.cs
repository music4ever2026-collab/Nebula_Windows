using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private static async Task<BitmapImage> EpubBitmapAsync(EpubImage image)
    {
        using var stream=new InMemoryRandomAccessStream();
        using(var writer=new DataWriter(stream)){writer.WriteBytes(image.Bytes);await writer.StoreAsync();writer.DetachStream();}
        stream.Seek(0);
        var decoder=await BitmapDecoder.CreateAsync(stream);
        if(decoder.PixelWidth==0||decoder.PixelHeight==0||decoder.PixelWidth>4096||decoder.PixelHeight>4096)
            throw new InvalidDataException("EPUB image dimensions.");
        stream.Seek(0);
        var bitmap=new BitmapImage{DecodePixelWidth=(int)Math.Min(decoder.PixelWidth,900u)};
        await bitmap.SetSourceAsync(stream);return bitmap;
    }
    private async Task TryEpubMetadataAsync(ShelfBook book,CancellationToken cancel)
    {
        if(_books==null)return;
        try
        {
            string path=_books.PathFor(book.Id);
            var package=await Task.Run(()=>EpubReader.Inspect(path,cancel),cancel);
            EpubImage? cover=null;
            if(book.EmbeddedCoverId==null&&package.Cover!=null)
            {
                try
                {
                    cover=await Task.Run(()=>EpubReader.Cover(path,package,cancel),cancel);
                    if(cover!=null)_=await EpubBitmapAsync(cover);
                }
                catch(OperationCanceledException){throw;}
                catch(Exception){cover=null;}
            }
            cancel.ThrowIfCancellationRequested();
            await Task.Run(()=>_books.ApplyEpubMetadata(book.Id,package.Title,cover,cancel),cancel);
        }
        catch(OperationCanceledException){throw;}
        catch(Exception){/* The book remains on the shelf; opening reports unsupported content. */}
    }
    private async Task OpenEpubAsync(ShelfBook book)
    {
        if(_books==null)return;
        long generation=++_bookGeneration;_bookOpen=book.Id;_bookPdf=null;_epubPackage=null;_epubChapter=null;
        _bookBusy=true;_epubReadyBlocks.Clear();
        var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_bookJob=job;
        EbookShelfPanel.Visibility=Visibility.Collapsed;EbookReaderPanel.Visibility=Visibility.Visible;
        EbookPdfScroll.Visibility=Visibility.Collapsed;EpubScroll.Visibility=Visibility.Visible;EpubAaButton.Visibility=Visibility.Visible;
        EbookPrevButton.Content=_resources.GetString("EpubPreviousLabel");EbookNextButton.Content=_resources.GetString("EpubNextLabel");
        EbookTitle.Text=book.Title;EbookPageNumber.Text="";EpubBody.Children.Clear();EbookReaderMessage.Text=_resources.GetString("LiveLoading");
        UpdateBookControls();
        try
        {
            string path=_books.PathFor(book.Id);
            var package=await Task.Run(()=>EpubReader.Inspect(path,job.Token),job.Token);
            if(!BookCurrent(generation)||job.IsCancellationRequested)return;
            _epubPackage=package;_bookPosition=EbookLibrary.ClampPosition(book.Position,package.Chapters.Length);
            await RenderEpubAsync(path,package,_bookPosition,generation,job.Token);
        }
        catch(OperationCanceledException){}
        catch(Exception){if(BookCurrent(generation))EbookReaderMessage.Text=_resources.GetString("EpubReadError");}
        finally
        {
            _bookJob=null;job.Dispose();_bookBusy=false;
            if(!_bookClosing&&_bookPage){if(!BookCurrent(generation))RefreshBookShelf();UpdateBookControls();}
        }
    }
    private async Task ChangeEpubPageAsync(int delta)
    {
        if(_bookBusy||_books==null||_epubPackage is not {} package||_bookOpen is not Guid id)return;
        int target=EbookLibrary.ClampPosition(_bookPosition+delta,package.Chapters.Length);
        if(target==_bookPosition)return;
        long generation=_bookGeneration;
        var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_bookJob=job;_bookBusy=true;
        UpdateBookControls();EbookReaderMessage.Text=_resources.GetString("LiveLoading");
        try{await RenderEpubAsync(_books.PathFor(id),package,target,generation,job.Token);}
        catch(OperationCanceledException){}
        catch(Exception){if(BookCurrent(generation))EbookReaderMessage.Text=_resources.GetString("EpubReadError");}
        finally{_bookJob=null;job.Dispose();_bookBusy=false;if(!_bookClosing&&_bookPage){if(!BookCurrent(generation))RefreshBookShelf();UpdateBookControls();}}
    }
    private async Task RenderEpubAsync(string path,EpubPackage package,int position,long generation,CancellationToken cancel)
    {
        var chapter=await Task.Run(()=>EpubReader.Chapter(path,package,position,cancel),cancel);
        if(!BookCurrent(generation)||cancel.IsCancellationRequested)return;
        var blocks=new List<(EpubBlock,BitmapImage?)>();
        foreach(var block in chapter.Blocks)
        {
            cancel.ThrowIfCancellationRequested();
            BitmapImage? picture=null;
            if(block.Image!=null)
            {
                try{picture=await EpubBitmapAsync(block.Image);}catch(Exception){}
            }
            if(!BookCurrent(generation)||cancel.IsCancellationRequested)return;
            blocks.Add((block,picture));
        }
        if(!BookCurrent(generation)||_bookOpen is not Guid id||cancel.IsCancellationRequested)return;
        _epubChapter=chapter;_epubReadyBlocks=blocks;
        RenderEpubBlocks();EpubScroll.ChangeView(null,0,null);
        _bookPosition=position;EbookPageNumber.Text=$"{position+1} / {package.Chapters.Length}";
        EbookReaderMessage.Text=chapter.Title;
        try{_books!.SetPosition(id,position,package.Chapters.Length);}
        catch(Exception){EbookReaderMessage.Text+=" · "+_resources.GetString("EbookError");}
    }
    private void RenderEpubBlocks()
    {
        var settings=_epubSettings.Normalize();
        var bg=settings.Theme switch {"Dark"=>Color.FromArgb(255,17,20,25),"Light"=>Color.FromArgb(255,255,255,255),_=>Color.FromArgb(255,247,237,214)};
        var fg=settings.Theme=="Dark"?Color.FromArgb(255,230,232,235):Color.FromArgb(255,37,29,23);
        var foreground=new SolidColorBrush(fg);
        EpubScroll.Background=new SolidColorBrush(bg);
        var font=new FontFamily(settings.Family switch{"Sans"=>"Segoe UI","Monospace"=>"Consolas",_=>"Georgia"});
        double width=EpubScroll.ActualWidth>0?Math.Min(EpubScroll.ActualWidth,1100):700;
        double margin=Math.Clamp(width*settings.Margin/100,12,140);
        EpubBody.Padding=new Thickness(margin,20,margin,30);
        EpubBody.Children.Clear();
        foreach(var (block,picture) in _epubReadyBlocks)
        {
            if(picture!=null)
            {
                var image=new Image{Source=picture,MaxWidth=900,MaxHeight=650,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center};
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(image,block.Image?.Alt??"");
                EpubBody.Children.Add(image);continue;
            }
            double size=settings.Size*(block.Heading==1?1.45:block.Heading>0?1.2:1);
            var label=new TextBlock{Foreground=foreground,FontFamily=font,FontSize=size,LineHeight=size*settings.Spacing,TextWrapping=TextWrapping.Wrap,
                IsTextSelectionEnabled=true,FontWeight=block.Heading>0?Microsoft.UI.Text.FontWeights.SemiBold:Microsoft.UI.Text.FontWeights.Normal};
            if(block.Image!=null){label.Text=block.Image.Alt;}
            else if(block.Text.Length==1&&!block.Text[0].Bold&&!block.Text[0].Italic)label.Text=block.Text[0].Text;
            else foreach(var part in block.Text)
            {
                Inline inline=new Run{Text=part.Text};
                if(part.Italic){var italic=new Italic();italic.Inlines.Add(inline);inline=italic;}
                if(part.Bold){var bold=new Bold();bold.Inlines.Add(inline);inline=bold;}
                label.Inlines.Add(inline);
            }
            EpubBody.Children.Add(label);
        }
    }
    private async void EpubAa_Click(object sender,RoutedEventArgs e)
    {
        if(_bookBusy||_epubChapter==null||_books==null)return;
        long generation=_bookGeneration;_bookBusy=true;UpdateBookControls();
        try
        {
            var current=_epubSettings.Normalize();
            var size=new Slider{Header=_resources.GetString("EpubSize"),Minimum=14,Maximum=30,StepFrequency=1,Value=current.Size};
            var family=new ComboBox{Header=_resources.GetString("EpubFamily"),ItemsSource=new[]{"Serif","Sans","Monospace"},SelectedIndex=current.Family=="Sans"?1:current.Family=="Monospace"?2:0,HorizontalAlignment=HorizontalAlignment.Stretch};
            var spacing=new Slider{Header=_resources.GetString("EpubSpacing"),Minimum=1.2,Maximum=2.2,StepFrequency=.05,Value=current.Spacing};
            var margin=new Slider{Header=_resources.GetString("EpubMargin"),Minimum=3,Maximum=14,StepFrequency=1,Value=current.Margin};
            var theme=new ComboBox{Header=_resources.GetString("EpubTheme"),ItemsSource=new[]{_resources.GetString("EpubLight"),_resources.GetString("EpubDark"),_resources.GetString("EpubSepia")},
                SelectedIndex=current.Theme=="Light"?0:current.Theme=="Dark"?1:2,HorizontalAlignment=HorizontalAlignment.Stretch};
            var panel=new StackPanel{Spacing=8,MinWidth=230};
            panel.Children.Add(size);panel.Children.Add(family);panel.Children.Add(spacing);panel.Children.Add(margin);panel.Children.Add(theme);
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("EpubSettingsTitle"),Content=BoundedDialogContent(panel),
                PrimaryButtonText=_resources.GetString("EpubApply"),CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Primary};
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||!BookCurrent(generation))return;
            _epubSettings=new EpubSettings(size.Value,family.SelectedIndex==1?"Sans":family.SelectedIndex==2?"Monospace":"Serif",
                spacing.Value,margin.Value,theme.SelectedIndex==0?"Light":theme.SelectedIndex==1?"Dark":"Sepia").Normalize();
            _books.SaveReaderSettings(_epubSettings);RenderEpubBlocks();
        }
        catch(Exception){if(BookCurrent(generation))EbookReaderMessage.Text=_resources.GetString("EbookError");}
        finally{_bookBusy=false;if(!_bookClosing&&_bookPage)UpdateBookControls();}
    }
}
