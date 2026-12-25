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
    private readonly MediaPlayer _musicPlayer = new();
    private MusicLibrary _music = new([], [], [], []);
    private readonly MusicQueue _queue = new();
    private List<Song> _tracks = [];
    private bool _changingMusic;
    private bool _musicActive;
    private string MusicPath => Path.Combine(Path.GetDirectoryName(_liveCache)!, "music.json");
    private MusicList? CurrentList => MusicMode.SelectedIndex >= 5 ?
        _music.Lists.ElementAtOrDefault(MusicMode.SelectedIndex - 5) : null;

    private async void InitializeMusic()
    {
        MusicPlayerView.SetMediaPlayer(_musicPlayer);
        MusicPlayerView.TransportControls.IsCompact = true;
        MusicRepeat.ItemsSource = new[] { _resources.GetString("RepeatOff"), _resources.GetString("RepeatAll"), _resources.GetString("RepeatOne") };
        MusicRepeat.SelectedIndex = 0;
        _musicPlayer.MediaEnded += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (_musicActive && _queue.Move(1, MusicRepeat.SelectedIndex, true)) PlayCurrentSong();
        });
        _musicPlayer.MediaFailed += (_, _) => DispatcherQueue.TryEnqueue(() =>
            MusicMessage.Text = _resources.GetString("RadioPlaybackError"));
        Closed += (_, _) => _musicPlayer.Dispose();
        MusicContent.IsHitTestVisible = false;
        try
        {
            if (File.Exists(MusicPath))
            {
                await using var file = File.OpenRead(MusicPath);
                var saved = await JsonSerializer.DeserializeAsync<MusicLibrary>(file);
                if (saved?.Songs == null || saved.Lists == null || saved.Favorites == null || saved.Roots == null)
                    throw new InvalidDataException();
                _music = saved;
            }
            SetMusicMode(0);
        }
        catch (Exception)
        {
            MusicMessage.Text = _resources.GetString("LiveLoadError");
            MusicActions.Visibility = Visibility.Collapsed;
        }
        finally { MusicContent.IsHitTestVisible = true; }
    }

    private void SetMusicMode(int mode)
    {
        _changingMusic = true;
        MusicMode.ItemsSource = new[] { "Tracks", "Artists", "Albums", "Folders", "Favorites" }
            .Select(key => _resources.GetString("Music" + key))
            .Concat(_music.Lists.Select(p => "♫ " + p.Name)).ToList();
        MusicMode.SelectedIndex = mode;
        _changingMusic = false;
        ChangeMusicGroup();
    }

    private void ChangeMusicGroup()
    {
        _changingMusic = true;
        int mode = MusicMode.SelectedIndex;
        MusicGroup.ItemsSource = new[] { _resources.GetString("AllGroups") }.Concat(
            _music.Songs.Select(t => MusicLibrary.Group(t, mode)).Where(s => s.Length > 0).Distinct().Order()).ToList();
        MusicGroup.SelectedIndex = 0;
        MusicGroup.IsEnabled = mode is >= 1 and <= 3;
        MusicRemove.Visibility = MusicDelete.Visibility = CurrentList == null ? Visibility.Collapsed : Visibility.Visible;
        _changingMusic = false;
        FilterSongs();
    }

    private void FilterSongs()
    {
        if (_changingMusic || MusicTracks == null) return;
        _tracks = _music.Filter(MusicSearch.Text, MusicMode.SelectedIndex,
            MusicGroup.SelectedIndex > 0 ? MusicGroup.SelectedItem as string : null, CurrentList);
        MusicTracks.ItemsSource = _tracks;
        MusicMessage.Text = _tracks.Count == 0 ? _resources.GetString("MusicHint") :
            $"{_tracks.Count} / {_music.Songs.Count}";
    }

    private void MusicMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_changingMusic && MusicTracks != null) ChangeMusicGroup();
    }
    private void MusicGroup_Changed(object sender, SelectionChangedEventArgs e) => FilterSongs();
    private void MusicSearch_Changed(object sender, TextChangedEventArgs e) => FilterSongs();

    private async Task CommitMusicAsync(MusicLibrary next, int mode)
    {
        MusicActions.IsHitTestVisible = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MusicPath)!);
            await using (var file = File.Create(MusicPath + ".tmp"))
                await JsonSerializer.SerializeAsync(file, next);
            File.Move(MusicPath + ".tmp", MusicPath, true);
            _music = next;
            SetMusicMode(mode);
        }
        catch (Exception) { MusicMessage.Text = _resources.GetString("LiveLoadError"); }
        finally { MusicActions.IsHitTestVisible = true; }
    }

    private async void MusicFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            if (await picker.PickSingleFolderAsync() is { } folder && folder.Path.Length > 0)
                await ScanMusicAsync(_music.Roots.Append(folder.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
        }
        catch (Exception) { MusicMessage.Text = _resources.GetString("LiveLoadError"); }
    }

    private async void MusicScan_Click(object sender, RoutedEventArgs e) => await ScanMusicAsync(_music.Roots);

    private async Task ScanMusicAsync(List<string> roots)
    {
        MusicActions.IsHitTestVisible = false;
        var token = _liveLifetime.Token;
        MusicMessage.Text = _resources.GetString("LiveLoading");
        try
        {
            var songs = await Task.Run(async () =>
            {
                var indexed = new List<Song>();
                foreach (var (path, relative) in MusicLibrary.Files(roots))
                {
                    token.ThrowIfCancellationRequested();
                    var fallback = Path.GetFileNameWithoutExtension(path);
                    try
                    {
                        var file = await StorageFile.GetFileFromPathAsync(path);
                        var tags = await file.Properties.GetMusicPropertiesAsync();
                        indexed.Add(new Song(path, string.IsNullOrWhiteSpace(tags.Title) ? fallback : tags.Title,
                            tags.Artist ?? "", tags.Album ?? "", relative, (long)tags.Duration.TotalSeconds));
                    }
                    catch (Exception) { indexed.Add(new Song(path, fallback, "", "", relative, 0)); }
                }
                return indexed.OrderBy(t => t.Title).ToList();
            }, token);
            if (!token.IsCancellationRequested)
                await CommitMusicAsync(_music with { Songs = songs, Roots = roots }, 0);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { MusicMessage.Text = _resources.GetString("LiveLoadError"); }
        finally { MusicActions.IsHitTestVisible = true; }
    }

    private List<string> SelectedFiles() => MusicTracks.SelectedItems.OfType<Song>().Select(s => s.File).ToList();

    private async void MusicFavorite_Click(object sender, RoutedEventArgs e)
    {
        var selection = SelectedFiles();
        if (selection.Count == 0) return;
        var favorites = _music.Favorites.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (selection.All(favorites.Contains)) favorites.ExceptWith(selection);
        else favorites.UnionWith(selection);
        await CommitMusicAsync(_music with { Favorites = favorites.ToList() }, MusicMode.SelectedIndex);
    }

    private async void MusicAdd_Click(object sender, RoutedEventArgs e)
    {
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
            XamlRoot = RootLayout.XamlRoot, Content = panel,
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
            XamlRoot = RootLayout.XamlRoot, Title = _resources.GetString("DeleteList"),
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
        _queue.Start(_tracks, song, MusicShuffle.IsChecked == true);
        PlayCurrentSong();
    }
    private void MusicShuffle_Click(object sender, RoutedEventArgs e) => _queue.Shuffle(MusicShuffle.IsChecked == true);
    private void MusicPrevious_Click(object sender, RoutedEventArgs e)
    {
        if (_queue.Move(-1, MusicRepeat.SelectedIndex)) PlayCurrentSong();
    }
    private void MusicNext_Click(object sender, RoutedEventArgs e)
    {
        if (_queue.Move(1, MusicRepeat.SelectedIndex)) PlayCurrentSong();
    }
    private void StopMusic()
    {
        _musicActive = false;
        _musicPlayer.Pause();
        _musicPlayer.Source = null;
        MusicNow.Text = "";
    }
    private void PlayCurrentSong()
    {
        if(_ringingAlarm!=null)StopAlarm();
        if (_queue.Current is not { } song) return;
        try
        {
            if (!File.Exists(song.File) || !Path.IsPathFullyQualified(song.File)) throw new FileNotFoundException();
            StopRadio();
            StopDivx();
            if (_liveStation != null) StopLive();
            _musicPlayer.Source = MediaSource.CreateFromUri(new Uri(song.File));
            _musicActive = true;
            MusicNow.Text = song.ToString();
            _musicPlayer.Play();
        }
        catch (Exception) { MusicMessage.Text = _resources.GetString("RadioPlaybackError"); }
    }
}
