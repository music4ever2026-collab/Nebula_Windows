using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System.Text.Json;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private MediaPlayer? _musicPlayer;
    private MusicLibrary _music = new([], [], [], []);
    private readonly MusicQueue _queue = new();
    private List<Song> _tracks = [];
    private List<Song>? _directFolderTracks;
    private string _directFolderName=string.Empty;
    private bool _musicTemporaryQueue,_musicDirectOpening,_musicPlaylistPicking;
    private int DirectFolderMode=>5+_music.Lists.Count;
    private bool ShowingDirectFolder=>_directFolderTracks!=null&&MusicMode.SelectedIndex==DirectFolderMode;
    private bool _changingMusic;
    private bool _musicActive,_musicPage,_musicLoaded,_musicLoading,_musicClosing,_musicCanSave=true,_musicCommitBusy,_musicPickerBusy;
    private CancellationTokenSource? _musicScan;
    private string MusicPath => Path.Combine(Path.GetDirectoryName(_liveCache)!, "music.json");
    private MusicList? CurrentList => MusicMode.SelectedIndex >= 5 ?
        _music.Lists.ElementAtOrDefault(MusicMode.SelectedIndex - 5) : null;

    private void InitializeMusic()
    {
        InitializeMusicSession();
        var coverLabel=_resources.GetString("MusicCoverChoose");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(MusicCoverFrame,coverLabel);
        ToolTipService.SetToolTip(MusicCoverFrame,coverLabel);
        Closed+=(_,_)=>{SaveMusicProgress(true);_musicClosing=true;_musicPage=false;_musicEqUiTimer.Stop();_musicScan?.Cancel();ClearMusicCover();ReleaseMusicPlayer();_musicCheckpointTimer.Stop();_musicOptionTimer.Stop();};
    }

    private async void OpenMusicPage()
    {
        _musicPage=true;RefreshMusicEqControls();
        if(_queue.Current is {} current)RequestMusicCover(current);
        if(_musicLoaded||_musicLoading||_musicClosing){if(_musicLoaded&&!_musicClosing&&_musicPlayer==null&&_musicEqPlayer==null&&_queue.Current!=null)PrepareMusicCurrent(false,_musicResumePosition);return;}
        await EnsureMusicLibraryAsync();
    }

    private async Task EnsureMusicLibraryAsync()
    {
        if(_musicLoaded||_musicLoading||_musicClosing)return;
        _musicLoading=true;MusicContent.IsHitTestVisible=false;
        try
        {
            if (File.Exists(MusicPath))
            {
                await using var file = File.OpenRead(MusicPath);
                if(file.Length<=0||file.Length>MusicLibrary.MaxIndexBytes)throw new InvalidDataException();
                var saved = await JsonSerializer.DeserializeAsync<MusicLibrary>(file);
                if(saved==null||!MusicLibrary.Valid(saved))
                    throw new InvalidDataException();
                _music = saved;
            }
            _musicLoaded=true;SetMusicMode(0);
            await RestoreMusicSessionAsync();
        }
        catch (Exception)
        {
            _musicLoaded=true;_musicCanSave=false;
            RestoreMusicPreferencesOnly();
            MusicMessage.Text = _resources.GetString("LiveLoadError");
            MusicActions.Visibility=MusicLibraryExpander.Visibility=Visibility.Collapsed;MusicPlaylistCreate.IsEnabled=false;
        }
        finally { _musicLoading=false;if(!_musicClosing)MusicContent.IsHitTestVisible=true; }
    }
    private void LeaveMusicPage()
    {
        if(!_musicPage)return;_musicPage=false;_musicEqUiTimer.Stop();_musicScan?.Cancel();if(!MusicMiniVisible)ClearMusicCover();
    }
    private void MusicCancelScan_Click(object sender,RoutedEventArgs e)=>_musicScan?.Cancel();

    private void SetMusicMode(int mode)
    {
        _changingMusic = true;
        MusicMode.ItemsSource = new[] { "Tracks", "Artists", "Albums", "Folders", "Favorites" }
            .Select(key => _resources.GetString("Music" + key))
            .Concat(_music.Lists.Select(p => "♫ " + p.Name))
            .Concat(_directFolderTracks==null?Array.Empty<string>():new[]{_resources.GetString("MusicFolderTemporary")+" · "+_directFolderName}).ToList();
        MusicMode.SelectedIndex = mode;
        _changingMusic = false;
        ChangeMusicGroup();
    }

    private void ChangeMusicGroup()
    {
        _changingMusic = true;
        int mode = MusicMode.SelectedIndex;
        MusicGroup.ItemsSource = new[] { _resources.GetString("AllGroups") }.Concat(
            mode is >=1 and <=3?_music.Songs.Select(t => MusicLibrary.Group(t, mode)).Where(s => s.Length > 0).Distinct().Order():Array.Empty<string>()).ToList();
        MusicGroup.SelectedIndex = 0;
        bool groupVisible=mode is >=1 and <=3;
        MusicGroup.IsEnabled=groupVisible;MusicGroup.Visibility=groupVisible?Visibility.Visible:Visibility.Collapsed;
        MusicGroupColumn.Width=groupVisible?new GridLength(1,GridUnitType.Star):new GridLength(0);
        Grid.SetColumnSpan(MusicMode,groupVisible?1:2);
        MusicRemove.Visibility = MusicDelete.Visibility = CurrentList == null ? Visibility.Collapsed : Visibility.Visible;
        UpdateMusicSelectionActions();
        _changingMusic = false;
        FilterSongs();
    }

    private void FilterSongs()
    {
        if (_changingMusic || MusicTracks == null) return;
        _tracks=ShowingDirectFolder?MusicLibrary.SearchTracks(_directFolderTracks!,MusicSearch.Text):_music.Filter(MusicSearch.Text, MusicMode.SelectedIndex,
            MusicGroup.SelectedIndex > 0 ? MusicGroup.SelectedItem as string : null, CurrentList);
        MusicTracks.ItemsSource = _tracks;
        MusicMessage.Text = _tracks.Count == 0 ? _resources.GetString(ShowingDirectFolder?"MusicFolderEmpty":"MusicHint") :
            $"{_tracks.Count} / {(ShowingDirectFolder?_directFolderTracks!.Count:_music.Songs.Count)}";
        RefreshMusicNowControls();
    }

    private void MusicMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_changingMusic && MusicTracks != null) ChangeMusicGroup();
    }
    private void MusicGroup_Changed(object sender, SelectionChangedEventArgs e) => FilterSongs();
    private void MusicSearch_Changed(object sender, TextChangedEventArgs e) => FilterSongs();

    private async Task<bool> CommitMusicAsync(MusicLibrary next,int mode)
    {
        if(_musicCommitBusy||!_musicCanSave||_musicClosing)return false;
        if(!MusicLibrary.Valid(next)){MusicMessage.Text=_resources.GetString("MusicLimit");return false;}
        _musicCommitBusy=true;MusicActions.IsHitTestVisible=false;
        string temporary=MusicPath+"."+Guid.NewGuid().ToString("N")+".tmp";bool owned=false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MusicPath)!);
            await using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;await JsonSerializer.SerializeAsync(file,next);if(file.Length>MusicLibrary.MaxIndexBytes)throw new InvalidDataException("Music index limit.");await file.FlushAsync();}
            File.Move(temporary,MusicPath,true);owned=false;
            _music=next;if(!_musicClosing){SetMusicMode(mode);RefreshMusicNowControls();}return true;
        }
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("LiveLoadError");return false;}
        finally
        {
            if(owned)try{File.Delete(temporary);}catch(Exception){}
            _musicCommitBusy=false;if(!_musicClosing){MusicActions.IsHitTestVisible=true;RefreshMusicNowControls();}
        }
    }

    private void UpdateMusicSelectionActions()
    {
        if(MusicFavoriteAction==null||MusicAddAction==null)return;
        MusicFavoriteAction.IsEnabled=MusicAddAction.IsEnabled=!ShowingDirectFolder&&_musicScan==null&&_musicCanSave;
    }

    private void SetMusicScanControls(bool busy)
    {
        MusicFolderPlay.IsEnabled=!busy&&!_musicPlaylistPicking;MusicPlaylistCreate.IsEnabled=!busy&&!_musicPlaylistPicking&&_musicCanSave;MusicCancelScan.IsEnabled=busy;MusicCancelScan.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
        foreach(var element in MusicActions.Children.OfType<Button>())element.IsEnabled=!busy;
        UpdateMusicSelectionActions();RefreshMusicNowControls();
    }

    private async void MusicFolderPlay_Click(object sender,RoutedEventArgs e)
    {
        if(!_musicLoaded||_musicLoading||_musicPickerBusy||_musicPlaylistPicking||_musicScan!=null||_musicCommitBusy||_musicClosing||!_musicPage)return;
        _musicPickerBusy=true;
        CancellationTokenSource? job=null;
        try
        {
            var picker=new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            var directory=await picker.PickSingleFolderAsync();
            if(directory==null||!_musicPage||_musicClosing)return;
            string folderPath=directory.Path,folderName=directory.Name;
            job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_musicScan=job;_musicDirectOpening=true;
            var token=job.Token;SetMusicScanControls(true);MusicMessage.Text=_resources.GetString("LiveLoading");
            var indexed=_music.Songs.ToArray();
            var result=await Task.Run(()=>MusicLibrary.DirectFolder(folderPath,indexed,token),token);
            if(token.IsCancellationRequested||!_musicPage||_musicClosing)return;
            if(result.Songs.Count==0){MusicMessage.Text=_resources.GetString("MusicFolderEmpty");return;}
            _directFolderTracks=result.Songs;
            _directFolderName=MusicLibrary.CleanTag(folderName,100);
            _changingMusic=true;MusicSearch.Text=string.Empty;_changingMusic=false;
            SetMusicMode(DirectFolderMode);
            StartMusicQueue(result.Songs,result.Songs[0],temporary:true);
            if(result.Limited)MusicMessage.Text+=" · "+_resources.GetString("MusicFolderLimit");
        }
        catch(OperationCanceledException){if(_musicPage&&!_musicClosing)MusicMessage.Text=_resources.GetString("MusicScanCancelled");}
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("LiveLoadError");}
        finally
        {
            if(job!=null){_musicScan=null;_musicDirectOpening=false;job.Dispose();}
            _musicPickerBusy=false;if(!_musicClosing)SetMusicScanControls(false);
        }
    }

    private async void MusicFolder_Click(object sender,RoutedEventArgs e)
    {
        if(!_musicLoaded||_musicPickerBusy||_musicPlaylistPicking||_musicScan!=null||_musicCommitBusy||!_musicCanSave)return;
        _musicPickerBusy=true;
        try
        {
            var picker=new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            if(await picker.PickSingleFolderAsync() is {} folder&&folder.Path.Length>0&&_musicPage&&!_musicClosing)
            {
                var roots=_music.Roots.Append(folder.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if(roots.Count>MusicLibrary.MaxRoots)MusicMessage.Text=_resources.GetString("MusicLimit");
                else await ScanMusicAsync(roots);
            }
        }
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("LiveLoadError");}
        finally{_musicPickerBusy=false;}
    }
    private async void MusicScan_Click(object sender,RoutedEventArgs e)
    {if(!_musicPickerBusy&&!_musicPlaylistPicking)await ScanMusicAsync(_music.Roots);}
    private async Task ScanMusicAsync(List<string> roots)
    {
        if(!_musicLoaded||_musicScan!=null||_musicCommitBusy||!_musicCanSave||_musicClosing||!_musicPage)return;
        var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_musicScan=job;
        var token=job.Token;MusicActions.IsHitTestVisible=true;SetMusicScanControls(true);
        var prior=_music;
        MusicMessage.Text=_resources.GetString("LiveLoading");
        try
        {
            var result=await Task.Run(async()=>
            {
                var indexed=new List<Song>();bool limited=false;
                foreach(var (path,relative) in MusicLibrary.Files(roots,token))
                {
                    token.ThrowIfCancellationRequested();
                    if(indexed.Count>=MusicLibrary.MaxTracks){limited=true;break;}
                    if(path.Length>4096||relative.Length>4096)continue;
                    var fallback=MusicLibrary.CleanTag(Path.GetFileNameWithoutExtension(path));
                    if(fallback.Length==0)fallback=MusicLibrary.CleanTag(Path.GetFileName(path));
                    try
                    {
                        var file=await StorageFile.GetFileFromPathAsync(path);
                        var tags=await file.Properties.GetMusicPropertiesAsync();
                        token.ThrowIfCancellationRequested();
                        string title=MusicLibrary.CleanTag(tags.Title);
                        indexed.Add(new Song(path,title.Length==0?fallback:title,MusicLibrary.CleanTag(tags.Artist),
                            MusicLibrary.CleanTag(tags.Album),relative,Math.Clamp((long)tags.Duration.TotalSeconds,0,31536000)));
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception){indexed.Add(new Song(path,fallback,"","",relative,0));}
                }
                var merged=MusicLibrary.MergeScannedTracks(prior,indexed,token);
                return (Songs:merged.Songs,Limited:limited||merged.Limited);
            },token);
            if(!token.IsCancellationRequested&&_musicPage&&!_musicClosing&&await CommitMusicAsync(_music with{Songs=result.Songs,Roots=roots},0)&&result.Limited)
                MusicMessage.Text+=" · "+_resources.GetString("MusicLimit");
        }
        catch(OperationCanceledException){if(_musicPage&&!_musicClosing)MusicMessage.Text=_resources.GetString("MusicScanCancelled");}
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("LiveLoadError");}
        finally
        {
            _musicScan=null;job.Dispose();
            if(!_musicClosing)
            {
                SetMusicScanControls(false);MusicActions.IsHitTestVisible=true;
            }
        }
    }

    private List<string> SelectedFiles() => MusicTracks.SelectedItems.OfType<Song>().Select(s => s.File).ToList();

    private async void MusicFavorite_Click(object sender, RoutedEventArgs e)
    {
        if(ShowingDirectFolder||_musicScan!=null)return;
        var selection = SelectedFiles();
        if (selection.Count == 0) return;
        var favorites = _music.Favorites.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (selection.All(favorites.Contains)) favorites.ExceptWith(selection);
        else favorites.UnionWith(selection);
        await CommitMusicAsync(_music with { Favorites = favorites.ToList() }, MusicMode.SelectedIndex);
    }

    private async void MusicAdd_Click(object sender, RoutedEventArgs e)
    {
        if(ShowingDirectFolder||_musicScan!=null)return;
        var selection = SelectedFiles();
        if (selection.Count == 0) return;
        var name = new TextBox { Header = _resources.GetString("ListName"), MaxLength = 100 };
        var existing = new ComboBox { ItemsSource = _music.Lists.Select(p => p.Name).ToList(),
            HorizontalAlignment = HorizontalAlignment.Stretch };
        existing.SelectionChanged += (_, _) => name.Text = existing.SelectedItem as string ?? "";
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(name);
        if (_music.Lists.Count > 0) panel.Children.Add(existing);
        var dialog = new ContentDialog
        {
            XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Content = BoundedDialogContent(panel),
            PrimaryButtonText = _resources.GetString("RadioDialogAdd"),
            CloseButtonText = _resources.GetString("RadioDialogCancel")
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || name.Text.Trim().Length == 0) return;
        var lists = _music.Lists.ToList();
        int i = lists.FindIndex(l => l.Name.Equals(name.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        if (i < 0) { i = lists.Count; lists.Add(new MusicList(name.Text.Trim(), [])); }
        lists[i] = lists[i] with { Files = lists[i].Files.Union(selection, StringComparer.OrdinalIgnoreCase).ToList() };
        await CommitMusicAsync(_music with { Lists = lists }, i + 5);
    }

    private async void MusicRemove_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentList is not { } current) return;
        var lists = _music.Lists.ToList();
        lists[lists.IndexOf(current)] = current with { Files = current.Files.Except(SelectedFiles()).ToList() };
        await CommitMusicAsync(_music with { Lists = lists }, MusicMode.SelectedIndex);
    }

    private async void MusicDelete_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentList is not { } current) return;
        var dialog = new ContentDialog
        {
            XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Title = _resources.GetString("DeleteList"),
            Content = current.Name, PrimaryButtonText = _resources.GetString("DeleteList"),
            CloseButtonText = _resources.GetString("RadioDialogCancel")
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await CommitMusicAsync(_music with { Lists = _music.Lists.Where(l => l != current).ToList() }, 0);
    }

    private async void MusicExport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileSavePicker { SuggestedFileName = $"NEBULA_Playlists_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}" };
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeChoices.Add("JSON", new List<string> { ".json" });
            if (await picker.PickSaveFileAsync() is { } file)
            {
                await FileIO.WriteTextAsync(file, _music.Export());
                MusicMessage.Text = file.Name;
            }
        }
        catch (Exception) { MusicMessage.Text = _resources.GetString("LiveLoadError"); }
    }

    private void MusicTracks_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is Song song) StartMusic(song);
    }
    private void MusicPlay_Click(object sender, RoutedEventArgs e)
    {
        if ((MusicTracks.SelectedItems.OfType<Song>().FirstOrDefault() ?? _tracks.FirstOrDefault()) is { } song)
            StartMusic(song);
    }
    private void StartMusic(Song song)
    {
        if(_musicDirectOpening)_musicScan?.Cancel();
        StartMusicQueue(_tracks,song,ShowingDirectFolder);
    }
    private void StartMusicQueue(List<Song> tracks,Song song,bool temporary=false)
    {
        if(_musicClosing||!_musicLoaded)return;
        SaveMusicProgress(true);ReleaseMusicPlayer();_musicSessionResolved=true;_musicTemporaryQueue=temporary;
        _queue.Start(tracks,song,MusicShuffle.IsChecked==true);
        if(_queue.Current==null)return;
        _musicResumePosition=0;
        PersistMusicQueue();
        PlayCurrentSong();
    }
    private void MusicShuffle_Click(object sender,RoutedEventArgs e)
    {
        if(_musicRestoringOptions)return;
        SaveMusicProgress(true);_queue.Shuffle(MusicShuffle.IsChecked==true);PersistMusicQueue();RefreshMusicNowControls();
    }
    private void MusicPrevious_Click(object sender,RoutedEventArgs e)
    {
        if(_queue.Move(-1,MusicRepeat.SelectedIndex)){_musicResumePosition=0;PlayCurrentSong();}
    }
    private void MusicNext_Click(object sender,RoutedEventArgs e)
    {
        if(_queue.Move(1,MusicRepeat.SelectedIndex)){_musicResumePosition=0;PlayCurrentSong();}
    }
    private void StopMusic()
    {
        if(_musicDirectOpening)_musicScan?.Cancel();
        if(_musicActive||_musicPlayer!=null||_musicEqPlayer!=null)LogDiagnostic(DiagnosticModule.Music,DiagnosticCode.Stopped);
        SaveMusicProgress(true);
        _musicActive=false;ReleaseMusicPlayer();_musicEqFallback=false;ClearMusicCover();RefreshMusicNowControls();
    }
    private void PlayCurrentSong()
    {
        if(_ringingAlarm!=null)StopAlarm();
        PrepareMusicCurrent(true,_musicResumePosition);
    }
}
