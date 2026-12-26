using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private sealed record MovieShelfChoice(Guid? Id,bool Continuing,string Name)
    {public override string ToString()=>Name;}
    private const int MoviePageSize=24;
    private MovieLibrary? _movies;
    private Grid? _moviePanel;
    private GridView? _movieGrid;
    private TextBlock? _movieStatus;
    private ComboBox? _movieSort;
    private StackPanel? _movieShelfTabs;
    private TextBlock? _movieActiveShelf;
    private TextBox? _movieSearch;
    private StackPanel? _movieTools;
    private Button? _moviePrevious,_movieNext,_movieRenameShelf,_movieDeleteShelf;
    private TextBlock? _movieActionStatus;
    private MovieShelfChoice[] _movieChoices=[];
    private CancellationTokenSource? _movieJob,_movieCovers;
    private bool _movieInitializing,_movieRenderRunning,_movieRefreshRequested;
    private int _moviePageIndex;
    private Guid? _movieFilterShelf;
    private bool _movieFilterContinue;
    private MovieSort _movieSortMode=MovieSort.Title;
    private string _movieQuery="",_movieFeedback="";
    private string MovieRoot=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"movies");
    private string MT(string key)=>_resources.GetString(key);
    private static SolidColorBrush MovieBrush(uint rgb)=>new(new global::Windows.UI.Color{A=255,R=(byte)(rgb>>16),G=(byte)(rgb>>8),B=(byte)rgb});
    private bool MovieVisible=>_moviePanel!=null&&_videoPage&&!_videoClosing;
    private bool MovieReady=>MovieVisible&&_movieJob==null&&_movies!=null;

    private void MovieShelf_Click(object sender,RoutedEventArgs args)
    {
        if(!_videoPage||_videoClosing||_moviePanel!=null||_movieJob!=null||_videoPickerBusy)return;
        StopDivx();
        try{_movies??=new MovieLibrary(MovieRoot);}
        catch(Exception){DivxMessage.Text=MT("EbookError");return;}
        var pane=new Grid{RowSpacing=8,Padding=new Thickness(12),Background=MovieBrush(0x29190F),RequestedTheme=ElementTheme.Dark};
        pane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        pane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        pane.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        pane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _movieFeedback="";_moviePanel=pane;DivxContent.Children.Add(pane);
        DivxMediaScroll.Visibility=DivxListPane.Visibility=DivxVideoPane.Visibility=Visibility.Collapsed;
        var title=new Grid{ColumnSpacing=12};
        title.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        title.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var back=new Button{Content=MT("CockpitBack"),MinHeight=44};
        back.Click+=(_,_)=>CloseMovieShelf(true);title.Children.Add(back);
        var heading=new TextBlock{Text=MT("MovieLibraryTitle"),FontSize=26,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground=MovieBrush(0xF5D6A3),VerticalAlignment=VerticalAlignment.Center};
        Grid.SetColumn(heading,1);title.Children.Add(heading);pane.Children.Add(title);
        var filters=new StackPanel{Spacing=8};
        var shelfHeader=new StackPanel{Spacing=2};
        shelfHeader.Children.Add(new TextBlock{Text=MT("MovieShelves"),FontSize=18,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,Foreground=MovieBrush(0xF5D6A3)});
        _movieActiveShelf=new TextBlock{FontSize=15,TextWrapping=TextWrapping.Wrap,Foreground=MovieBrush(0xF5D6A3)};
        shelfHeader.Children.Add(_movieActiveShelf);filters.Children.Add(shelfHeader);
        _movieShelfTabs=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
        filters.Children.Add(new ScrollViewer{Content=_movieShelfTabs,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var tools=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};_movieTools=tools;
        Button Command(string key,Func<Task> run)
        {
            var button=new Button{Content=MT(key),MinHeight=44};button.Click+=async(_,_)=>await MovieActionAsync(run);tools.Children.Add(button);return button;
        }
        Command("MovieAddFiles",AddMoviesAsync);
        Command("MovieAddFolder",AddMovieFolderAsync);
        Command("MovieShelfNew",NewMovieShelfAsync);
        _movieRenameShelf=Command("MovieShelfRename",RenameMovieShelfAsync);
        _movieDeleteShelf=Command("MovieShelfDelete",DeleteMovieShelfAsync);
        filters.Children.Add(new ScrollViewer{Content=tools,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var choice=new Grid{ColumnSpacing=8};
        choice.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
        choice.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
        _movieSort=new ComboBox{ItemsSource=new[]{MT("MovieSortTitle"),MT("MovieSortAdded"),MT("MovieSortWatched")},
            HorizontalAlignment=HorizontalAlignment.Stretch,MinHeight=40,SelectedIndex=(int)_movieSortMode};
        _movieSearch=new TextBox{PlaceholderText=MT("MovieSearch"),MaxLength=180,Text=_movieQuery,MinHeight=40};
        choice.Children.Add(_movieSort);
        Grid.SetColumn(_movieSearch,1);choice.Children.Add(_movieSearch);filters.Children.Add(choice);
        _movieActionStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=MovieBrush(0xF5D6A3),Visibility=Visibility.Collapsed};
        filters.Children.Add(_movieActionStatus);
        var filterScroll=new ScrollViewer{Content=filters,MaxHeight=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollMode=ScrollMode.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        pane.SizeChanged+=(_,_)=>{if(pane.ActualHeight>0)filterScroll.MaxHeight=Math.Clamp(pane.ActualHeight*.45,120,280);};
        Grid.SetRow(filterScroll,1);pane.Children.Add(filterScroll);
        _movieSort.SelectionChanged+=(_,_)=>{if(_movieInitializing||_movieSort.SelectedIndex<0)return;_movieSortMode=(MovieSort)_movieSort.SelectedIndex;_moviePageIndex=0;RequestMovieRefresh();};
        _movieSearch.TextChanged+=(_,_)=>{if(_movieInitializing)return;_movieQuery=_movieSearch.Text;_moviePageIndex=0;RequestMovieRefresh();};
        _movieGrid=new GridView{SelectionMode=ListViewSelectionMode.None,IsItemClickEnabled=false,Padding=new Thickness(4),Background=MovieBrush(0x392416)};
        Grid.SetRow(_movieGrid,2);pane.Children.Add(_movieGrid);
        var bottom=new Grid{ColumnSpacing=8};
        bottom.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        bottom.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        bottom.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        _moviePrevious=new Button{Content="◀",MinHeight=44};_movieNext=new Button{Content="▶",MinHeight=44};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_moviePrevious,MT("WebSourcePrevious"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_movieNext,MT("WebSourceNext"));
        _moviePrevious.Click+=(_,_)=>{if(MovieReady&&_moviePageIndex>0){_moviePageIndex--;RequestMovieRefresh();}};
        _movieNext.Click+=(_,_)=>{if(MovieReady&&_movieNext.IsEnabled){_moviePageIndex++;RequestMovieRefresh();}};
        _movieStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Foreground=MovieBrush(0xF5D6A3)};
        bottom.Children.Add(_moviePrevious);Grid.SetColumn(_movieStatus,1);bottom.Children.Add(_movieStatus);Grid.SetColumn(_movieNext,2);bottom.Children.Add(_movieNext);
        Grid.SetRow(bottom,3);pane.Children.Add(bottom);
        RefreshMovieChoices();SetDivxFullScreen(true);RequestMovieRefresh();back.Focus(FocusState.Programmatic);
    }

    private void CloseMovieShelf(bool restore)
    {
        var pane=_moviePanel;if(pane==null)return;
        _moviePanel=null;_movieRefreshRequested=false;_movieCovers?.Cancel();_movieJob?.Cancel();
        _movieGrid?.Items.Clear();DivxContent.Children.Remove(pane);
        _movieGrid=null;_movieStatus=null;_movieActionStatus=null;_movieShelfTabs=null;_movieActiveShelf=null;_movieSort=null;_movieSearch=null;_movieTools=null;_moviePrevious=_movieNext=_movieRenameShelf=_movieDeleteShelf=null;_movieChoices=[];
        if(!_videoClosing)
        {
            DivxMediaScroll.Visibility=DivxVideoPane.Visibility=Visibility.Visible;
            if(restore&&_videoFullScreen)SetDivxFullScreen(false);
            DivxListPane.Visibility=_videoFullScreen?Visibility.Collapsed:Visibility.Visible;
        }
    }

    private void RefreshMovieChoices()
    {
        if(!MovieVisible||_movies==null||_movieShelfTabs==null)return;
        var choices=new List<MovieShelfChoice>{new(null,false,MT("MovieAll")),new(null,true,MT("MovieContinue"))};
        choices.AddRange(_movies.Shelves.Select(s=>new MovieShelfChoice(s.Id,false,s.Name)));
        _movieInitializing=true;
        try
        {
            _movieChoices=choices.ToArray();
            int index=choices.FindIndex(x=>x.Id==_movieFilterShelf&&x.Continuing==_movieFilterContinue);
            if(index<0)index=0;
            var selected=_movieChoices[index];
            _movieFilterShelf=selected.Id;_movieFilterContinue=selected.Continuing;
            var tabs=_movieShelfTabs;tabs.Children.Clear();
            foreach(var option in _movieChoices)
            {
                var tab=new ToggleButton{Content=option.Name,MinHeight=44,Padding=new Thickness(12,5,12,5)};
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(tab,option.Name);
                tab.Click+=(_,_)=>SelectMovieShelf(option);
                tabs.Children.Add(tab);
            }
            var active=tabs.Children[index];
            DispatcherQueue.TryEnqueue(()=>{if(MovieVisible&&ReferenceEquals(tabs,_movieShelfTabs))active.StartBringIntoView();});
        }
        finally{_movieInitializing=false;}
        UpdateMovieShelfButtons();
    }
    private void SelectMovieShelf(MovieShelfChoice selected)
    {
        if(!MovieReady||_movieInitializing||!_movieChoices.Contains(selected))return;
        _movieFilterShelf=selected.Id;_movieFilterContinue=selected.Continuing;
        _moviePageIndex=0;_movieFeedback=string.Empty;UpdateMovieShelfButtons();RequestMovieRefresh();
    }
    private void UpdateMovieShelfButtons()
    {
        bool named=MovieReady&&_movieFilterShelf.HasValue;
        if(_movieRenameShelf!=null)_movieRenameShelf.IsEnabled=named;
        if(_movieDeleteShelf!=null)_movieDeleteShelf.IsEnabled=named;
        if(_movieShelfTabs is {} tabs)
        {
            for(int i=0;i<Math.Min(tabs.Children.Count,_movieChoices.Length);i++)
            {
                if(tabs.Children[i] is not ToggleButton tab)continue;
                var choice=_movieChoices[i];
                bool active=choice.Id==_movieFilterShelf&&choice.Continuing==_movieFilterContinue;
                tab.Content=(active?"✓ ":"")+choice.Name;tab.IsChecked=active;tab.IsEnabled=MovieReady;
            }
        }
        if(_movieActiveShelf!=null)
        {
            var active=_movieChoices.FirstOrDefault(x=>x.Id==_movieFilterShelf&&x.Continuing==_movieFilterContinue);
            _movieActiveShelf.Text=MT("MovieActiveShelf")+": "+(active?.Name??MT("MovieAll"));
        }
        if(_movieActionStatus!=null)
        {
            _movieActionStatus.Text=_movieFeedback;
            _movieActionStatus.Visibility=string.IsNullOrEmpty(_movieFeedback)?Visibility.Collapsed:Visibility.Visible;
        }
    }

    // Only one cover decoder at a time; a new query cancels the last page.
    // 24 cards max; no persistent thumbnail cache or all-library file probes.
    private void RequestMovieRefresh()
    {
        if(!MovieVisible||_movieJob!=null)return;
        _movieRefreshRequested=true;_movieCovers?.Cancel();
        if(!_movieRenderRunning)_=RenderMoviePagesAsync();
    }
    private async Task RenderMoviePagesAsync()
    {
        if(_movieRenderRunning)return;
        _movieRenderRunning=true;
        try
        {
            while(_movieRefreshRequested&&MovieVisible&&_movies!=null&&_movieJob==null)
            {
                _movieRefreshRequested=false;
                var panel=_moviePanel;var grid=_movieGrid!;
                using var token=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_movieCovers=token;
                try
                {
                    var all=_movies.View(_movieFilterShelf,_movieFilterContinue,_movieSortMode,_movieQuery);
                    int pages=Math.Max(1,(all.Count+MoviePageSize-1)/MoviePageSize);
                    _moviePageIndex=Math.Clamp(_moviePageIndex,0,pages-1);
                    var page=all.Skip(_moviePageIndex*MoviePageSize).Take(MoviePageSize).ToArray();
                    grid.Items.Clear();
                    _moviePrevious!.IsEnabled=_moviePageIndex>0;_movieNext!.IsEnabled=_moviePageIndex+1<pages;
                    _movieStatus!.Text=(all.Count==0?MT("MovieEmpty"):$"{all.Count} · {_moviePageIndex+1} / {pages}")+(string.IsNullOrEmpty(_movieFeedback)?"":" · "+_movieFeedback);
                    var covers=new List<(MovieEntry Entry,Image Image,TextBlock Status)>();
                    foreach(var movie in page)
                    {
                        var poster=new Grid{Width=142,Height=205,Background=MovieBrush(0x191510)};
                        poster.Children.Add(new SymbolIcon{Symbol=Symbol.Video,Foreground=MovieBrush(0xCBAD7C),
                            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
                        var image=new Image{Stretch=Stretch.UniformToFill};poster.Children.Add(image);
                        var play=new Button{Content=poster,Padding=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Stretch};
                        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(play,movie.Title);
                        play.Click+=async(_,_)=>await PlayMovieTileAsync(movie.Id);
                        var caption=new TextBlock{Text=movie.Title,TextWrapping=TextWrapping.Wrap,MaxLines=2,FontSize=16,Foreground=MovieBrush(0xFFF0D0)};
                        var status=new TextBlock{Text=movie.Continuing?TimeSpan.FromMilliseconds(movie.PositionMs).ToString(@"hh\:mm\:ss"):"",FontSize=12,
                            MaxLines=2,TextWrapping=TextWrapping.Wrap,Foreground=MovieBrush(0xE2B77E)};
                        var options=new Button{Content="⋯",MinHeight=36,HorizontalAlignment=HorizontalAlignment.Stretch};
                        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(options,movie.Title);
                        var menu=new MenuFlyout();
                        void Item(string key,Func<Task> action){var item=new MenuFlyoutItem{Text=MT(key)};item.Click+=async(_,_)=>await MovieActionAsync(action);menu.Items.Add(item);}
                        Item("CommanderRenameTitle",()=>RenameMovieAsync(movie.Id));
                        Item("MovieCover",()=>ChangeMovieCoverAsync(movie.Id));
                        Item("MovieClearCover",()=>{_movies!.ClearCover(movie.Id);return Task.CompletedTask;});
                        Item("MovieAssign",()=>AssignMovieAsync(movie.Id));
                        Item("MovieRelink",()=>RelinkMovieAsync(movie.Id));
                        Item("GuideRemove",()=>RemoveMovieAsync(movie.Id));
                        options.Flyout=menu;
                        var stack=new StackPanel{Spacing=4};stack.Children.Add(play);stack.Children.Add(caption);stack.Children.Add(status);stack.Children.Add(options);
                        grid.Items.Add(new Border{Width=160,Padding=new Thickness(8),Background=MovieBrush(0x614023),
                            BorderBrush=MovieBrush(0xA36B39),BorderThickness=new Thickness(1,1,1,7),CornerRadius=new CornerRadius(4),Child=stack});
                        covers.Add((movie,image,status));
                    }
                    foreach(var cover in covers)
                    {
                        token.Token.ThrowIfCancellationRequested();
                        if(panel!=_moviePanel)break;
                        var result=await Task.Run(()=>(_movies.Resolve(cover.Entry.Id)!=null,_movies.CoverFor(cover.Entry.Id)),token.Token);
                        token.Token.ThrowIfCancellationRequested();if(panel!=_moviePanel)break;
                        if(!result.Item1)cover.Status.Text=MT("DivxMissing");
                        if(result.Item2 is string path)
                        {
                            try
                            {
                                var bitmap=await LoadMovieCoverAsync(path,token.Token);
                                if(panel==_moviePanel&&!token.IsCancellationRequested)cover.Image.Source=bitmap;
                            }
                            catch(OperationCanceledException){throw;}
                            catch(Exception){}
                        }
                    }
                }
                catch(OperationCanceledException){}
                catch(Exception){if(panel==_moviePanel&&_movieStatus!=null)_movieStatus.Text=MT("EbookError");}
                finally{if(ReferenceEquals(_movieCovers,token))_movieCovers=null;}
            }
        }
        finally{_movieRenderRunning=false;if(_movieRefreshRequested&&MovieVisible&&_movieJob==null)_=RenderMoviePagesAsync();}
    }

    private static async Task<BitmapImage> LoadMovieCoverAsync(string path,CancellationToken cancel)
    {
        var file=await StorageFile.GetFileFromPathAsync(path).AsTask(cancel);
        var info=await file.GetBasicPropertiesAsync().AsTask(cancel);
        if(info.Size==0||info.Size>8*1024*1024)throw new InvalidDataException("Cover size.");
        using var stream=await file.OpenReadAsync().AsTask(cancel);
        if(stream.Size==0||stream.Size>8*1024*1024)throw new InvalidDataException("Cover size.");
        var decoder=await BitmapDecoder.CreateAsync(stream).AsTask(cancel);
        if(decoder.PixelWidth==0||decoder.PixelHeight==0||decoder.PixelWidth>4096||decoder.PixelHeight>4096||
            (ulong)decoder.PixelWidth*decoder.PixelHeight>16000000)throw new InvalidDataException("Cover dimensions.");
        var image=new BitmapImage();
        if(decoder.PixelWidth>=decoder.PixelHeight)image.DecodePixelWidth=(int)Math.Min(decoder.PixelWidth,220u);
        else image.DecodePixelHeight=(int)Math.Min(decoder.PixelHeight,220u);
        stream.Seek(0);await image.SetSourceAsync(stream).AsTask(cancel);return image;
    }

    private async Task MovieActionAsync(Func<Task> action)
    {
        if(!MovieReady)return;
        using var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_movieJob=job;
        var panel=_moviePanel;
        if(_movieTools!=null)_movieTools.IsHitTestVisible=false;
        if(_movieGrid!=null)_movieGrid.IsHitTestVisible=false;
        if(_movieShelfTabs!=null)_movieShelfTabs.IsHitTestVisible=false;
        if(_movieSort!=null)_movieSort.IsEnabled=false;
        if(_movieSearch!=null)_movieSearch.IsEnabled=false;
        _movieFeedback="";
        _movieCovers?.Cancel();
        try{await action();}
        catch(OperationCanceledException){}
        catch(Exception){if(panel==_moviePanel)_movieFeedback=MT("EbookError");}
        finally
        {
            _movieJob=null;
            if(panel==_moviePanel&&MovieVisible)
            {
                if(_movieTools!=null)_movieTools.IsHitTestVisible=true;
                if(_movieGrid!=null)_movieGrid.IsHitTestVisible=true;
                if(_movieShelfTabs!=null)_movieShelfTabs.IsHitTestVisible=true;
                if(_movieSort!=null)_movieSort.IsEnabled=true;
                if(_movieSearch!=null)_movieSearch.IsEnabled=true;
                RefreshMovieChoices();RequestMovieRefresh();
            }
        }
    }
    private bool MovieActionCurrent=>MovieVisible&&_movieJob is {IsCancellationRequested:false};
    private async Task AddMoviesAsync()
    {
        var files=await BookPicker(VideoLibrary.FileExtensions.ToArray()).PickMultipleFilesAsync();
        if(!MovieActionCurrent||files.Count==0)return;
        var paths=files.Take(20000).Select(f=>f.Path).ToArray();var cancel=_movieJob!.Token;
        Guid? shelf=_movieFilterShelf;
        var result=await Task.Run(()=>_movies!.Import(paths,DateTime.UtcNow.Ticks,cancel,shelf),cancel);
        if(MovieActionCurrent)MovieImportFeedback(result,files.Count>paths.Length);
        _moviePageIndex=0;
    }
    private async Task AddMovieFolderAsync()
    {
        var picker=new FolderPicker();WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add("*");var folder=await picker.PickSingleFolderAsync();
        if(folder==null||!MovieActionCurrent)return;
        var path=folder.Path;var cancel=_movieJob!.Token;
        Guid? shelf=_movieFilterShelf;
        string? newName=null;
        if(shelf==null)
        {
            newName=await MovieNameAsync(MT("MovieFolderTarget"),folder.Name,100);
            if(newName==null||!MovieActionCurrent)return;
        }
        var result=await Task.Run(()=>
        {
            var files=VideoLibrary.Scan([path],cancel,out bool cap);
            return (_movies!.Import(files.Select(f=>f.File),DateTime.UtcNow.Ticks,cancel,shelf,newName),cap);
        },cancel);
        if(MovieActionCurrent)
        {
            if(result.Item1.ShelfId is Guid id){_movieFilterShelf=id;_movieFilterContinue=false;}
            MovieImportFeedback(result.Item1,result.cap);
        }
        _moviePageIndex=0;
    }
    private void MovieImportFeedback(MovieImportResult result,bool limited)
    {
        _movieFeedback=string.Format(MT("MovieImportResult"),result.Added,result.Existing,result.Unavailable);
        if(result.ShelfId is Guid id&&_movies!.Shelves.FirstOrDefault(x=>x.Id==id) is {} shelf)
            _movieFeedback+=" · "+shelf.Name+" ("+MT("MovieAssign")+": "+result.Assigned+")";
        if(limited||result.Limited)_movieFeedback+=" · "+MT("MovieLimit");
    }
    private ContentDialog MovieDialog(string title,object content,string confirm)
    {
        var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=title,Content=content,
            PrimaryButtonText=confirm,CloseButtonText=MT("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close};
        StyleRmcDialog(dialog);return dialog;
    }
    private async Task<string?> MovieNameAsync(string title,string current,int cap)
    {
        var input=new TextBox{Text=current,MaxLength=cap};
        var dialog=MovieDialog(title,input,MT("GuideSave"));
        // A non-destructive name form should save on Enter, not default to Cancel.
        dialog.DefaultButton=ContentDialogButton.Primary;
        dialog.IsPrimaryButtonEnabled=!string.IsNullOrWhiteSpace(input.Text);
        dialog.Opened+=(_,_)=>{input.Focus(FocusState.Programmatic);input.SelectAll();};
        input.TextChanged+=(_,_)=>dialog.IsPrimaryButtonEnabled=!string.IsNullOrWhiteSpace(input.Text);
        return await dialog.ShowAsync()==ContentDialogResult.Primary&&MovieActionCurrent?input.Text.Trim():null;
    }
    private async Task NewMovieShelfAsync()
    {
        if(await MovieNameAsync(MT("MovieShelfNew"),"",100) is string name)
        {
            try
            {
                var exists=_movies!.Shelves.FirstOrDefault(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
                var shelf=exists??_movies.CreateShelf(name);_movieFilterShelf=shelf.Id;_movieFilterContinue=false;_moviePageIndex=0;
                _movieFeedback=MT(exists==null?"MovieShelfNew":"MovieShelfExists")+" · "+shelf.Name;
            }
            catch(InvalidDataException){_movieFeedback=MT("MovieShelfNameError");}
        }
    }
    private async Task RenameMovieShelfAsync()
    {
        if(_movieFilterShelf is not Guid id)return;
        var shelf=_movies!.Shelves.FirstOrDefault(s=>s.Id==id);if(shelf==null)return;
        if(await MovieNameAsync(MT("MovieShelfRename"),shelf.Name,100) is string name)
        {
            try{_movies.RenameShelf(id,name);_movieFeedback=MT("MovieShelfRename")+" · "+name;}
            catch(InvalidDataException){_movieFeedback=MT("MovieShelfNameError");}
        }
    }
    private async Task DeleteMovieShelfAsync()
    {
        if(_movieFilterShelf is not Guid id)return;
        if(await MovieDialog(MT("MovieShelfDelete"),MT("MovieRemoveConfirm"),MT("GuideRemove")).ShowAsync()==ContentDialogResult.Primary&&MovieActionCurrent)
        {_movies!.DeleteShelf(id);_movieFilterShelf=null;_movieFilterContinue=false;_moviePageIndex=0;}
    }
    private async Task RenameMovieAsync(Guid id)
    {
        if(await MovieNameAsync(MT("CommanderRenameTitle"),_movies!.Get(id).Title,MovieLibrary.MaxTitle) is string name)_movies.Rename(id,name);
    }
    private async Task RemoveMovieAsync(Guid id)
    {
        var movie=_movies!.Get(id);
        if(await MovieDialog(MT("GuideRemove"),movie.Title+"\n"+MT("MovieRemoveConfirm"),MT("GuideRemove")).ShowAsync()==ContentDialogResult.Primary&&MovieActionCurrent)
            _movies.Remove(id);
    }
    private async Task ChangeMovieCoverAsync(Guid id)
    {
        if(await BookPicker(".jpg",".jpeg",".png").PickSingleFileAsync() is not {} file||!MovieActionCurrent)return;
        var path=file.Path;var cancel=_movieJob!.Token;
        // Verify dimensions before the core copies the explicitly chosen file.
        _=await LoadMovieCoverAsync(path,cancel);
        if(MovieActionCurrent)await Task.Run(()=>_movies!.SetCover(id,path,cancel),cancel);
    }
    private async Task RelinkMovieAsync(Guid id)
    {
        if(await BookPicker(VideoLibrary.FileExtensions.ToArray()).PickSingleFileAsync() is not {} file||!MovieActionCurrent)return;
        if(await MovieDialog(MT("MovieRelink"),MT("MovieRelinkConfirm"),MT("GuideSave")).ShowAsync()==ContentDialogResult.Primary&&MovieActionCurrent)
            _movies!.Relink(id,file.Path);
    }
    private async Task AssignMovieAsync(Guid id)
    {
        var movie=_movies!.Get(id);var options=new StackPanel{Spacing=4};
        var checks=new List<(Guid Id,CheckBox Check)>();
        foreach(var shelf in _movies.Shelves)
        {var box=new CheckBox{Content=shelf.Name,IsChecked=movie.ShelfIds.Contains(shelf.Id)};options.Children.Add(box);checks.Add((shelf.Id,box));}
        if(checks.Count==0)return;
        var scroll=new ScrollViewer{Content=options,MaxHeight=Math.Min(350,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight))};
        if(await MovieDialog(MT("MovieAssign"),scroll,MT("GuideSave")).ShowAsync()==ContentDialogResult.Primary&&MovieActionCurrent)
            _movies.Assign(id,checks.Where(c=>c.Check.IsChecked==true).Select(c=>c.Id));
    }
    private async Task PlayMovieTileAsync(Guid id)
    {
        if(!MovieReady)return;
        try
        {
            var movie=_movies!.Resolve(id);
            if(movie==null){_movieStatus!.Text=MT("DivxMissing");return;}
            var queue=_movies.View(_movieFilterShelf,_movieFilterContinue,_movieSortMode,_movieQuery).Select(m=>m.Media).ToList();
            int index=queue.FindIndex(m=>StringComparer.OrdinalIgnoreCase.Equals(m.File,movie.File));
            CloseMovieShelf(true);_videoQueue=queue;_videoIndex=index;
            await PlayDivxAsync(movie,true);
        }
        catch(Exception){if(MovieVisible&&_movieStatus!=null)_movieStatus.Text=MT("EbookError");}
    }
    private void WatchMovie(LocalVideo video,long position,long duration,bool force)
    {
        if(!_moviePlayback||_movies==null||duration<=0)return;
        try{_movies.Watch(video,position,duration,DateTime.UtcNow.Ticks,force);}
        catch(Exception){if(!_videoClosing)DivxStatus.Text=MT("EbookError");}
    }
}
