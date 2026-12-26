using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private PlaylistLibrary _library = new([], null);
    private string LibraryPath => Path.Combine(Path.GetDirectoryName(_liveCache)!, "playlists.json");
    private bool _changingList;
    private bool _canSaveLists = true;
    private Task? _libraryOpenTask;
    private Task EnsurePlaylistLibraryAsync()=>_libraryOpenTask??=OpenLibraryAsync();

    private async Task OpenLibraryAsync()
    {
        LiveMedia.ItemsSource = new[] { _resources.GetString("MediaAll"), _resources.GetString("MediaTV"), _resources.GetString("PageRadio") };
        LiveMedia.SelectedIndex = 0;
        try { _library = await PlaylistLibrary.ReadAsync(LibraryPath); }
        catch (Exception)
        {
            _canSaveLists = false;
            LibraryError.Text = _resources.GetString("LiveLoadError");
        }
        ToolTipService.SetToolTip(PlaylistDelete, _resources.GetString("DeleteList"));
        ToolTipService.SetToolTip(PlaylistRename, _resources.GetString("RenameList"));
        DisplayLibrary();
    }

    private void DisplayLibrary()
    {
        _changingList = true;
        try
        {
            RefreshPlaylistNames();
            RefreshLive.Visibility = _library.Active == null ? Visibility.Visible : Visibility.Collapsed;
            LiveQuery.Text = "";
            UpdateGroups();
        }
        finally
        {
            _changingList = false;
            PlaylistControls.IsEnabled = _canSaveLists;
        }
    }

    // Rename only refreshes visible list names; playback, selected channels,
    // favourites, group filter and LiveQuery remain untouched.
    private void RefreshPlaylistNames()
    {
        PlaylistChoice.ItemsSource = new[] { _resources.GetString("PageLive") }
            .Concat(_library.Lists.Select(p => $"{p.Name} ({p.Channels.Count})")).ToList();
        PlaylistChoice.SelectedIndex = 1 + _library.Lists.FindIndex(p => p.Id == _library.ActiveId);
        PlaylistDelete.IsEnabled = PlaylistRename.IsEnabled = _library.Active != null&&_canSaveLists;
        PlaylistExport.IsEnabled = _library.Active is {Channels.Count:>0}&&_canSaveLists;
    }

    private async void PlaylistExport_Click(object sender,RoutedEventArgs e)
    {
        if(!_canSaveLists||!PlaylistControls.IsEnabled||_liveClosing||_library.Active is not {} snapshot)return;
        PlaylistControls.IsEnabled=false;
        try
        {
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,
                Title=_resources.GetString("ExportList"),Content=new TextBlock{Text=snapshot.Name+"\n\n"+_resources.GetString("ExportListHint"),TextWrapping=TextWrapping.Wrap},
                PrimaryButtonText=_resources.GetString("ExportList"),CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close};
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||_liveClosing)return;
            var picker=new FileSavePicker{SuggestedFileName=PlaylistLibrary.ExportName(snapshot.Name)};
            picker.FileTypeChoices.Add("M3U",new List<string>{".m3u"});
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file=await picker.PickSaveFileAsync();
            if(file==null||_liveClosing)return;
            var cancel=_liveLifetime.Token;
            await Task.Run(()=>PlaylistLibrary.ExportM3u(snapshot,file.Path,cancel),cancel);
            if(!_liveClosing)LibraryError.Text=_resources.GetString("ExportListSaved");
        }
        catch(OperationCanceledException) when(_liveClosing){}
        catch(Exception){if(!_liveClosing)LibraryError.Text=_resources.GetString("ExportListError");}
        finally{if(!_liveClosing)PlaylistControls.IsEnabled=_canSaveLists;}
    }

    private async void PlaylistRename_Click(object sender,RoutedEventArgs e)
    {
        if(!_canSaveLists||!PlaylistControls.IsEnabled||_library.Active is not {} current)return;
        PlaylistControls.IsEnabled=false;
        try
        {
            var name=new TextBox{Header=_resources.GetString("ListName"),Text=current.Name,MaxLength=100};
            var panel=new StackPanel{Spacing=8};panel.Children.Add(name);panel.Children.Add(new TextBlock{Text=_resources.GetString("RenameListHint"),TextWrapping=TextWrapping.Wrap});
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,
                Title=_resources.GetString("RenameList"),Content=BoundedDialogContent(panel),PrimaryButtonText=_resources.GetString("RenameList"),
                CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close,
                IsPrimaryButtonEnabled=_library.CanRename(current.Id,name.Text)};
            name.TextChanged+=(_,_)=>dialog.IsPrimaryButtonEnabled=_library.CanRename(current.Id,name.Text);
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||_liveClosing||_library.ActiveId!=current.Id)return;
            var title=name.Text.Trim();
            if(title==current.Name)return;
            var next=_library.Rename(current.Id,title);
            await next.SaveAsync(LibraryPath);
            _library=next;
            _changingList=true;
            try{RefreshPlaylistNames();}finally{_changingList=false;}
            LibraryError.Text="";
        }
        catch(Exception){LibraryError.Text=_resources.GetString("RenameListError");}
        finally{PlaylistControls.IsEnabled=_canSaveLists;}
    }

    private List<TvEntry> _groupChannels = [];

    private void LiveMedia_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (LiveGroup == null || _changingList) return;
        StopLive();
        UpdateGroups();
    }

    private void UpdateGroups()
    {
        LiveMedia.Visibility = _library.Active == null ? Visibility.Visible : Visibility.Collapsed;
        int selection = LiveMedia.SelectedIndex;
        var labels = new Dictionary<string, string>();
        string Label(string language)
        {
            if (!labels.TryGetValue(language, out var label))
                labels[language] = label = _resources.GetString("Group" + language);
            return label;
        }
        _groupChannels = _library.Active?.Channels ?? _channels
            .Where(c => selection == 1 ? !c.Radio : selection != 2 || c.Radio)
            .Select(c => c.Radio ? c : c with { Group = Label(c.Language) }).ToList();
        var groups = _groupChannels.Select(c => c.Group)
            .Where(s => s.Length > 0).Distinct().OrderBy(s => s);
        LiveGroup.ItemsSource = new[] { _resources.GetString("AllGroups") }.Concat(groups).ToList();
        LiveGroup.SelectedIndex = 0;
        FilterLive();
    }

    private void LiveGroup_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (LiveStations != null) FilterLive();
    }

    private async Task ApplyLibraryAsync(PlaylistLibrary next)
    {
        PlaylistControls.IsEnabled = false;
        try
        {
            await next.SaveAsync(LibraryPath);
            _library = next;
            StopLive();
            LibraryError.Text = "";
            LiveStatus.Text = "";
        }
        catch (Exception) { LibraryError.Text = _resources.GetString("LiveLoadError"); }
        DisplayLibrary();
        if (_library.Active == null && _channels.Count == 0 && RefreshLive.IsEnabled && LiveContent.Visibility==Visibility.Visible)
            await LoadLiveAsync(false);
    }

    private async void PlaylistChoice_Changed(object sender, SelectionChangedEventArgs e)
    {
        var index = PlaylistChoice.SelectedIndex;
        if (_changingList || index < 0 || !PlaylistControls.IsEnabled) return;
        var id = index == 0 ? (Guid?)null : _library.Lists[index - 1].Id;
        if (_library.ActiveId != id) await ApplyLibraryAsync(_library with { ActiveId = id });
    }

    private async void PlaylistDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_library.Active is not { } current) return;
        var confirm = new ContentDialog
        {
            XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Title = _resources.GetString("DeleteList"),
            Content = current.Name, PrimaryButtonText = _resources.GetString("DeleteList"),
            CloseButtonText = _resources.GetString("RadioDialogCancel"),
            DefaultButton = ContentDialogButton.Close
        };
        if (await confirm.ShowAsync() == ContentDialogResult.Primary)
            await ApplyLibraryAsync(_library.DeleteActive());
    }

    private async void ImportPlaylist_Click(object sender, RoutedEventArgs e)
    {
        PlaylistControls.IsEnabled = false;
        LibraryError.Text = "";
        try
        {
            var name = new TextBox { Header = _resources.GetString("ListName"), MaxLength = 100 };
            var address = new TextBox { Header = _resources.GetString("PlaylistUrl"),FlowDirection=FlowDirection.LeftToRight };
            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(name);
            string? path = null;
            if (sender == ImportFile)
            {
                var picker = new FileOpenPicker();
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
                picker.FileTypeFilter.Add(".m3u");
                picker.FileTypeFilter.Add(".m3u8");
                var file = await picker.PickSingleFileAsync();
                if (file == null) return;
                name.Text = Path.GetFileNameWithoutExtension(file.Name);
                path = file.Path;
            }
            else panel.Children.Add(address);

            var dialog = new ContentDialog
            {
                XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Title = _resources.GetString("ImportList"),
                Content = BoundedDialogContent(panel), PrimaryButtonText = _resources.GetString("RadioDialogAdd"),
                CloseButtonText = _resources.GetString("RadioDialogCancel")
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            var url = address.Text.Trim();
            if (path == null && !PlaylistLibrary.IsWebAddress(url)) throw new InvalidDataException();
            var title = name.Text.Trim();
            if (title.Length == 0) title = path == null ? new Uri(url).Host : Path.GetFileName(path);
            LibraryError.Text = _resources.GetString("LiveLoading");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            string? temporary=null;
            try
            {
                if(path==null)
                {
                    temporary=LiveFeedStorage.TempFor(LibraryPath);
                    await DownloadLiveFileAsync(url,temporary,timeout.Token);
                }
                string input=path??temporary!;
                var next=await Task.Run(()=>_library.ImportFile(title,input,timeout.Token),timeout.Token);
                await ApplyLibraryAsync(next);
            }
            finally{if(temporary!=null)LiveFeedStorage.DeleteTemp(temporary);}
        }
        catch (Exception) { LibraryError.Text = _resources.GetString("ImportError"); }
        finally { PlaylistControls.IsEnabled = _canSaveLists; }
    }
}
