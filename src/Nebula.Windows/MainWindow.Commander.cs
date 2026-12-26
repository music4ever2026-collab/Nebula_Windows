using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private sealed class CommanderPane(int index)
    {
        public int Index {get;}=index;
        public string Path="";
        public string SavedPath="";
        public CommanderListing? Listing;
        public bool Loaded,Descending;
        public CancellationTokenSource? Load;
        public readonly ListView Files=new(){SelectionMode=ListViewSelectionMode.Multiple};
        public readonly TextBox Search=new();
        public readonly ComboBox Sort=new();
        public readonly TextBlock PathText=new(){TextWrapping=TextWrapping.Wrap};
        public readonly TextBlock Status=new(){TextWrapping=TextWrapping.Wrap};
        public readonly TextBlock Counts=new(){TextWrapping=TextWrapping.Wrap};
        public readonly Button Header=new(){HorizontalAlignment=HorizontalAlignment.Stretch};
        public readonly Button Up=new(),Refresh=new(),Folder=new(),Drive=new(),Direction=new(),SelectAll=new(),ClearSelection=new();
        public readonly Border Frame=new(){BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(8)};
    }
    private CommanderPane[] _commander=[];
    private readonly DeferredSetup _commanderSetup=new();
    private int _commanderActive;
    private long _commanderSession;
    private bool _commanderPage,_commanderClosing,_commanderSelectionChanging,_commanderDialog,_commanderCanSave=true,_commanderPaneWasOpen;
    private string CommanderPath=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"commander.json");
    private void InitializeCommander()
    {
        // Scope accelerators and close handling even when the panes have not been built.
        foreach(var b in new[]{CommanderOpenAction,CommanderInfoAction,CommanderHelpAction,CommanderExitAction,CommanderRenameAction,CommanderCopyAction,CommanderMoveAction,CommanderNewFolderAction,CommanderRecycleAction,CommanderPackAction,CommanderUnpackAction})
            foreach(var key in b.KeyboardAccelerators)key.ScopeOwner=CommanderContent;
        AppWindow.Closing+=(_,e)=>{if(_commanderOperationCancel!=null){e.Cancel=true;_commanderOperationCancel.Cancel();}};
        Closed+=(_,_)=>{_commanderClosing=true;_commanderPage=false;_commanderOperationCancel?.Cancel();foreach(var p in _commander)p.Load?.Cancel();};
    }
    private void BuildCommanderOnDemand()
    {
        CommanderLeftHost.Children.Clear();CommanderRightHost.Children.Clear();
        _commander=[new(0),new(1)];_commanderActive=0;
        string fallback=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if(!Path.IsPathFullyQualified(fallback))fallback=Path.GetPathRoot(AppContext.BaseDirectory)!;
        CommanderLocations locations;
        try{locations=CommanderLibrary.Read(CommanderPath,fallback);}
        catch(Exception){_commanderCanSave=false;locations=new(fallback,fallback);}
        _commander[0].Path=_commander[0].SavedPath=locations.Left;
        _commander[1].Path=_commander[1].SavedPath=locations.Right;
        foreach(var pane in _commander)BuildCommanderPane(pane);
        CommanderLeftHost.Children.Add(_commander[0].Frame);
        CommanderRightHost.Children.Add(_commander[1].Frame);
        ActivateCommander(_commander[0]);
    }
    private void BuildCommanderPane(CommanderPane p)
    {
        var grid=new Grid{RowSpacing=6};
        p.Frame.Background=new SolidColorBrush(global::Windows.UI.Color.FromArgb(255,8,11,18));
        foreach(var height in new[]{GridLength.Auto,GridLength.Auto,GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})
            grid.RowDefinitions.Add(new RowDefinition{Height=height});
        void Add(FrameworkElement child,int row){Grid.SetRow(child,row);grid.Children.Add(child);}
        Button Label(Button b,string key)
        {
            b.Content=new TextBlock{Text=_resources.GetString(key),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};
            b.HorizontalAlignment=HorizontalAlignment.Stretch;
            return b;
        }
        Grid Buttons(params Button[] buttons)
        {
            var row=new Grid{ColumnSpacing=4};
            foreach(var b in buttons){row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});Grid.SetColumn(b,row.Children.Count);row.Children.Add(b);}
            return row;
        }
        p.Header.Click+=(_,_)=>ActivateCommander(p);
        Add(p.Header,0);
        p.PathText.Text=p.Path;p.PathText.FlowDirection=FlowDirection.LeftToRight;
        Add(p.PathText,1);
        p.Up.Click+=async(_,_)=>{if(CommanderLibrary.Parent(p.Path) is {} parent)await LoadCommanderAsync(p,parent);};
        p.Refresh.Click+=async(_,_)=>await LoadCommanderAsync(p,p.Path);
        p.Folder.Click+=async(_,_)=>await PickCommanderFolder(p);
        p.Drive.Click+=async(_,_)=>await PickCommanderDrive(p);
        Add(Buttons(Label(p.Up,"CommanderUp"),Label(p.Refresh,"CommanderRefresh"),Label(p.Folder,"CommanderFolder"),Label(p.Drive,"CommanderDrive")),2);
        var searchRow=new Grid{RowSpacing=4,ColumnSpacing=4};
        searchRow.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        searchRow.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        searchRow.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        searchRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        searchRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        p.Search.PlaceholderText=_resources.GetString("CommanderSearch");
        Grid.SetColumnSpan(p.Search,2);searchRow.Children.Add(p.Search);
        p.Sort.ItemsSource=new[]{"CommanderName","CommanderSize","CommanderDate","CommanderType"}.Select(k=>_resources.GetString(k)).ToList();
        p.Sort.SelectedIndex=0;p.Sort.HorizontalAlignment=HorizontalAlignment.Stretch;
        Grid.SetRow(p.Sort,1);searchRow.Children.Add(p.Sort);
        p.Direction.Content="↑";Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(p.Direction,_resources.GetString("CommanderOrder"));
        Grid.SetRow(p.Direction,1);Grid.SetColumn(p.Direction,1);searchRow.Children.Add(p.Direction);
        p.SelectAll.MinHeight=p.ClearSelection.MinHeight=44;
        p.SelectAll.Click+=(_,_)=>MarkCommanderVisible(p,true);
        p.ClearSelection.Click+=(_,_)=>MarkCommanderVisible(p,false);
        var markActions=Buttons(Label(p.SelectAll,"MusicPlaylistSelectAll"),Label(p.ClearSelection,"CommanderClearSelection"));
        Grid.SetRow(markActions,2);Grid.SetColumnSpan(markActions,2);searchRow.Children.Add(markActions);
        Add(searchRow,3);
        p.Search.TextChanged+=(_,_)=>{ActivateCommander(p);RenderCommander(p);};
        p.Sort.SelectionChanged+=(_,_)=>{ActivateCommander(p);RenderCommander(p);};
        p.Direction.Click+=(_,_)=>{ActivateCommander(p);p.Descending=!p.Descending;p.Direction.Content=p.Descending?"↓":"↑";RenderCommander(p);};
        p.Files.ItemTemplate=(DataTemplate)CommanderContent.Resources["CommanderEntryTemplate"];
        ConfigureMarkedList(p.Files);
        p.Files.AddHandler(UIElement.DoubleTappedEvent,new Microsoft.UI.Xaml.Input.DoubleTappedEventHandler(async(_,e)=>
        {
            // Resolve the clicked row itself, not a stale or multiple selection.
            // The multi-select checkbox area remains selection-only.
            for(var node=e.OriginalSource as DependencyObject;node!=null&&!ReferenceEquals(node,p.Files);node=VisualTreeHelper.GetParent(node))
            {
                if(node is Button or CheckBox)return;
                if(node is ListViewItem container&&container.Content is CommanderEntry clicked)
                {
                    var point=e.GetPosition(container);
                    bool selector=container.FlowDirection==FlowDirection.RightToLeft?point.X>container.ActualWidth-44:point.X<44;
                    if(selector||clicked.IsLink)return;
                    e.Handled=true;await OpenCommanderEntry(p,clicked);return;
                }
            }
        }),true);
        p.Files.SelectionChanged+=(_,e)=>
        {
            if(_commanderSelectionChanging)return;
            if(e.AddedItems.Count>0)ActivateCommander(p);
            UpdateCommanderButtons(p);
        };
        p.Files.KeyDown+=async(_,e)=>
        {
            if(e.Key==global::Windows.System.VirtualKey.Enter){e.Handled=true;await OpenCommanderEntry(p);}
        };
        Add(p.Files,4);
        var messages=new StackPanel{Spacing=3};
        messages.Children.Add(p.Counts);messages.Children.Add(p.Status);
        Add(messages,5);
        p.Frame.Child=grid;
        UpdateCommanderButtons(p);
    }
    private void MarkCommanderVisible(CommanderPane p,bool mark)
    {
        if(!_commanderPage||_commanderClosing||_commanderDialog||p.Load!=null||p.Listing==null)return;
        ActivateCommander(p);
        _commanderSelectionChanging=true;
        try
        {
            if(mark)
            {
                p.Files.SelectAll();
                foreach(var excluded in p.Files.SelectedItems.OfType<CommanderEntry>().Where(x=>!CommanderLibrary.BulkSelectable(x)).ToArray())
                    p.Files.SelectedItems.Remove(excluded);
            }
            else p.Files.SelectedItems.Clear();
        }
        finally{_commanderSelectionChanging=false;}
        UpdateCommanderButtons(p);
    }

    private void ActivateCommander(CommanderPane p)
    {
        if(_commander.Length!=2)return;
        if(_commanderActive!=p.Index)
        {
            _commanderSelectionChanging=true;
            _commander[_commanderActive].Files.SelectedItems.Clear();
            _commanderSelectionChanging=false;
            _commanderActive=p.Index;
        }
        foreach(var x in _commander)
        {
            bool active=x.Index==_commanderActive;
            x.Frame.BorderThickness=new Thickness(active?2:1);
            x.Frame.BorderBrush=new SolidColorBrush(active?global::Windows.UI.Color.FromArgb(255,0,168,255):global::Windows.UI.Color.FromArgb(255,50,82,104));
            x.Header.Content=_resources.GetString(x.Index==0?"CommanderLeft":"CommanderRight")+" · "+_resources.GetString(active?"CommanderSource":"CommanderTarget");
            UpdateCommanderButtons(x);
        }
    }
    private void OpenCommanderPage()
    {
        if(_commanderClosing)return;
        try{if(!_commanderSetup.Ensure(BuildCommanderOnDemand))return;}
        catch(Exception){_commander=[];CommanderLeftHost.Children.Clear();CommanderRightHost.Children.Clear();CommanderOperationStatus.Text=_resources.GetString("CommanderReadError");return;}
        if(!_commanderPage)
        {
            ++_commanderSession;
            _commanderPaneWasOpen=AppNavigation.IsPaneOpen;
            AppNavigation.IsPaneOpen=false;AppNavigation.IsPaneVisible=false;
            PageLayout.Padding=new Thickness(10);PageLayout.RowSpacing=6;
            PageTitle.Visibility=Visibility.Collapsed;
            CommanderBottomNav.Visibility=Visibility.Visible;
        }
        _commanderPage=true;
        foreach(var p in _commander)if(!p.Loaded&&p.Load==null)_=LoadCommanderAsync(p,p.Path,false);
    }
    private void LeaveCommanderPage()
    {
        if(!_commanderPage)return;
        _commanderPage=false;++_commanderSession;
        AppNavigation.IsPaneVisible=true;AppNavigation.IsPaneOpen=_commanderPaneWasOpen;
        ApplyStandardShellSpacing();
        PageTitle.Visibility=Visibility.Visible;
        CommanderBottomNav.Visibility=Visibility.Collapsed;
        foreach(var p in _commander)if(p.Load!=null){p.Loaded=false;p.Load.Cancel();}
    }
    private async Task LoadCommanderAsync(CommanderPane p,string path,bool activate=true)
    {
        if(!_commanderPage||_commanderClosing||p.Load!=null)return;
        if(activate)ActivateCommander(p);
        var cancel=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        p.Load=cancel;p.Loaded=false;p.Path=path;p.PathText.Text=path;p.Listing=null;
        p.Status.Text=_resources.GetString("LiveLoading");
        RenderCommander(p);
        try
        {
            var listing=await Task.Run(()=>CommanderLibrary.List(path,cancel.Token),cancel.Token);
            if(cancel.IsCancellationRequested||!_commanderPage||_commanderClosing)return;
            p.Listing=listing;p.Loaded=true;p.SavedPath=p.Path=CommanderLibrary.Absolute(path);
            p.PathText.Text=p.Path;
            p.Status.Text=listing.Limited?_resources.GetString("CommanderLimit"):"";
            if(listing.Skipped>0)p.Status.Text+=(" "+_resources.GetString("CommanderSkipped")+" "+listing.Skipped).TrimEnd();
            PersistCommander(p);
            RenderCommander(p);
        }
        catch(OperationCanceledException){}
        catch(Exception)
        {
            if(!cancel.IsCancellationRequested&&_commanderPage&&!_commanderClosing)
            {p.Status.Text=_resources.GetString("CommanderReadError");p.Loaded=true;}
        }
        finally
        {
            bool canceled=cancel.IsCancellationRequested;p.Load=null;cancel.Dispose();
            if(!_commanderClosing)
            {
                UpdateCommanderButtons(p);
                if(canceled&&_commanderPage&&!p.Loaded)_=LoadCommanderAsync(p,p.Path,false);
            }
        }
    }
    private void RenderCommander(CommanderPane p)
    {
        _commanderSelectionChanging=true;
        try
        {
            p.Files.SelectedItems.Clear();
            p.Files.ItemsSource=p.Listing is {} data?CommanderLibrary.View(data,p.Path,p.Search.Text,(CommanderSort)Math.Max(0,p.Sort.SelectedIndex),p.Descending):new List<CommanderEntry>();
        }
        finally{_commanderSelectionChanging=false;}
        UpdateCommanderButtons(p);
    }
    private void UpdateCommanderButtons(CommanderPane p)
    {
        bool ready=p.Load==null&&!_commanderDialog;
        p.Up.IsEnabled=ready&&Path.IsPathFullyQualified(p.Path)&&CommanderLibrary.Parent(p.Path)!=null;
        p.Refresh.IsEnabled=p.Folder.IsEnabled=p.Drive.IsEnabled=ready;
        p.Files.IsEnabled=ready;
        p.Header.IsEnabled=p.Search.IsEnabled=p.Sort.IsEnabled=p.Direction.IsEnabled=ready;
        var selection=p.Files.SelectedItems.OfType<CommanderEntry>().ToList();
        p.SelectAll.IsEnabled=ready&&p.Listing!=null&&p.Files.Items.OfType<CommanderEntry>().Any(CommanderLibrary.BulkSelectable);
        p.ClearSelection.IsEnabled=ready&&selection.Count>0;
        bool single=ready&&selection.Count==1;
        if(p.Index==_commanderActive)
        {
            CommanderOpenAction.IsEnabled=single&&!selection[0].IsLink;
            CommanderInfoAction.IsEnabled=single&&!selection[0].IsParent;
            CommanderHelpAction.IsEnabled=!_commanderDialog;
            CommanderExitAction.IsEnabled=!_commanderDialog;
        }
        UpdateCommanderActions(_commander[_commanderActive],_commander[_commanderActive].Load==null&&!_commanderDialog);
        int count=p.Files.Items.Count;
        if(count>0&&p.Files.Items[0] is CommanderEntry {IsParent:true})count--;
        p.Counts.Text=$"{count} / {p.Listing?.Entries.Count??0} · {_resources.GetString("CommanderSelected")}: {selection.Count(e=>!e.IsParent)}";
    }
    private void UpdateAllCommanderButtons(){foreach(var p in _commander)UpdateCommanderButtons(p);}
    private async Task PickCommanderFolder(CommanderPane p)
    {
        if(!_commanderPage||_commanderDialog||p.Load!=null)return;
        ActivateCommander(p);_commanderDialog=true;long session=_commanderSession;UpdateAllCommanderButtons();
        try
        {
            var picker=new FolderPicker();picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            if(await picker.PickSingleFolderAsync() is {} folder&&_commanderPage&&!_commanderClosing&&session==_commanderSession)
                await LoadCommanderAsync(p,folder.Path);
        }
        catch(Exception){if(_commanderPage&&!_commanderClosing)p.Status.Text=_resources.GetString("CommanderReadError");}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
    private async Task PickCommanderDrive(CommanderPane p)
    {
        if(!_commanderPage||_commanderDialog||p.Load!=null)return;
        ActivateCommander(p);_commanderDialog=true;long session=_commanderSession;UpdateAllCommanderButtons();
        try
        {
            var drives=await Task.Run(()=>DriveInfo.GetDrives().Select(d=>d.Name).ToList());
            if(!_commanderPage||_commanderClosing||session!=_commanderSession)return;
            var choices=new ComboBox{ItemsSource=drives,SelectedIndex=drives.Count>0?0:-1,HorizontalAlignment=HorizontalAlignment.Stretch};
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("CommanderDrive"),Content=choices,
                PrimaryButtonText=_resources.GetString("CommanderOpen"),CloseButtonText=_resources.GetString("GuideClose"),IsPrimaryButtonEnabled=drives.Count>0};
            StyleRmcDialog(dialog);
            if(await dialog.ShowAsync()==ContentDialogResult.Primary&&choices.SelectedItem is string root&&_commanderPage&&!_commanderClosing&&session==_commanderSession)
                await LoadCommanderAsync(p,root);
        }
        catch(Exception){if(_commanderPage&&!_commanderClosing)p.Status.Text=_resources.GetString("CommanderReadError");}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
    private async void CommanderFolderRowOpen_Click(object sender,RoutedEventArgs args)
    {
        if(sender is not Button{Tag:CommanderEntry{CanOpenFolder:true} entry} button)return;
        for(var node=VisualTreeHelper.GetParent(button);node!=null;node=VisualTreeHelper.GetParent(node))
            if(node is ListView view)
            {
                var pane=_commander.FirstOrDefault(x=>ReferenceEquals(x.Files,view));
                if(pane!=null)await OpenCommanderEntry(pane,entry);
                return;
            }
    }
    private Task OpenCommanderEntry(CommanderPane p)
        =>p.Files.SelectedItems.Count==1&&p.Files.SelectedItems[0] is CommanderEntry entry
            ?OpenCommanderEntry(p,entry):Task.CompletedTask;
    private async Task OpenCommanderEntry(CommanderPane p,CommanderEntry entry)
    {
        if(!_commanderPage||_commanderClosing||_commanderDialog||p.Load!=null||!p.Files.Items.Contains(entry))return;
        ActivateCommander(p);
        if(entry.IsLink)return;
        if(entry.IsFolder){await LoadCommanderAsync(p,entry.FullPath);return;}
        _commanderDialog=true;long session=_commanderSession;UpdateAllCommanderButtons();
        try
        {
            if(!await Task.Run(()=>CommanderLibrary.CanOpenFile(entry)))throw new IOException();
            if(!_commanderPage||_commanderClosing||session!=_commanderSession)return;
            var file=await StorageFile.GetFileFromPathAsync(entry.FullPath);
            if(!_commanderPage||_commanderClosing||session!=_commanderSession)return;
            if(!await global::Windows.System.Launcher.LaunchFileAsync(file))p.Status.Text=_resources.GetString("CommanderOpenError");
        }
        catch(Exception){if(_commanderPage&&!_commanderClosing)p.Status.Text=_resources.GetString("CommanderOpenError");}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
    private async void CommanderOpenAction_Click(object sender,RoutedEventArgs e)
    {if(_commanderPage&&_commanderSetup.IsReady&&_commander.Length==2)await OpenCommanderEntry(_commander[_commanderActive]);}
    private async void CommanderInfoAction_Click(object sender,RoutedEventArgs e)
    {if(_commanderPage&&_commanderSetup.IsReady&&_commander.Length==2)await ShowCommanderInfo(_commander[_commanderActive]);}
    private async void CommanderHelpAction_Click(object sender,RoutedEventArgs e)
    {
        if(!_commanderPage||_commanderDialog)return;
        _commanderDialog=true;UpdateAllCommanderButtons();
        try
        {
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("CommanderHelp"),
                Content=new TextBlock{Text=_resources.GetString("CommanderHelpText"),TextWrapping=TextWrapping.Wrap},
                CloseButtonText=_resources.GetString("GuideClose")};
            await dialog.ShowAsync();
        }
        catch(Exception){}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
    private void CommanderExitAction_Click(object sender,RoutedEventArgs e)
    {
        if(_commanderPage&&!_commanderDialog)AppNavigation.SelectedItem=AppNavigation.MenuItems[0];
    }
    private void CommanderNavigate_Click(object sender,RoutedEventArgs e)
    {
        if(_commanderDialog)return;
        if(sender is FrameworkElement {Tag:string page})
            foreach(var item in AppNavigation.MenuItems.OfType<NavigationViewItem>())
                if(item.Tag as string==page){AppNavigation.SelectedItem=item;break;}
    }
    private async Task ShowCommanderInfo(CommanderPane p)
    {
        if(!_commanderPage||_commanderDialog||p.Load!=null||p.Files.SelectedItems.Count!=1||p.Files.SelectedItems[0] is not CommanderEntry entry||entry.IsParent)return;
        ActivateCommander(p);_commanderDialog=true;UpdateAllCommanderButtons();
        try
        {
            var content=new StackPanel{Spacing=6};
            content.Children.Add(new TextBlock{Text=entry.FullPath,TextWrapping=TextWrapping.Wrap,IsTextSelectionEnabled=true,FlowDirection=FlowDirection.LeftToRight});
            content.Children.Add(new TextBlock{Text=entry.Details,TextWrapping=TextWrapping.Wrap,IsTextSelectionEnabled=true});
            if(entry.IsLink)content.Children.Add(new TextBlock{Text=_resources.GetString("CommanderLink"),TextWrapping=TextWrapping.Wrap});
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("CommanderInfo"),Content=BoundedDialogContent(content),CloseButtonText=_resources.GetString("GuideClose")};
            await dialog.ShowAsync();
        }
        catch(Exception){if(_commanderPage&&!_commanderClosing)p.Status.Text=_resources.GetString("CommanderReadError");}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
    private void PersistCommander(CommanderPane p)
    {
        if(!_commanderCanSave){p.Status.Text+=" "+_resources.GetString("CommanderSettingsError");return;}
        try{CommanderLibrary.Save(CommanderPath,new(_commander[0].SavedPath,_commander[1].SavedPath));}
        catch(Exception){p.Status.Text+=" "+_resources.GetString("CommanderSettingsError");}
    }
}
