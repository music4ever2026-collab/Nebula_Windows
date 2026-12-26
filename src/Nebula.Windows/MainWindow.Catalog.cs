using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private IReadOnlyList<MobileReadBook> _catalogEntries=[];
    private bool _catalogOpen,_catalogFilterUpdating;
    private readonly DispatcherTimer _catalogFilterTimer=new(){Interval=TimeSpan.FromMilliseconds(180)};
    private void InitializeCatalog()=>_catalogFilterTimer.Tick+=(_,_)=>{_catalogFilterTimer.Stop();FilterCatalog();};
    private void SetCatalogControls()
    {
        if(_bookClosing||CatalogFilters==null||CatalogAddButton==null)return;
        CatalogFilters.IsHitTestVisible=!_bookBusy;
        CatalogBooks.IsHitTestVisible=!_bookBusy;
        CatalogRefreshButton.IsEnabled=!_bookBusy;
        CatalogAddButton.IsEnabled=!_bookBusy&&CatalogBooks.SelectedItem is MobileReadBook;
    }
    private async void CatalogOpen_Click(object sender,RoutedEventArgs e)
    {
        if(_bookBusy||_books==null||_catalogOpen)return;
        _catalogOpen=true;EbookShelfPanel.Visibility=Visibility.Collapsed;EbookReaderPanel.Visibility=Visibility.Collapsed;
        EbookCatalogPanel.Visibility=Visibility.Visible;
        _catalogFilterUpdating=true;
        CatalogOrder.ItemsSource=new[]{"A–Z","Z–A",_resources.GetString("CatalogSortAuthor"),_resources.GetString("CatalogSortGenre")};
        CatalogOrder.SelectedIndex=0;
        CatalogSearch.Text="";
        _catalogFilterUpdating=false;
        await LoadCatalogAsync();
    }
    private async void CatalogRefresh_Click(object sender,RoutedEventArgs e)=>await LoadCatalogAsync();
    private async Task LoadCatalogAsync()
    {
        if(_bookBusy||!_catalogOpen||_bookClosing)return;
        _bookBusy=true;SetCatalogControls();
        var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_bookJob=job;
        bool failed=false;
        CatalogStatus.Text=_resources.GetString("LiveLoading");
        try
        {
            var entries=await MobileReadCatalog.LoadAsync(job.Token);
            if(!_catalogOpen||!_bookPage||_bookClosing||job.IsCancellationRequested)return;
            _catalogEntries=entries;
            _catalogFilterUpdating=true;
            CatalogGenre.ItemsSource=new[]{_resources.GetString("CatalogAllGenres")}.Concat(entries.Select(b=>b.Genre).Where(g=>g.Length>0).Distinct().OrderBy(g=>g,StringComparer.CurrentCultureIgnoreCase)).ToArray();
            CatalogGenre.SelectedIndex=0;_catalogFilterUpdating=false;
            FilterCatalog();
        }
        catch(OperationCanceledException){if(!job.IsCancellationRequested)failed=true;}
        catch(Exception){failed=true;}
        finally
        {
            _bookJob=null;job.Dispose();_bookBusy=false;_catalogFilterUpdating=false;
            if(!_bookClosing&&_bookPage)
            {
                if(_catalogOpen){if(failed)CatalogStatus.Text=_resources.GetString("CatalogError");SetCatalogControls();}
                else RefreshBookShelf();
            }
        }
    }
    private void FilterCatalog()
    {
        if(!_catalogOpen||_catalogFilterUpdating||CatalogBooks==null||CatalogGenre==null||CatalogOrder==null||CatalogSearch==null)return;
        var genre=CatalogGenre.SelectedIndex>0?CatalogGenre.SelectedItem as string:null;
        var sort=CatalogOrder.SelectedIndex switch{1=>MobileReadSort.TitleDescending,2=>MobileReadSort.Author,3=>MobileReadSort.Genre,_=>MobileReadSort.TitleAscending};
        var visible=MobileReadCatalog.Filter(_catalogEntries,CatalogSearch.Text,genre,sort);
        CatalogBooks.ItemsSource=visible;CatalogBooks.SelectedItem=null;
        CatalogStatus.Text=$"{visible.Count} / {_catalogEntries.Count} EPUB";
        SetCatalogControls();
    }
    private void CatalogSearch_Changed(object sender,TextChangedEventArgs e)
    {if(_catalogOpen&&!_catalogFilterUpdating){_catalogFilterTimer.Stop();_catalogFilterTimer.Start();}}
    private void CatalogFilter_Changed(object sender,SelectionChangedEventArgs e)=>FilterCatalog();
    private void CatalogSelection_Changed(object sender,SelectionChangedEventArgs e)=>SetCatalogControls();
    private void CatalogBook_Click(object sender,ItemClickEventArgs e)
    {if(!_bookBusy&&e.ClickedItem is MobileReadBook item){CatalogBooks.SelectedItem=item;SetCatalogControls();}}
    private void CatalogBack_Click(object sender,RoutedEventArgs e)=>CloseCatalog();
    private void CloseCatalog()
    {
        if(!_catalogOpen)return;
        _catalogOpen=false;_catalogFilterTimer.Stop();_bookJob?.Cancel();_catalogEntries=[];
        EbookCatalogPanel.Visibility=Visibility.Collapsed;CatalogBooks.ItemsSource=null;
        EbookShelfPanel.Visibility=Visibility.Visible;
        if(_bookPage&&!_bookClosing){if(!_bookBusy)RefreshBookShelf();else UpdateBookControls();}
    }
    private async void CatalogAdd_Click(object sender,RoutedEventArgs e)
    {
        if(_bookBusy||_books==null||!_catalogOpen||CatalogBooks.SelectedItem is not MobileReadBook entry)return;
        _bookBusy=true;SetCatalogControls();
        var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_bookJob=job;
        string? temporary=null;bool downloaded=false,failed=false,imported=false;Guid? selected=null;
        try
        {
            CatalogStatus.Text=_resources.GetString("CatalogChecking");
            var attachment=await MobileReadCatalog.InspectAsync(entry,job.Token);
            if(!_catalogOpen||!_bookPage||_bookClosing||job.IsCancellationRequested)return;
            var panel=new StackPanel{Spacing=8};
            panel.Children.Add(new TextBlock{Text=entry.Author+" · "+entry.Genre,TextWrapping=TextWrapping.Wrap});
            panel.Children.Add(new TextBlock{Text=attachment.Name,TextWrapping=TextWrapping.Wrap,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold});
            panel.Children.Add(new TextBlock{Text=_resources.GetString("CatalogRightsNotice"),TextWrapping=TextWrapping.Wrap});
            panel.Children.Add(new HyperlinkButton{Content=_resources.GetString("CatalogOriginal"),NavigateUri=entry.Thread});
            var check=new CheckBox{Content=new TextBlock{Text=_resources.GetString("CatalogRightsConfirm"),TextWrapping=TextWrapping.Wrap}};
            panel.Children.Add(check);
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=entry.Title,Content=BoundedDialogContent(panel),
                PrimaryButtonText=_resources.GetString("CatalogDownloadLabel"),CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close,IsPrimaryButtonEnabled=false};
            check.Checked+=(_,_)=>dialog.IsPrimaryButtonEnabled=true;
            check.Unchecked+=(_,_)=>dialog.IsPrimaryButtonEnabled=false;
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||check.IsChecked!=true||!attachment.RightsNotice||
                !_catalogOpen||!_bookPage||_bookClosing||job.IsCancellationRequested)return;
            CatalogStatus.Text=_resources.GetString("CatalogDownloading");
            temporary=_books.CatalogDownloadPath();
            await MobileReadCatalog.DownloadAsync(attachment.Download,temporary,job.Token);downloaded=true;
            if(!_catalogOpen||!_bookPage||_bookClosing||job.IsCancellationRequested)return;
            var book=await Task.Run(()=>_books.Import(temporary,job.Token,entry.Title),job.Token);
            selected=book.Id;imported=true;
            // Publish the verified book independently of optional cover retrieval.
            await TryEpubMetadataAsync(book,job.Token);
            var updated=_books.Books.First(b=>b.Id==book.Id);
            if(updated.EmbeddedCoverId==null&&attachment.Cover is Uri cover&&!job.IsCancellationRequested)
            {
                try
                {
                    var image=await MobileReadCatalog.DownloadCoverAsync(cover,job.Token);
                    if(image!=null)
                    {
                        _=await EpubBitmapAsync(image);
                        job.Token.ThrowIfCancellationRequested();
                        await Task.Run(()=>_books.ApplyEpubMetadata(updated.Id,updated.Title,image,job.Token),job.Token);
                    }
                }
                catch(OperationCanceledException) when(job.IsCancellationRequested){throw;}
                catch(Exception){/* Optional cover never rolls back the imported book. */}
            }
        }
        catch(OperationCanceledException){if(!job.IsCancellationRequested)failed=true;}
        catch(Exception){failed=true;}
        finally
        {
            if(downloaded&&temporary!=null){try{_books.DeleteCatalogDownload(temporary);}catch(Exception){failed=true;}}
            _bookJob=null;job.Dispose();_bookBusy=false;
            if(!_bookClosing&&_bookPage)
            {
                if(imported)
                {
                    CloseCatalog();RefreshBookShelf(selected);
                    EbookMessage.Text+=" · "+_resources.GetString("CatalogAdded");
                    if(failed)EbookMessage.Text+=" · "+_resources.GetString("EbookError");
                }
                else if(_catalogOpen)
                {
                    if(failed)CatalogStatus.Text=_resources.GetString("CatalogError");
                    else CatalogStatus.Text=$"{_catalogEntries.Count} EPUB";
                    SetCatalogControls();
                }
                else RefreshBookShelf();
            }
        }
    }
}
