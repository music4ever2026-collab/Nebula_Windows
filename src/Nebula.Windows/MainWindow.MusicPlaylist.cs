using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private Func<string,Task>? _musicPickerOpenDirectory;
    private async void MusicPickerFolderOpen_Click(object sender,RoutedEventArgs args)
    {
        if(sender is Button{Tag:MusicPickerEntry{IsFolder:true} folder}&&_musicPickerOpenDirectory is {} open)
            await open(folder.FullPath);
    }

    private double MusicDialogAvailableHeight=>double.IsFinite(RootLayout.ActualHeight)&&RootLayout.ActualHeight>0?
        RootLayout.ActualHeight:600;

    private async void MusicPlaylistCreate_Click(object sender,RoutedEventArgs e)
    {
        if(!_musicLoaded||_musicLoading||_musicClosing||!_musicPage||!_musicCanSave||_musicPlaylistPicking||
            _musicPickerBusy||_musicScan!=null||_musicCommitBusy)return;
        _musicPlaylistPicking=true;SetMusicScanControls(false);MusicActions.IsHitTestVisible=false;
        try
        {
            string T(string key)=>_resources.GetString(key);
            var name=new TextBox{Header=T("ListName"),MaxLength=100,MinHeight=44};
            var status=new TextBlock{TextWrapping=TextWrapping.Wrap};
            var form=new StackPanel{Spacing=8};form.Children.Add(name);form.Children.Add(status);
            var nameDialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,
                Title=T("MusicPlaylistCreate/Content"),PrimaryButtonText=T("MusicPlaylistNext"),
                CloseButtonText=T("RadioDialogCancel"),IsPrimaryButtonEnabled=false,
                Content=new ScrollViewer{Content=form,MaxHeight=Math.Clamp(MusicDialogAvailableHeight-140,100,360),
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollMode=ScrollMode.Disabled}};
            name.TextChanged+=(_,_) =>
            {
                bool valid=MusicLibrary.CanCreatePlaylist(_music,name.Text);
                nameDialog.IsPrimaryButtonEnabled=valid;
                status.Text=valid||string.IsNullOrWhiteSpace(name.Text)?string.Empty:T("MusicPlaylistNameError");
            };
            if(await nameDialog.ShowAsync()!=ContentDialogResult.Primary||!_musicPage||_musicClosing||
                !MusicLibrary.CanCreatePlaylist(_music,name.Text))return;
            string title=name.Text.Trim();
            var chosen=await PickMusicPlaylistFilesAsync(title);
            if(chosen==null||chosen.Count==0||!_musicPage||_musicClosing)return;
            var prior=_music;
            var next=await Task.Run(()=>MusicLibrary.CreateSelectedPlaylist(prior,title,chosen,_liveLifetime.Token),_liveLifetime.Token);
            if(!_musicPage||_musicClosing||!ReferenceEquals(prior,_music))return;
            _changingMusic=true;MusicSearch.Text=string.Empty;_changingMusic=false;
            await CommitMusicAsync(next,5+next.Lists.Count-1);
        }
        catch(OperationCanceledException){}
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("MusicPlaylistCreateError");}
        finally
        {
            _musicPlaylistPicking=false;
            if(!_musicClosing){MusicActions.IsHitTestVisible=true;SetMusicScanControls(false);}
        }
    }

    private async Task<List<string>?> PickMusicPlaylistFilesAsync(string title)
    {
        string T(string key)=>_resources.GetString(key);
        Button Action(string key)=>new(){Content=T(key),MinHeight=44};
        ScrollViewer Toolbar(params Button[] buttons)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
            foreach(var button in buttons)row.Children.Add(button);
            return new ScrollViewer{Content=row,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        }
        var chooseFolder=Action("CommanderFolder");var up=Action("CommanderUp");var open=Action("CommanderOpen");
        var selectAll=Action("MusicPlaylistSelectAll");var remove=Action("GuideRemove");var clear=Action("GuideClear");
        var pathText=new TextBlock{FontSize=14,TextWrapping=TextWrapping.Wrap,FlowDirection=FlowDirection.LeftToRight,MaxLines=2};
        var search=new TextBox{PlaceholderText=T("CommanderSearch"),MinHeight=44};
        var notice=new TextBlock{TextWrapping=TextWrapping.Wrap};
        var count=new TextBlock{FontSize=16,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
        var source=new ListView{SelectionMode=ListViewSelectionMode.Multiple,IsItemClickEnabled=false,
            ItemTemplate=(DataTemplate)RootLayout.Resources["MusicPickerEntryTemplate"]};
        var pickerItemStyle=new Style(typeof(ListViewItem));
        pickerItemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
        source.ItemContainerStyle=pickerItemStyle;
        var target=new ListView{SelectionMode=ListViewSelectionMode.Multiple,DisplayMemberPath=nameof(MusicPickerEntry.FullPath)};
        ScrollViewer.SetHorizontalScrollMode(source,ScrollMode.Enabled);ScrollViewer.SetHorizontalScrollBarVisibility(source,ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollMode(target,ScrollMode.Enabled);ScrollViewer.SetHorizontalScrollBarVisibility(target,ScrollBarVisibility.Auto);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(source,T("CommanderSource"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(target,T("CommanderSelected"));
        var sourcePane=new Grid{RowSpacing=4};
        sourcePane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        sourcePane.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        sourcePane.Children.Add(new TextBlock{Text=T("CommanderSource"),FontWeight=Microsoft.UI.Text.FontWeights.SemiBold});
        Grid.SetRow(source,1);sourcePane.Children.Add(source);
        var targetPane=new Grid{RowSpacing=4};
        targetPane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        targetPane.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        targetPane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        targetPane.Children.Add(count);Grid.SetRow(target,1);targetPane.Children.Add(target);
        var targetActions=Toolbar(remove,clear);Grid.SetRow(targetActions,2);targetPane.Children.Add(targetActions);
        var body=new Grid{ColumnSpacing=8,RowSpacing=8,Height=Math.Clamp(MusicDialogAvailableHeight*.55,220,470)};
        body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
        body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(2,GridUnitType.Star)});
        body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        body.Children.Add(sourcePane);Grid.SetRow(targetPane,1);body.Children.Add(targetPane);
        body.SizeChanged+=(_,_) =>
        {
            bool wide=body.ActualWidth>=440;
            body.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            body.RowDefinitions[1].Height=wide?new GridLength(0):new GridLength(1,GridUnitType.Star);
            Grid.SetRow(targetPane,wide?0:1);Grid.SetColumn(targetPane,wide?1:0);
        };
        var content=new StackPanel{Spacing=6};
        content.Children.Add(new TextBlock{Text=T("MusicPlaylistPickHint"),TextWrapping=TextWrapping.Wrap});
        content.Children.Add(pathText);content.Children.Add(Toolbar(chooseFolder,up,open,selectAll));
        content.Children.Add(search);content.Children.Add(body);content.Children.Add(notice);
        var root=new ScrollViewer{Content=content,MaxHeight=Math.Clamp(MusicDialogAvailableHeight-150,155,650),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollMode=ScrollMode.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,FullSizeDesired=true,
            Title=title,Content=root,PrimaryButtonText=T("RadioDialogAdd"),CloseButtonText=T("RadioDialogCancel"),IsPrimaryButtonEnabled=false};

        string current=string.Empty;
        List<MusicPickerEntry> listing=[],visible=[],selected=[];
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int limit=Math.Min(MusicLibrary.MaxTracks,MusicLibrary.MaxPlaylistReferences-_music.Lists.Sum(x=>x.Files.Count));
        bool busy=false,closed=false,suppress=false;
        CancellationTokenSource? load=null;

        void Buttons()
        {
            if(closed)return;
            chooseFolder.IsEnabled=!busy;up.IsEnabled=!busy&&current.Length>0&&CommanderLibrary.Parent(current)!=null;
            open.IsEnabled=!busy&&source.SelectedItems.OfType<MusicPickerEntry>().Any(x=>x.IsFolder);
            selectAll.IsEnabled=!busy&&visible.Any(x=>!ids.Contains(x.FullPath))&&selected.Count<limit;
            clear.IsEnabled=!busy&&selected.Count>0;
            remove.IsEnabled=!busy&&target.SelectedItems.Count>0;
            dialog.IsPrimaryButtonEnabled=!busy&&selected.Count>0;
        }
        void Right()
        {
            count.Text=T("CommanderSelected")+" · "+selected.Count;
            target.ItemsSource=selected.ToArray();Buttons();
        }
        void Render()
        {
            if(closed)return;
            suppress=true;
            try
            {
                string query=search.Text.Trim();
                visible=listing.Where(x=>query.Length==0||x.Name.Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
                source.ItemsSource=visible;
                if(visible.Count>0&&visible.All(x=>ids.Contains(x.FullPath)))source.SelectAll();
                else foreach(var entry in visible.Where(x=>ids.Contains(x.FullPath)))
                    if(!source.SelectedItems.Contains(entry))source.SelectedItems.Add(entry);
            }
            finally{suppress=false;}
            Buttons();
        }
        void Add(IEnumerable<MusicPickerEntry> entries)
        {
            foreach(var entry in entries)
            {
                if(ids.Contains(entry.FullPath))continue;
                if(selected.Count>=limit){notice.Text=T("MusicLimit");break;}
                ids.Add(entry.FullPath);selected.Add(entry);
            }
        }
        void Remove(IEnumerable<MusicPickerEntry> entries)
        {
            foreach(var entry in entries)ids.Remove(entry.FullPath);
            selected.RemoveAll(x=>!ids.Contains(x.FullPath));
        }
        async Task Load(string directory)
        {
            if(busy||closed||_musicClosing)return;
            busy=true;Buttons();notice.Text=T("LiveLoading");
            var request=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);load=request;
            var token=request.Token;
            try
            {
                var result=await Task.Run(()=>MusicLibrary.BrowsePlaylistFolder(directory,token),token);
                if(closed||token.IsCancellationRequested)return;
                current=CommanderLibrary.Absolute(directory);pathText.Text=current;listing=result.Entries;
                suppress=true;search.Text=string.Empty;suppress=false;Render();
                notice.Text=result.Limited?T("CommanderLimit"):string.Empty;
            }
            catch(OperationCanceledException){}
            catch(Exception){if(!closed)notice.Text=T("CommanderReadError");}
            finally{if(ReferenceEquals(load,request))load=null;request.Dispose();busy=false;Buttons();}
        }
        source.SelectionChanged+=(_,args) =>
        {
            if(suppress||closed||busy)return;
            Remove(args.RemovedItems.OfType<MusicPickerEntry>());
            var added=args.AddedItems.OfType<MusicPickerEntry>().ToArray();Add(added);
            if(added.Any(x=>!ids.Contains(x.FullPath)))Render();
            Right();
        };
        _musicPickerOpenDirectory=Load;
        open.Click+=async(_,_)=>{if(source.SelectedItems.OfType<MusicPickerEntry>().FirstOrDefault(x=>x.IsFolder) is {} folder)await Load(folder.FullPath);};
        up.Click+=async(_,_)=>{if(current.Length>0&&CommanderLibrary.Parent(current) is {} parent)await Load(parent);};
        chooseFolder.Click+=async(_,_) =>
        {
            if(busy||closed)return;
            try
            {
                var picker=new FolderPicker();WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
                picker.FileTypeFilter.Add("*");var folder=await picker.PickSingleFolderAsync();
                if(!closed&&folder!=null)await Load(folder.Path);
            }
            catch(Exception){if(!closed)notice.Text=T("CommanderReadError");}
        };
        selectAll.Click+=(_,_)=>{Add(visible);Render();Right();};
        clear.Click+=(_,_)=>{ids.Clear();selected.Clear();Render();Right();};
        remove.Click+=(_,_)=>{Remove(target.SelectedItems.OfType<MusicPickerEntry>().ToArray());Render();Right();};
        target.SelectionChanged+=(_,_)=>Buttons();
        search.TextChanged+=(_,_)=>{if(!suppress&&!busy)Render();};
        dialog.Opened+=async(_,_) =>
        {
            var initial=_music.Roots.FirstOrDefault(x=>Path.IsPathFullyQualified(x)&&!x.StartsWith(@"\\",StringComparison.Ordinal))
                ??Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if(!string.IsNullOrWhiteSpace(initial))await Load(initial);
        };
        Right();Buttons();
        SizeChangedEventHandler resize=(_,_)=>{root.MaxHeight=Math.Clamp(MusicDialogAvailableHeight-150,155,650);body.Height=Math.Clamp(MusicDialogAvailableHeight*.55,220,470);};
        List<string>? expanded=null;
        dialog.PrimaryButtonClick+=async(_,args)=>
        {
            if(busy||closed||selected.Count==0){args.Cancel=true;return;}
            var deferral=args.GetDeferral();
            var request=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);load=request;
            var token=request.Token;
            busy=true;Buttons();source.IsEnabled=target.IsEnabled=search.IsEnabled=false;notice.Text=T("LiveLoading");
            var marked=selected.ToArray();var library=_music;
            try
            {
                expanded=await Task.Run(()=>MusicLibrary.ExpandPlaylistSelection(library,marked,token),token);
                if(closed||token.IsCancellationRequested||expanded.Count==0)
                {args.Cancel=true;expanded=null;if(!closed)notice.Text=T("MusicFolderEmpty");}
            }
            catch(OperationCanceledException){args.Cancel=true;expanded=null;}
            catch(InvalidDataException){args.Cancel=true;expanded=null;if(!closed)notice.Text=T("MusicLimit");}
            catch(Exception){args.Cancel=true;expanded=null;if(!closed)notice.Text=T("CommanderReadError");}
            finally
            {
                if(ReferenceEquals(load,request))load=null;
                request.Dispose();busy=false;
                if(!closed){source.IsEnabled=target.IsEnabled=search.IsEnabled=true;Buttons();}
                deferral.Complete();
            }
        };
        dialog.CloseButtonClick+=(_,_)=>{try{load?.Cancel();}catch(ObjectDisposedException){}};
        RootLayout.SizeChanged+=resize;
        try
        {
            var result=await dialog.ShowAsync();
            return result==ContentDialogResult.Primary?expanded:null;
        }
        finally{closed=true;_musicPickerOpenDirectory=null;RootLayout.SizeChanged-=resize;try{load?.Cancel();}catch(ObjectDisposedException){}}
    }
}
