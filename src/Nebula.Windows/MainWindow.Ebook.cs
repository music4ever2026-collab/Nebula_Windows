using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private sealed record EbookTile(ShelfBook Book,ImageSource? Cover)
    {
        public string Title=>Book.Title;
        public string Format=>Book.Format;
    }
    private EbookLibrary? _books;
    private PdfDocument? _bookPdf;
    private EpubPackage? _epubPackage;
    private EpubChapter? _epubChapter;
    private List<(EpubBlock Block,BitmapImage? Image)> _epubReadyBlocks=[];
    private EpubSettings _epubSettings=new();
    private Guid? _bookOpen;
    private int _bookPosition;
    private bool _bookPage,_bookClosing,_bookBusy;
    private long _bookGeneration;
    private CancellationTokenSource? _bookJob;
    private string BookRoot=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"ebooks");
    private void InitializeEbook()
    {
        InitializeCatalog();
        Closed+=(_,_)=>{_bookClosing=true;_bookPage=false;_catalogOpen=false;_catalogFilterTimer.Stop();_catalogEntries=[];_bookGeneration++;_bookJob?.Cancel();_bookPdf=null;_bookOpen=null;_epubPackage=null;_epubChapter=null;_epubReadyBlocks.Clear();};
    }
    private void OpenEbookPage()
    {
        _bookPage=true;
        if(_bookBusy||_catalogOpen)return;
        try{if(_books==null){_books=new EbookLibrary(BookRoot);try{_epubSettings=_books.ReaderSettings();}catch(Exception){_epubSettings=new();}}RefreshBookShelf();}
        catch(Exception){EbookMessage.Text=_resources.GetString("EbookError");}
        UpdateBookControls();
    }
    private void LeaveEbookPage()
    {
        if(!_bookPage)return;
        _bookPage=false;_bookJob?.Cancel();CloseCatalog();CloseBookReader();
    }
    private void UpdateBookControls()
    {
        if(_bookClosing||EbookShelfActions==null||EbookOpenButton==null||EbookNextButton==null)return;
        var selected=EbookShelf.SelectedItem as EbookTile;
        EbookShelfActions.IsHitTestVisible=!_bookBusy&&_books!=null;
        EbookShelf.IsHitTestVisible=!_bookBusy;
        EbookOpenButton.IsEnabled=!_bookBusy&&selected!=null;
        EbookCoverButton.IsEnabled=!_bookBusy&&selected!=null;
        EbookClearCoverButton.IsEnabled=!_bookBusy&&selected?.Book.CoverId!=null;
        EbookRemoveButton.IsEnabled=!_bookBusy&&selected!=null;
        int count=_epubPackage?.Chapters.Length??(int)(_bookPdf?.PageCount??0);
        EbookPrevButton.IsEnabled=!_bookBusy&&count>0&&_bookPosition>0;
        EbookNextButton.IsEnabled=!_bookBusy&&count>0&&_bookPosition+1<count;
        EpubAaButton.IsEnabled=!_bookBusy&&_epubChapter!=null;
    }
    private void RefreshBookShelf(Guid? select=null)
    {
        if(_books==null||_bookClosing)return;
        var tiles=new List<EbookTile>();
        foreach(var b in _books.Books)
        {
            BitmapImage? picture=null;
            try
            {
                if(_books.CoverFor(b.Id) is string path)picture=new BitmapImage{DecodePixelWidth=160,UriSource=new Uri(path)};
            }
            catch(Exception){}
            tiles.Add(new(b,picture));
        }
        EbookShelf.ItemsSource=tiles;
        EbookShelf.SelectedItem=select.HasValue?tiles.FirstOrDefault(b=>b.Book.Id==select.Value):null;
        EbookMessage.Text=tiles.Count==0?_resources.GetString("EbookEmpty"):$"{_resources.GetString("EbookCount")} {tiles.Count} / {EbookLibrary.MaxBooks}";
        UpdateBookControls();
    }
    private void EbookSelection_Changed(object sender,SelectionChangedEventArgs e)=>UpdateBookControls();
    private void EbookShelf_Click(object sender,ItemClickEventArgs e)
    {
        if(!_bookBusy&&e.ClickedItem is EbookTile tile){EbookShelf.SelectedItem=tile;UpdateBookControls();}
    }
    private FileOpenPicker BookPicker(params string[] types)
    {
        var picker=new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
        foreach(string type in types)picker.FileTypeFilter.Add(type);
        return picker;
    }
    private async void EbookImport_Click(object sender,RoutedEventArgs e)
    {
        if(_bookBusy||_books==null)return;
        _bookBusy=true;UpdateBookControls();
        var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_bookJob=job;
        bool failed=false;Guid? selected=null;
        try
        {
            var files=await BookPicker(".pdf",".epub").PickMultipleFilesAsync();
            if(!_bookPage||_bookClosing||job.IsCancellationRequested)return;
            EbookMessage.Text=_resources.GetString("LiveLoading");
            foreach(var file in files.Take(EbookLibrary.MaxBooks))
            {
                job.Token.ThrowIfCancellationRequested();
                try{var book=await Task.Run(()=>_books.Import(file.Path,job.Token),job.Token);selected=book.Id;if(book.Extension==".epub")await TryEpubMetadataAsync(book,job.Token);}
                catch(OperationCanceledException){throw;}
                catch(Exception){failed=true;}
            }
        }
        catch(OperationCanceledException){}
        catch(Exception){failed=true;}
        finally
        {
            _bookJob=null;job.Dispose();_bookBusy=false;
            if(!_bookClosing&&_bookPage)
            {
                RefreshBookShelf(selected);
                if(failed)EbookMessage.Text+=" · "+_resources.GetString("EbookError");
            }
        }
    }
    private async void EbookCover_Click(object sender,RoutedEventArgs e)
    {
        if(_bookBusy||_books==null||EbookShelf.SelectedItem is not EbookTile tile)return;
        _bookBusy=true;UpdateBookControls();
        var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_bookJob=job;
        bool failed=false;
        try
        {
            if(await BookPicker(".png",".jpg",".jpeg").PickSingleFileAsync() is not {} file||!_bookPage||_bookClosing||job.IsCancellationRequested)return;
            var props=await file.GetBasicPropertiesAsync();
            if(props.Size==0||props.Size>(ulong)EbookLibrary.MaxCoverBytes)throw new InvalidDataException("Cover limit.");
            using(var stream=await file.OpenReadAsync())
            {
                var decoder=await BitmapDecoder.CreateAsync(stream);
                if(decoder.PixelWidth==0||decoder.PixelHeight==0||decoder.PixelWidth>4096||decoder.PixelHeight>4096)
                    throw new InvalidDataException("Cover dimensions.");
            }
            if(!_bookPage||_bookClosing||job.IsCancellationRequested)return;
            await Task.Run(()=>_books.SetCover(tile.Book.Id,file.Path,job.Token),job.Token);
        }
        catch(OperationCanceledException){}
        catch(Exception){failed=true;}
        finally
        {
            _bookJob=null;job.Dispose();_bookBusy=false;
            if(!_bookClosing&&_bookPage){RefreshBookShelf(tile.Book.Id);if(failed)EbookMessage.Text+=" · "+_resources.GetString("EbookError");}
        }
    }
    private void EbookClearCover_Click(object sender,RoutedEventArgs e)
    {
        if(_bookBusy||_books==null||EbookShelf.SelectedItem is not EbookTile tile)return;
        try{_books.ClearCover(tile.Book.Id);RefreshBookShelf(tile.Book.Id);}
        catch(Exception){RefreshBookShelf(tile.Book.Id);EbookMessage.Text+=" · "+_resources.GetString("EbookError");}
    }
    private async void EbookRemove_Click(object sender,RoutedEventArgs e)
    {
        if(_bookBusy||_books==null||EbookShelf.SelectedItem is not EbookTile tile)return;
        _bookBusy=true;UpdateBookControls();
        bool failed=false;
        try
        {
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("EbookRemoveDialogTitle"),
                Content=tile.Book.Title+"\n"+_resources.GetString("EbookRemoveConfirm"),PrimaryButtonText=_resources.GetString("EbookRemoveDialogTitle"),
                CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close};
            if(await dialog.ShowAsync()==ContentDialogResult.Primary&&_bookPage&&!_bookClosing)_books.Remove(tile.Book.Id);
        }
        catch(Exception){failed=true;}
        finally{_bookBusy=false;if(!_bookClosing&&_bookPage){RefreshBookShelf();if(failed)EbookMessage.Text+=" · "+_resources.GetString("EbookError");}}
    }
    private async void EbookOpen_Click(object sender,RoutedEventArgs e)
    {
        if(_bookBusy||_books==null||EbookShelf.SelectedItem is not EbookTile tile)return;
        LogDiagnostic(DiagnosticModule.Ebook,DiagnosticCode.Opened);
        if(tile.Book.Extension==".epub"){await OpenEpubAsync(tile.Book);return;}
        long generation=++_bookGeneration;
        _bookOpen=tile.Book.Id;_bookPdf=null;_epubPackage=null;_epubChapter=null;_bookBusy=true;
        EpubScroll.Visibility=Visibility.Collapsed;EpubAaButton.Visibility=Visibility.Collapsed;EbookPdfScroll.Visibility=Visibility.Visible;
        EbookPrevButton.Content=_resources.GetString("EbookPdfPreviousLabel");EbookNextButton.Content=_resources.GetString("EbookPdfNextLabel");
        EbookShelfPanel.Visibility=Visibility.Collapsed;EbookReaderPanel.Visibility=Visibility.Visible;
        EbookTitle.Text=tile.Book.Title;EbookPageNumber.Text="";EbookPdfImage.Source=null;
        EbookReaderMessage.Text=_resources.GetString("LiveLoading");UpdateBookControls();
        try
        {
            var file=await StorageFile.GetFileFromPathAsync(_books.PathFor(tile.Book.Id));
            var pdf=await PdfDocument.LoadFromFileAsync(file);
            if(!BookCurrent(generation))return;
            if(pdf.PageCount==0||pdf.PageCount>int.MaxValue)throw new InvalidDataException("PDF page count.");
            _bookPdf=pdf;_bookPosition=EbookLibrary.ClampPosition(tile.Book.Position,(int)pdf.PageCount);
            await RenderBookPdfAsync(_bookPosition,generation);
        }
        catch(Exception){if(BookCurrent(generation)){LogDiagnostic(DiagnosticModule.Ebook,DiagnosticCode.Failed);EbookReaderMessage.Text=_resources.GetString("EbookError");}}
        finally{_bookBusy=false;if(!_bookClosing&&_bookPage){if(!BookCurrent(generation))RefreshBookShelf();UpdateBookControls();}}
    }
    private bool BookCurrent(long generation)=>_bookPage&&!_bookClosing&&_bookOpen.HasValue&&generation==_bookGeneration;
    private async Task RenderBookPdfAsync(int position,long generation)
    {
        if(_bookPdf is not {} pdf||_bookOpen is not Guid id||!BookCurrent(generation))return;
        using var page=pdf.GetPage((uint)position);
        var size=page.Size;
        if(!double.IsFinite(size.Width)||!double.IsFinite(size.Height)||size.Width<=0||size.Height<=0)throw new InvalidDataException("PDF page dimensions.");
        double scale=Math.Min(1600d/size.Width,2200d/size.Height);
        uint width=(uint)Math.Clamp(Math.Round(size.Width*scale),1,1600);
        uint height=(uint)Math.Clamp(Math.Round(size.Height*scale),1,2200);
        using var stream=new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(stream,new PdfPageRenderOptions{DestinationWidth=width,DestinationHeight=height});
        if(!BookCurrent(generation))return;
        stream.Seek(0);var bitmap=new BitmapImage();await bitmap.SetSourceAsync(stream);
        if(!BookCurrent(generation))return;
        EbookPdfImage.Source=bitmap;EbookPdfImage.Width=Math.Min(width,1000u);
        EbookPdfScroll.ChangeView(0,0,1f);
        _bookPosition=position;EbookPageNumber.Text=$"{position+1} / {pdf.PageCount}";
        EbookReaderMessage.Text="";
        try{_books!.SetPosition(id,position,(int)pdf.PageCount);}
        catch(Exception){EbookReaderMessage.Text=_resources.GetString("EbookError");}
    }
    private async Task ChangeBookPage(int delta)
    {
        if(_bookBusy||!_bookOpen.HasValue)return;
        if(_epubPackage!=null){await ChangeEpubPageAsync(delta);return;}
        if(_bookPdf==null)return;
        long generation=_bookGeneration;
        int target=EbookLibrary.ClampPosition(_bookPosition+delta,(int)_bookPdf.PageCount);
        if(target==_bookPosition)return;
        _bookBusy=true;UpdateBookControls();EbookReaderMessage.Text=_resources.GetString("LiveLoading");
        try{await RenderBookPdfAsync(target,generation);}
        catch(Exception){if(BookCurrent(generation)){LogDiagnostic(DiagnosticModule.Ebook,DiagnosticCode.Failed);EbookReaderMessage.Text=_resources.GetString("EbookError");}}
        finally{_bookBusy=false;if(!_bookClosing&&_bookPage){if(!BookCurrent(generation))RefreshBookShelf();UpdateBookControls();}}
    }
    private async void EbookPrevious_Click(object sender,RoutedEventArgs e)=>await ChangeBookPage(-1);
    private async void EbookNext_Click(object sender,RoutedEventArgs e)=>await ChangeBookPage(1);
    private void EbookBack_Click(object sender,RoutedEventArgs e)=>CloseBookReader();
    private void CloseBookReader()
    {
        _bookGeneration++;_bookJob?.Cancel();_bookOpen=null;_bookPdf=null;_epubPackage=null;_epubChapter=null;_epubReadyBlocks.Clear();EpubBody.Children.Clear();EbookPdfImage.Source=null;EbookPageNumber.Text="";
        EpubScroll.Visibility=Visibility.Collapsed;EpubAaButton.Visibility=Visibility.Collapsed;EbookPdfScroll.Visibility=Visibility.Visible;
        EbookReaderPanel.Visibility=Visibility.Collapsed;EbookShelfPanel.Visibility=Visibility.Visible;
        if(_bookPage&&!_bookClosing){RefreshBookShelf();UpdateBookControls();}
    }
}
