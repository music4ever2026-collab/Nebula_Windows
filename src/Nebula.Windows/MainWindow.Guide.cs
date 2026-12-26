using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Text.Json;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private const int PageSize = 10;
    private const int LabelWidth = 210;
    private const double PixelsPerMinute = 3;
    private int _guideOffset;
    private bool _readingGuide;
    private DateTimeOffset _guideLoaded;
    private Dictionary<string, string> _logoChoices = new();
    private string LogoPath => Path.Combine(Path.GetDirectoryName(_liveCache)!, "tv-logos.json");
    private string GuidePath => Path.Combine(Path.GetDirectoryName(_liveCache)!, "freeepg-de.xml.gz");

    private readonly DeferredSetup _guidePreferences=new();
    private bool _logoSettingsCanSave=true,_guideOrderCanSave=true;
    private void EnsureGuidePreferences()
    {
        _guidePreferences.Ensure(()=>
        {
            try
            {
                if(File.Exists(LogoPath))_logoChoices=BoundedPreferences.Read<Dictionary<string,string>>(LogoPath,4*1024*1024);
            }
            catch(Exception){_logoChoices=new();_logoSettingsCanSave=false;}
            try
            {
                if(File.Exists(OrderPath))_guideOrder=BoundedPreferences.Read<List<string>>(OrderPath,4*1024*1024);
            }
            catch(Exception){_guideOrder=[];_guideOrderCanSave=false;}
        });
    }

    private void InitializeGuide()
    {
        var clock = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        clock.Tick += async (_, _) =>
        {
            if (GuidePanel.Visibility != Visibility.Visible || _readingGuide) return;
            if (DateTimeOffset.UtcNow - _guideLoaded >= TimeSpan.FromHours(1)) await ReadGuideAsync(false);
            else RenderGuide();
        };
        bool guideLoaded=false,guideClosed=false;
        void SyncGuideClock()
        {
            if(!guideClosed&&guideLoaded&&GuidePanel.Visibility==Visibility.Visible)clock.Start();
            else clock.Stop();
        }
        GuidePanel.Loaded+=(_,_)=>{guideLoaded=true;SyncGuideClock();};
        GuidePanel.Unloaded+=(_,_)=>{guideLoaded=false;SyncGuideClock();};
        var visibilityToken=GuidePanel.RegisterPropertyChangedCallback(UIElement.VisibilityProperty,(_,_)=>SyncGuideClock());
        Closed+=(_,_)=>{guideClosed=true;clock.Stop();GuidePanel.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty,visibilityToken);};
        ToolTipService.SetToolTip(LogoButton, _resources.GetString("ChooseLogo"));
        ToolTipService.SetToolTip(GuideRefresh, _resources.GetString("GuideRefreshTip"));
    }

    private static BitmapImage? LogoBitmap(string? file) => TvLogos.ImageUri(file) is { } uri
        ? new BitmapImage(uri) { DecodePixelWidth = 110 } : null;

    private void UpdateLiveLogo()
    {
        LogoButton.Visibility = _liveStation == null ? Visibility.Collapsed : Visibility.Visible;
        LogoFallback.Visibility = Visibility.Visible;
        LiveLogo.Source = _liveStation is { } c
            ? LogoBitmap(TvLogos.Resolve(c.Id, c.Name, c.Logo, _logoChoices)) : null;
    }

    private void LiveLogo_Opened(object sender, RoutedEventArgs e) => LogoFallback.Visibility = Visibility.Collapsed;
    private void LiveLogo_Failed(object sender, ExceptionRoutedEventArgs e) => LogoFallback.Visibility = Visibility.Visible;

    private async void LogoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_liveStation is { } station) await ChooseLogoAsync(station.Id, station.Name);
    }

    private bool _logoDialogOpen;
    private async Task ChooseLogoAsync(string id,string name)
    {
        if(_logoDialogOpen||_liveClosing)return;
        EnsureGuidePreferences();
        if(!_logoSettingsCanSave){GuideStatus.Text=LiveStatus.Text=_resources.GetString("LiveLoadError");return;}
        _logoDialogOpen=true;
        try
        {
            var gallery=new TvLogoGalleryDialog(_resources,RootLayout.XamlRoot,name,TvLogos.Manual(id,name,_logoChoices),_liveLifetime.Token,RootLayout.FlowDirection);
            var result=await gallery.ShowAsync();
            if(result==ContentDialogResult.None||_liveClosing)return;
            if(result==ContentDialogResult.Primary&&gallery.Selected==null)return;
            var updated=new Dictionary<string,string>(_logoChoices);
            foreach(var key in TvLogos.Keys(id,name))
            {
                if(result==ContentDialogResult.Secondary)updated.Remove(key);
                else if(gallery.Selected is {} file)updated[key]=file;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(LogoPath)!);
            await File.WriteAllTextAsync(LogoPath+".tmp",JsonSerializer.Serialize(updated),_liveLifetime.Token);
            if(_liveClosing)return;
            File.Move(LogoPath+".tmp",LogoPath,true);
            _logoChoices=updated;
            UpdateLiveLogo();RenderGuide();
        }
        catch(Exception){if(!_liveClosing)GuideStatus.Text=LiveStatus.Text=_resources.GetString("LiveLoadError");}
        finally{_logoDialogOpen=false;}
    }

    private async void LiveGuide_Click(object sender, RoutedEventArgs e)
    {
        EnsureGuidePreferences();
        GuidePanel.Visibility = Visibility.Visible;
        _guideOffset = 0;
        GuideSearch.Text = "";
        RenderGuide();
        if (_guide == null || DateTimeOffset.UtcNow - _guideLoaded > TimeSpan.FromHours(1))
            await ReadGuideAsync(false);
    }

    private void GuideBack_Click(object sender, RoutedEventArgs e) => GuidePanel.Visibility = Visibility.Collapsed;
    private async void GuideRefresh_Click(object sender, RoutedEventArgs e) => await ReadGuideAsync(true);

    private async Task ReadGuideAsync(bool refresh)
    {
        if (_readingGuide) return;
        _readingGuide = true;
        GuideRefresh.IsEnabled = false;
        var token = _liveLifetime.Token;
        GuideStatus.Text = _resources.GetString("LiveLoading");
        try
        {
            var path = GuidePath;
            async Task<TvGuide> Parse(string filename)
            {
                var parsed=await Task.Run(()=>
                {
                    using var input=LiveFeedStorage.OpenRead(filename);
                    return LiveCatalog.Guide(input,DateTimeOffset.UtcNow,token);
                },token);
                if(parsed.Shows.Count==0)throw new InvalidDataException();
                return parsed;
            }
            async Task<(TvGuide Guide, DateTimeOffset Updated)> Load(string url, string cache)
            {
                var stamp = new DateTimeOffset(File.GetLastWriteTimeUtc(cache));
                if (!refresh && DateTimeOffset.UtcNow - stamp < TimeSpan.FromHours(1))
                {
                    try { return (await Parse(cache), stamp); }
                    catch (Exception) when (!token.IsCancellationRequested) { }
                }
                string? temporary=null;
                try
                {
                    temporary=LiveFeedStorage.TempFor(cache);
                    await DownloadLiveFileAsync(url,temporary,token);
                    var parsed=await Parse(temporary);
                    try
                    {
                        token.ThrowIfCancellationRequested();
                        LiveFeedStorage.Replace(temporary,cache);
                    }
                    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){}
                    return(parsed,DateTimeOffset.UtcNow);
                }
                catch(Exception) when(!token.IsCancellationRequested&&File.Exists(cache))
                {
                    return(await Parse(cache),stamp);
                }
                finally{if(temporary!=null)LiveFeedStorage.DeleteTemp(temporary);}
            }

            var (primary, updated) = await Load("https://free-epg.de/api/epg/de.xml.gz", path);
            var now = DateTimeOffset.UtcNow;
            var previous = _guide;
            var stale = now - updated >= TimeSpan.FromHours(1);
            foreach (var at in new[] { true, false })
            {
                var missing = primary.Missing(now);
                if (missing.Count == 0 || (at && !missing.Contains("575368"))) continue;
                try
                {
                    var (backup, _) = await Load(at ? "https://free-epg.de/api/epg/at.xml.gz" :
                        "https://broadcastatlas.com/guide.xml.gz", path + (at ? ".at" : ".atlas"));
                    primary.Supplement(backup, at ? "FreeEPG AT" : "Broadcast Atlas", now);
                }
                catch (Exception) when (!token.IsCancellationRequested) { }
            }
            if (previous != null) primary.Supplement(previous, "", now);
            _guide = primary;
            _guideLoaded = stale ? now.AddMinutes(-45) : updated;
            GuideStatus.Text = stale ? _resources.GetString("LiveLoadError") : "";
            RenderGuide();
            ShowGuide();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception) { _guideLoaded = DateTimeOffset.UtcNow.AddMinutes(-45); GuideStatus.Text = _resources.GetString("LiveLoadError"); }
        finally
        {
            _readingGuide = false;
            if (!token.IsCancellationRequested) GuideRefresh.IsEnabled = true;
        }
    }

    private void GuideSearch_Changed(object sender, TextChangedEventArgs e) { _guideOffset = 0; RenderGuide(); }
    private void GuidePrevious_Click(object sender, RoutedEventArgs e) { _guideOffset -= PageSize; RenderGuide(); }
    private void GuideNext_Click(object sender, RoutedEventArgs e) { _guideOffset += PageSize; RenderGuide(); }

    private void RenderGuide()
    {
        if (_guide == null || GuidePanel.Visibility != Visibility.Visible) return;
        var from = TvGuide.Hour(DateTimeOffset.Now);
        var query = GuideSearch.Text.Trim();
        GuideChoose.IsEnabled = true;
        var order = GuideOrder.Restore(_guideOrder, _guide.Names.Keys)
            .Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i, StringComparer.OrdinalIgnoreCase);
        var preferred = _liveStation == null ? null : _guide.Resolve(_liveStation);
        var shows = _guide.Shows.Where(p => p.End > from && p.Start < from.AddHours(6))
            .ToLookup(p => p.Channel, StringComparer.OrdinalIgnoreCase);
        var rows = _guide.Names.Where(pair => order.Count == 0 || order.ContainsKey(pair.Key))
            .Select(pair => new { Id = pair.Key, Name = pair.Value, Shows = shows[pair.Key] })
            .Where(g => g.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                g.Shows.Any(p => p.Title.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(g => order.GetValueOrDefault(g.Id, int.MaxValue))
            .ThenByDescending(g => string.Equals(g.Id, preferred, StringComparison.OrdinalIgnoreCase))
            .ThenBy(g => g.Name).ToList();
        _guideOffset = Math.Clamp(_guideOffset, 0, Math.Max(0, (rows.Count - 1) / PageSize * PageSize));
        GuidePrevious.IsEnabled = _guideOffset > 0;
        GuideNext.IsEnabled = _guideOffset + PageSize < rows.Count;
        GuideCount.Text = rows.Count == 0 ? _resources.GetString("RadioNoResults") :
            $"{_guideOffset + 1}–{Math.Min(rows.Count, _guideOffset + PageSize)} / {rows.Count}";
        GuideRows.Children.Clear();
        var header = new StackPanel { Orientation = Orientation.Horizontal,FlowDirection=FlowDirection.LeftToRight };
        header.Children.Add(new TextBlock { Text = from.LocalDateTime.ToString("d"), Width = LabelWidth });
        for (int hour = 0; hour < 6; hour++)
            header.Children.Add(new TextBlock
            {
                Text = from.AddHours(hour).LocalDateTime.ToString("t"),
                Width = 60 * PixelsPerMinute
            });
        GuideRows.Children.Add(header);
        foreach (var channel in rows.Skip(_guideOffset).Take(PageSize))
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal,FlowDirection=FlowDirection.LeftToRight };
            var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6,FlowDirection=RootLayout.FlowDirection };
            var logo = TvLogos.Resolve(channel.Id, channel.Name, "", _logoChoices);
            if (logo != null)
                label.Children.Add(new Image { Width = 36, Height = 36, Source = LogoBitmap(logo) });
            label.Children.Add(new TextBlock
            {
                Text = channel.Name, TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center, MaxWidth = logo == null ? 175 : 135
            });
            var station = new Button { Content = label, Width = LabelWidth, Height = 56 };
            ToolTipService.SetToolTip(station, _resources.GetString("ChooseLogo"));
            station.Click += async (_, _) => await ChooseLogoAsync(channel.Id, channel.Name);
            row.Children.Add(station);
            var track = new Canvas { Width = 360 * PixelsPerMinute, Height = 56 };
            if (!channel.Shows.Any())
                track.Children.Add(new TextBlock { Text = _resources.GetString("LiveNoGuide"), Margin = new Thickness(8) });
            foreach (var slot in TvGuide.Timeline(channel.Shows, from))
            {
                var show = slot.Show;
                var text = $"{show.Start.LocalDateTime:t} – {show.End.LocalDateTime:t}";
                var button = new Button
                {
                    Width = Math.Max(1, slot.Duration * PixelsPerMinute - 1),
                    MinWidth = 0, Height = 56, Padding = new Thickness(4),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Content = new StackPanel
                    {
                        Spacing=1,Children=
                        {
                            new TextBlock{Text=text,FlowDirection=FlowDirection.LeftToRight,TextTrimming=TextTrimming.CharacterEllipsis},
                            new TextBlock{Text=show.Title,FlowDirection=RootLayout.FlowDirection,TextTrimming=TextTrimming.CharacterEllipsis}
                        }
                    }
                };
                ToolTipService.SetToolTip(button, show.Title);
                button.Click += async (_, _) =>
                {
                    var content = new StackPanel { Spacing = 10 };
                    if (show.Image != null)
                    {
                        var poster = new Image { MaxHeight = 180, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform };
                        poster.ImageFailed += (_, _) => poster.Visibility = Visibility.Collapsed;
                        poster.Source = new BitmapImage(show.Image) { DecodePixelWidth = 640 };
                        content.Children.Add(poster);
                    }
                    content.Children.Add(new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true,
                        Text = $"{channel.Name} · {text}\n{show.Category}\n\n{show.Description}".Trim()
                    });
                    content.Children.Add(new TextBlock { Text = show.Source });
                    if (show.Source == "Broadcast Atlas")
                    {
                        foreach (var (label, url) in new[]
                        {
                            ("Broadcast Atlas · Wanwei EPG", "https://broadcastatlas.com/about#sources"),
                            ("© TVmaze", "https://www.tvmaze.com/"),
                            ("CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0/")
                        })
                            content.Children.Add(new HyperlinkButton { Content = label, NavigateUri = new Uri(url) });
                    }
                    var detail = new ContentDialog
                    {
                        XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Title = show.Title,
                        CloseButtonText = _resources.GetString("GuideClose"),
                        Content = new ScrollViewer { MaxHeight=Math.Min(340,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)), Content = content }
                    };
                    await detail.ShowAsync();
                };
                Canvas.SetLeft(button, slot.Start * PixelsPerMinute);
                track.Children.Add(button);
            }
            row.Children.Add(track);
            GuideRows.Children.Add(row);
        }
    }
}
