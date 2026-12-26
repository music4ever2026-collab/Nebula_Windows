using System.IO.Compression;
using Nebula.Windows;

static void Check(bool success, string scenario)
{
    if (!success) throw new InvalidOperationException(scenario);
    Console.WriteLine("OK " + scenario);
}

var a = LiveCatalog.Parse("""
    #EXTM3U
    #EXTINF:-1 tvg-id="DasErste.de" tvg-logo="https://example.org/a.png" group-title="TV, DE",Das Erste HD
    https://example.org/a.m3u8
    #EXTINF:-1,KiKA
    #EXTGRP:Kinder / Jugend
    https://example.org/kika
    """, "A");
Check(a.Count == 2 && a[0].Name == "Das Erste HD" && a[0].Logo.EndsWith("a.png") &&
    a[0].Group == "TV, DE" && a[1].Group == "Kinder / Jugend" && a[1].Id == "", "metadata and EXTGRP");
var b = LiveCatalog.Parse("\uFEFF#EXTINF:-1 tvg-id=\"daserste.de\",ÄÖ\r\nhttps://example.org/alt\n" +
    "#EXTINF:-1 tvg-id=\"DasErste.de\",ARD\nhttps://example.org/a.m3u8", "B");
Check(b[0].Name == "ÄÖ", "UTF-8 BOM, CRLF and missing header");
var combined = LiveCatalog.Merge(a.Concat(b));
Check(combined.Count == 2 && combined[0].Sources.Length == 2 &&
    combined[0].Sources[0].Provider == "A + B", "alternate sources and duplicate providers");
var mixed = LiveCatalog.Parse("junk\nhttp://example.org/a\nrtsp://example.org/b\nhttps://example.org/a.mp3\nhttps://example.org/live.m3u8?q=1", "A");
Check(mixed.Count == 4 && LiveCatalog.Merge(mixed).Single(c => !c.Radio).Name == "live.m3u8", "direct streams and TV filters");
try { LiveCatalog.Parse("#EXTINF:-1,broken", "B"); throw new Exception(); }
catch (InvalidDataException) { Check(LiveCatalog.Merge(a).Count == 2, "one usable provider"); }

using var compressed = new MemoryStream();
using (var zipper = new GZipStream(compressed, CompressionLevel.Fastest, true))
using (var writer = new StreamWriter(zipper))
    writer.Write("""
        <tv>
        <programme channel="a" start="20260101090000 +0100" stop="20260101100000 +0100"><title>Past</title></programme>
        <programme channel="a" start="20260101100000 +0100" stop="20260101110000 +0100"><title>Ä &amp; B</title><desc>Test</desc><category>Sport</category></programme>
        <programme channel="a" start="20260101110000 +0100" stop="20260101120000 +0100"><title>Next</title></programme>
        </tv>
        """);
compressed.Position = 0;
var guide = LiveCatalog.Guide(compressed.ToArray(), DateTimeOffset.Parse("2026-01-01T09:30:00Z"), default).Shows;
Check(guide.Count == 2 && guide[0].Title == "Ä & B" && guide[1].Title == "Next", "XMLTV gzip, offsets and expiry");
var plain = LiveCatalog.Guide("<tv><channel id=\"DasErste.de\"><display-name>DE - Das Erste</display-name></channel></tv>"u8.ToArray(), DateTimeOffset.UtcNow, default);
Check(plain.Resolve(a[0] with { Id = "DasErste.de@HD", Name = "ARD" }) == "DasErste.de" &&
      plain.Resolve(a[0] with { Id = "other" }) == "DasErste.de", "plain XML, quality suffix and channel alias");

if (args.Length >= 3)
{
    var stations = LiveCatalog.Merge(LiveCatalog.Parse(File.ReadAllText(args[0]), "A")
        .Concat(LiveCatalog.Parse(File.ReadAllText(args[1]), "B")));
    var actual = LiveCatalog.Guide(File.ReadAllBytes(args[2]), DateTimeOffset.UtcNow, default);
    var ids = actual.Shows.Select(s => s.Channel).ToHashSet(StringComparer.OrdinalIgnoreCase);
    Console.WriteLine($"{stations.Count} live entries, {actual.Shows.Count} shows, {stations.Count(c => ids.Contains(actual.Resolve(c) ?? ""))} matches");
    foreach (var station in stations.Where(c => c.Name is "Das Erste" or "ZDF").Take(4))
        Console.WriteLine($"{station.Name}: {actual.Resolve(station)}");
}

var directory = Directory.CreateTempSubdirectory("nebula-playlists-");
try
{
    var location = Path.Combine(directory.FullName, "lists.json");
    var empty = await PlaylistLibrary.ReadAsync(location);
    var first = empty.Import("  Lokal  ", "#EXTINF:-1 group-title=\"Kinder\",KiKA\nhttps://example.org/kika");
    var second = first.Import("Online", "rtsp://example.org/tv");
    await second.SaveAsync(location);
    var restored = await PlaylistLibrary.ReadAsync(location);
    Check(restored.Active?.Name == "Online" && restored.Lists.Count == 2, "restore last playlist");
    Check(restored.Active?.Channels.Single().Sources.Single().Url == "rtsp://example.org/tv", "restore source");
    try { restored.Import("Invalid", "<html>error</html>"); throw new Exception(); }
    catch (InvalidDataException) { Check(restored.Lists.Count == 2, "failed import preserves library"); }
    var activeBefore=restored.Active!;
    var renamed=restored.Rename(activeBefore.Id,"  New name  ");
    Check(renamed.ActiveId==restored.ActiveId&&renamed.Active?.Name=="New name"&&ReferenceEquals(renamed.Active.Channels,activeBefore.Channels),"M3U rename preserves active identity and exact channel objects");
    Check(restored.Active?.Name=="Online"&&renamed.Lists[0]==restored.Lists[0],"M3U rename changes only selected list");
    Check(!renamed.CanRename(activeBefore.Id,"Lokal")&&!renamed.CanRename(activeBefore.Id," ")&&!renamed.CanRename(Guid.NewGuid(),"Other")&&!renamed.CanRename(activeBefore.Id,new string('x',101)),"M3U rename rejects collisions invalid and missing targets");
    try{renamed.Rename(activeBefore.Id,"Lokal");throw new Exception("duplicate rename accepted");}
    catch(InvalidDataException){Check(renamed.Active?.Name=="New name","M3U invalid rename leaves library unchanged");}
    await renamed.SaveAsync(location);
    var renamedRoundtrip=await PlaylistLibrary.ReadAsync(location);
    Check(renamedRoundtrip.ActiveId==activeBefore.Id&&renamedRoundtrip.Active?.Name=="New name"&&renamedRoundtrip.Active.Channels.Single().Sources.Single().Url=="rtsp://example.org/tv","M3U renamed list persists with same ID and source");
    using(var output=new MemoryStream())
    {
        var source=new TvEntry("ÄÖ, HD","News, local","test.de","https://example.org/logo.png","tv",
            [new("https://example.org/live?token=abc&x=1","Test"),new("rtsp://example.org/alt","Test")]);
        PlaylistLibrary.WriteM3u(new(Guid.NewGuid(),"Saved online",[source]),output,default);
        var parsed=LiveCatalog.Parse(System.Text.Encoding.UTF8.GetString(output.ToArray()),"Export");
        Check(parsed.Count==2&&parsed[0].Name==source.Name&&parsed[0].Group==source.Group&&parsed[0].Id==source.Id&&
            parsed[0].Logo==source.Logo&&parsed[0].Type==source.Type&&parsed[0].Sources[0].Url==source.Sources[0].Url&&
            parsed[1].Sources[0].Url==source.Sources[1].Url,"M3U export preserves stored URLs, UTF8, metadata and variants");
        var target=Path.Combine(Path.GetDirectoryName(location)!,"export.m3u");
        File.WriteAllText(target,"existing");
        try{PlaylistLibrary.ExportM3u(new(Guid.NewGuid(),"Invalid",[source with {Sources=[new("https://example.org/a\nhttps://example.org/b","Test")]}]),target,default);throw new Exception("Invalid stream accepted");}
        catch(InvalidDataException){Check(File.ReadAllText(target)=="existing","M3U invalid export preserves existing target");}
        PlaylistLibrary.ExportM3u(new(Guid.NewGuid(),"Saved online",[source]),target,default);
        Check(LiveFeedStorage.ParseFile(target,"Export",default).Count==2,"M3U file export reparses");
        try{PlaylistLibrary.ExportM3u(new(Guid.NewGuid(),"Canceled",[source]),target,new CancellationToken(true));throw new Exception("Canceled export accepted");}
        catch(OperationCanceledException){Check(LiveFeedStorage.ParseFile(target,"Export",default).Count==2,"M3U cancellation preserves target");}
    }
    var removed = renamedRoundtrip.DeleteActive();
    Check(removed.Active?.Name == "Lokal" && removed.Active.Channels.Single().Group == "Kinder", "delete and fallback");
    await removed.DeleteActive().SaveAsync(location);
    var final = await PlaylistLibrary.ReadAsync(location);
    Check(final.Lists.Count == 0 && final.ActiveId == null, "last deletion restores built-in TV");
    Check(PlaylistLibrary.IsWebAddress("https://example.org/list.m3u") &&
        !PlaylistLibrary.IsWebAddress("file:///C:/test") && !PlaylistLibrary.IsWebAddress("bad"), "playlist URL validation");
}
finally { directory.Delete(true); }

var sharedId = LiveCatalog.Merge(LiveCatalog.Parse(
    "#EXTINF:-1 tvg-type=\"radio\" tvg-id=\"x.de\",Station\nhttps://example.org/r\n" +
    "#EXTINF:-1 tvg-type=\"tv\" tvg-id=\"x.de\",Station\nhttps://example.org/t", "A"));
Check(sharedId.Count == 2 && sharedId.Single(c => !c.Radio).Language == "German", "separate radio and TV IDs");
Check(LiveCatalog.Merge(mixed).Single(c => c.Radio).Name == "a.mp3", "audio extension detection");
Check(LiveCatalog.Merge(LiveCatalog.Parse("#EXTINF:-1,BBC News\nhttps://example.org/b", "A")).Single().Language == "English", "language alias");
Check(guide[0].Description == "Test" && guide[0].Category == "Sport", "adjacent XMLTV details");
var start = TvGuide.Hour(DateTimeOffset.Parse("2026-01-01T10:42:00+01:00"));
var blocks = TvGuide.Timeline([
    new("a", start.AddMinutes(-20), start.AddMinutes(10), "First"),
    new("a", start.AddMinutes(30), start.AddMinutes(60), "Second"),
    new("a", start.AddMinutes(340), start.AddMinutes(390), "Last"),
    new("a", start.AddMinutes(360), start.AddMinutes(400), "Outside")
], start).ToArray();
Check(blocks.Length == 3 && blocks[0].Duration == 10 && blocks[1].Start == 30 &&
    blocks[2].Duration == 20 && start.Hour == 9, "six hour window, gaps and boundaries");
Check(TvLogos.Resolve("DasErste.de@HD", "ARD", "", new()) == "das-erste.png" &&
    TvLogos.Resolve("", "ProSieben HD", "", new()) == "prosieben.png" &&
    TvLogos.Resolve("", "Pro Sieben HD", "", new()) == "pro7.png", "logo aliases");
Check(TvLogos.Resolve("zdf.de", "ZDF", "", new() { ["id:zdf-de"] = "ard.png" }) == "ard.png"
    && TvLogos.ImageUri("../other.png") == null, "manual priority and logo allowlist");
var order = GuideOrder.Restore(["b","a","B","gone"], ["a","b","c"]);
Check(order.SequenceEqual(["b","a"]), "restore guide order without stale or duplicate IDs");
Check(GuideOrder.Move(order, 1, -1) == 0 && order.SequenceEqual(["a","b"]) &&
    GuideOrder.Move(order, 0, -1) == 0, "guide order and bounds");
var illustrated = LiveCatalog.Guide("""
    <tv>
      <programme channel="a" start="20260101100000 +0100" stop="20260101110000 +0100">
        <icon src="https://example.org/poster.jpg"/><title>Film</title>
      </programme>
      <programme channel="a" start="20260101110000 +0100" stop="20260101120000 +0100">
        <title>News</title><icon src="file:///C:/bad.png"/>
      </programme>
    </tv>
    """u8.ToArray(), start, default);
Check(illustrated.Shows[0].Image?.Host == "example.org" && illustrated.Shows[1].Image == null,
    "programme image URL and local file exclusion");

var mainFeed = new TvGuide();
mainFeed.Register("575368", "PULS 24");
mainFeed.Register("ZDF.de", "ZDF");
mainFeed.Shows.Add(new("ZDF.de", start, start.AddHours(1), "Original"));
var backupFeed = new TvGuide();
backupFeed.Shows.Add(new("ZDF.de@HD", start, start.AddHours(2), "Overlap"));
backupFeed.Shows.Add(new("ZDF.de@SD", start.AddHours(1), start.AddHours(6), "Later"));
backupFeed.Shows.Add(new("ZDF.de@English", start.AddHours(6), start.AddHours(7), "Other"));
mainFeed.Supplement(backupFeed, "Broadcast Atlas", start);
Check(mainFeed.Shows.Count == 2 && mainFeed.Shows[0].Title == "Original" &&
    mainFeed.Missing(start).SetEquals(["575368"]), "fallback fills gaps, primary wins, languages isolated");
if (args.Length >= 4)
{
    var at = LiveCatalog.Guide(File.ReadAllBytes(args[3]), DateTimeOffset.UtcNow, default);
    mainFeed.Supplement(at, "FreeEPG AT", DateTimeOffset.UtcNow);
    Check(mainFeed.Shows.Any(s => s.Channel == "575368" && s.Source == "FreeEPG AT"), "PULS 24 live data");
}

var audio = Directory.CreateTempSubdirectory("nebula-audio-");
try
{
    var child = audio.CreateSubdirectory("album");
    var songPath = Path.Combine(child.FullName, "one.MP3");
    File.WriteAllText(songPath, "");
    File.WriteAllText(Path.Combine(child.FullName, "notes.txt"), "");
    var files = MusicLibrary.Files([audio.FullName, child.FullName]).ToList();
    Check(files.Count == 1 && files[0].Relative == "album/", "recursive music folder deduplication");
    var one = new Song(songPath, "First", "Artist", "Album", "album/", 180);
    var rootFirst=Path.Combine(audio.FullName,"01.flac");var rootSecond=Path.Combine(audio.FullName,"02.mp3");
    File.WriteAllText(rootFirst,"");File.WriteAllText(rootSecond,"");File.WriteAllText(Path.Combine(audio.FullName,"not-music.txt"),"");
    var knownDirect=new Song(rootSecond,"Indexed title","Artist","Album",string.Empty,120);
    var direct=MusicLibrary.DirectFolder(audio.FullName,[one,knownDirect]);
    Check(direct.Songs.Count==2&&!direct.Limited&&direct.Songs.Select(x=>x.File).SequenceEqual(new[]{rootFirst,rootSecond})&&!direct.Songs.Any(x=>x.File==songPath),"direct folder plays only selected directory in file order");
    Check(direct.Songs[0].Title=="01"&&direct.Songs[0].Seconds==0&&direct.Songs[1]==knownDirect,"direct folder skips metadata scan and reuses indexed metadata");
    var directLimited=MusicLibrary.DirectFolder(audio.FullName,[],limit:1);
    Check(directLimited.Songs.Count==1&&directLimited.Limited&&MusicLibrary.SearchTracks(direct.Songs,"Indexed").SequenceEqual(new[]{knownDirect}),"direct folder enforces bounded queue and independent search");
    using(var cancelledFolder=new CancellationTokenSource())
    {
        cancelledFolder.Cancel();try{_ = MusicLibrary.DirectFolder(audio.FullName,[],cancelledFolder.Token);throw new Exception("Direct folder ignored cancellation");}
        catch(OperationCanceledException){Check(true,"direct folder can cancel without replacing old queue");}
    }
    var browseMusic=MusicLibrary.BrowsePlaylistFolder(audio.FullName);
    Check(browseMusic.Entries.Count==3&&browseMusic.Entries[0].IsFolder&&browseMusic.Entries.Where(x=>!x.IsFolder).Select(x=>x.FullPath).SequenceEqual(new[]{rootFirst,rootSecond}),"playlist picker lists folders and only supported music files");
    Check(MusicLibrary.BrowsePlaylistFolder(audio.FullName,limit:1).Limited,"playlist picker bounds directory work");
    var basePlaylist=new MusicLibrary([child.FullName],[one],[one.File],[new("Existing",[one.File])]);
    var deep=child.CreateSubdirectory("disc2");var deepSong=Path.Combine(deep.FullName,"03.mp3");File.WriteAllText(deepSong,"");
    var recursive=MusicLibrary.ExpandPlaylistSelection(basePlaylist,[new(child.FullName,"Album",true),new(rootSecond,"02.mp3",false),new(deep.FullName,"Disc 2",true),new(songPath,"one.MP3",false)]);
    Check(recursive.Count==3&&recursive.Contains(deepSong)&&recursive.Contains(songPath)&&recursive.Last()==rootSecond,"marked folders include nested tracks in selection order without duplicates");
    Check(MusicLibrary.ExpandPlaylistSelection(basePlaylist,browseMusic.Entries).Count==4,"select all includes every visible folder and file");
    Check(MusicLibrary.CreateSelectedPlaylist(basePlaylist,"Recursive",recursive).Lists.Last().Files.SequenceEqual(recursive),"recursive playlist stores references only");
    try{_ = MusicLibrary.ExpandPlaylistSelection(basePlaylist,browseMusic.Entries,scanLimit:2);throw new Exception("Unbounded marked folders");}
    catch(InvalidDataException){Check(true,"recursive playlist expansion fails atomically at traversal limit");}
    using(var cancelled=new CancellationTokenSource())
    {
        cancelled.Cancel();try{_ = MusicLibrary.ExpandPlaylistSelection(basePlaylist,browseMusic.Entries,cancelled.Token);throw new Exception("Recursive selection ignored cancel");}
        catch(OperationCanceledException){Check(true,"recursive playlist expansion respects cancellation");}
    }
    var selectedPlaylist=MusicLibrary.CreateSelectedPlaylist(basePlaylist,"  Weekend  ",[rootSecond,songPath,rootFirst,rootSecond]);
    Check(MusicLibrary.Valid(selectedPlaylist)&&selectedPlaylist.Lists.Last().Name=="Weekend"&&selectedPlaylist.Lists.Last().Files.SequenceEqual(new[]{rootSecond,songPath,rootFirst}),"create playlist from explicitly selected files in selection order without duplicates");
    Check(selectedPlaylist.Roots.SequenceEqual(basePlaylist.Roots)&&selectedPlaylist.Songs.Count==3&&basePlaylist.Songs.Count==1&&basePlaylist.Lists.Count==1,"new playlist indexes selected references only and leaves old library unchanged");
    Check(!MusicLibrary.CanCreatePlaylist(selectedPlaylist," weekend ")&&!MusicLibrary.CanCreatePlaylist(selectedPlaylist,"\n")&&!MusicLibrary.CanCreatePlaylist(selectedPlaylist,""),"new playlist names cannot replace existing or be empty");
    try{_ = MusicLibrary.CreateSelectedPlaylist(selectedPlaylist,"Weekend",[rootFirst]);throw new Exception("Duplicate playlist replaced");}
    catch(InvalidDataException){Check(true,"duplicate playlist cannot overwrite saved list");}
    try{_ = MusicLibrary.CreateSelectedPlaylist(basePlaylist,"Missing",[Path.Combine(audio.FullName,"missing.mp3")]);throw new Exception("Missing track accepted");}
    catch(InvalidDataException){Check(true,"no playlist written when selected file disappeared");}
    var rescanned=MusicLibrary.MergeScannedTracks(selectedPlaylist,[one with{Title="Fresh title"}]);
    Check(!rescanned.Limited&&rescanned.Songs.Count==3&&rescanned.Songs.Single(x=>x.File==songPath).Title=="Fresh title"&&rescanned.Songs.Any(x=>x.File==rootFirst)&&rescanned.Songs.Any(x=>x.File==rootSecond),"library rescan preserves externally selected playlist tracks and refreshes scanned metadata");
    var two = new Song("two.flac", "Second", "Other", "Album", "", 60);
    var music = new MusicLibrary([], [one,two], [two.File], [new("List",[two.File,one.File])]);
    Check(music.Filter("art first", 1, "Artist", null).Single() == one &&
        music.Filter("", 4, null, null).Single() == two, "music search and favorites");
    Check(music.Filter("", 0, null, music.Lists[0]).First() == two, "music playlist order");
    using var export = System.Text.Json.JsonDocument.Parse(music.Export());
    Check(export.RootElement.GetProperty("format").GetString() == "nebula-playlists" &&
        export.RootElement.GetProperty("playlists")[0].GetProperty("tracks")[1].GetProperty("relativePath").GetString() == "album/" &&
        !music.Export().Contains(audio.Name), "Android-compatible playlist export without absolute paths");
    var queue = new MusicQueue();
    queue.Start(music.Songs, two, false);
    Check(!queue.Move(1, 0) && queue.Move(1, 2, true) && queue.Current == two &&
        queue.Move(1, 1) && queue.Current == one, "repeat off, one and all");
    queue.Shuffle(true);
    Check(queue.Current == one && queue.Move(1, 0) && queue.Current == two, "shuffle keeps current song");
}
finally { audio.Delete(true); }
Check(BrowserLibrary.Address("example.org")?.Scheme == "https" &&
    BrowserLibrary.Address("https://example.org/tv")?.AbsolutePath == "/tv", "browser addresses");
Check(BrowserLibrary.Address("Musik & Grüße")?.Query.Contains("%26") == true, "escaped search terms");
Check(BrowserLibrary.Address("file:///C:/test") == null && BrowserLibrary.Address("javascript:alert(1)") == null &&
    !BrowserLibrary.WebUrl("https://user:pass@example.org"), "reject non-web URLs and credentials");
var browserDir = Directory.CreateTempSubdirectory("nebula-bookmarks-");
try
{
    var location = Path.Combine(browserDir.FullName, "favorites.json");
    var saved = Enumerable.Range(1, 10).Select(i => new Bookmark($"Station {i}", $"https://example.org/{i}")).ToList();
    BrowserLibrary.Save(location, saved);
    try { BrowserLibrary.Save(location, [..saved, saved[0]]); throw new Exception(); }
    catch (InvalidDataException) { Check(BrowserLibrary.Read(location).SequenceEqual(saved), "bookmark limit preserves saved order"); }
}
finally { browserDir.Delete(true); }
Check(new PageMedia("https://example.org/a.M3U8?x=3", 0, 0).Kind == "Stream" &&
    new PageMedia("https://example.org/b.mpd", 0, 0).Kind == "Stream", "playlist and DASH identification");
Check(new PageMedia("https://example.org/sample.mp4", 720, 3671).Details == "720p · 01:01:11" &&
    new PageMedia("https://example.org/a.flac", 0, 60).Kind == "Audio", "audio and video metadata");
Check(new PageMedia("file:///C:/test.mp4", 0, 0).Kind == null &&
    new PageMedia("https://example.org/index.html?file=.mp4", 0, 0).Kind == null, "ignore nonmedia URLs");
var timer = new SleepClock(CloseApp: true).Start(start, TimeSpan.FromMinutes(90));
Check(timer.Running && timer.Remaining(start.AddMinutes(30)) == TimeSpan.FromHours(1), "sleep countdown");
var held = timer.Pause(start.AddMinutes(10));
Check(!held.Running && held.Active && held.Remaining(start.AddDays(1)) == TimeSpan.FromMinutes(80), "sleep pause");
var resumed = held.Resume(start.AddHours(2));
Check(resumed.Remaining(start.AddHours(4)) == TimeSpan.Zero && resumed.Cancel().CloseApp && !resumed.Cancel().Active, "sleep resume, expiry and reset");

var videoRoot=Directory.CreateTempSubdirectory("nebula-video-");
try
{
    var child=videoRoot.CreateSubdirectory("movies");
    var first=Path.Combine(child.FullName,"one.MP4");
    var second=Path.Combine(videoRoot.FullName,"two.avi");
    File.WriteAllBytes(first,new byte[]{1,2,3});File.WriteAllBytes(second,new byte[]{4,5});
    File.WriteAllText(Path.Combine(videoRoot.FullName,"notes.txt"),"");
    var videos=VideoLibrary.Scan([videoRoot.FullName,child.FullName],default,out var limited);
    Check(videos.Count==2&&!limited&&videos.Any(v=>v.Name=="one.MP4"),"video folder scan and deduplication");
    var one=videos.Single(v=>v.File==first);
    Check(VideoLibrary.Filter(videos,child.FullName,"one").Single()==one&&VideoLibrary.Filter(videos,null,"missing").Count==0,
        "video folder and search filter");
    Check(VideoLibrary.Inspect("relative.mp4")==null&&VideoLibrary.Inspect(Path.Combine(videoRoot.FullName,"notes.txt"))==null,
        "reject nonvideo and unqualified paths");
    Check(VideoLibrary.MoveIndex(0,2,1)==1&&VideoLibrary.MoveIndex(1,2,1)==-1&&VideoLibrary.MoveIndex(0,2,-1)==-1,
        "video queue boundaries");
    var settings=VideoSettings.Empty() with { Roots=[videoRoot.FullName] };
    settings=settings.WithPosition(one,12000,60000,123);
    Check(settings.ResumeAt(one,60000)==12000&&settings.ResumeAt(one with { Bytes=4 },60000)==0&&settings.ResumeAt(one,21000)==0,
        "video resume identity and duration");
    Check(settings.WithPosition(one,55000,60000,124).ResumeAt(one,60000)==0,"clear resume near end");
    string path=Path.Combine(videoRoot.FullName,"video.json");
    VideoLibrary.Save(path,settings);
    Check(VideoLibrary.Read(path).ResumeAt(one,60000)==12000&&VideoLibrary.Read(path).Roots.Single()==videoRoot.FullName,
        "video settings round trip");
    File.WriteAllText(path,"{broken");
    try{VideoLibrary.Read(path);throw new Exception("Corrupt index was accepted");}
    catch(System.Text.Json.JsonException){Check(File.ReadAllText(path)=="{broken","malformed video index preserved");}
    Check(VideoLibrary.InspectSameLocal(one)==one,"external video fallback accepts same inspected file");
    Check(VideoLibrary.InspectSameLocal(new LocalVideo(@"\\unverified-host\share\movie.mp4",1,1))==null&&
        VideoLibrary.InspectSameLocal(one with {File="relative.mp4"})==null,"external video fallback rejects UNC and relative path without network");
    File.AppendAllText(first,"changed");
    Check(VideoLibrary.InspectSameLocal(one)==null,"external video fallback rejects changed file identity");
}
finally {videoRoot.Delete(true);}

var commanderRoot=Directory.CreateTempSubdirectory("nebula-commander-");
try
{
    var dir=commanderRoot.CreateSubdirectory("Folder");
    File.WriteAllText(Path.Combine(dir.FullName,"nested.txt"),"nested");
    var aFile=Path.Combine(commanderRoot.FullName,"alpha.txt");
    var bFile=Path.Combine(commanderRoot.FullName,"beta.mkv");
    File.WriteAllText(aFile,"a");File.WriteAllText(bFile,"abcdef");
    var list=CommanderLibrary.List(commanderRoot.FullName,default);
    Check(list.Entries.Count==3&&list.Entries.Count(e=>e.IsFolder)==1&&!list.Limited&&list.Skipped==0,"Commander single-level listing");
    var visible=CommanderLibrary.View(list,commanderRoot.FullName,"",CommanderSort.Name,false);
    Check(visible[0].IsParent&&visible[1].Name=="Folder"&&visible[2].Name=="alpha.txt","Commander parent first and directories first");
    Check(CommanderLibrary.View(list,commanderRoot.FullName,"ALPHA",CommanderSort.Name,false).Skip(1).Single().Name=="alpha.txt","Commander case-insensitive search");
    Check(CommanderLibrary.View(list,commanderRoot.FullName,"",CommanderSort.Size,true)[2].Name=="beta.mkv","Commander descending sizes without losing directory grouping");
    Check(CommanderLibrary.View(list,commanderRoot.FullName,"",CommanderSort.Type,false)[2].Name=="beta.mkv","Commander extension sort");
    Check(CommanderLibrary.Parent(Path.GetPathRoot(commanderRoot.FullName)!)==null&&CommanderLibrary.Parent(dir.FullName)==commanderRoot.FullName,"Commander root and parent boundaries");
    Check(CommanderLibrary.List(commanderRoot.FullName,default,1).Limited,"Commander listing bound");
    Check(CommanderLibrary.List(dir.FullName,default).Entries.Single().Name=="nested.txt","Commander directory navigation");
    var listedFile=list.Entries.Single(x=>x.FullPath==aFile);
    Check(CommanderLibrary.CanOpenFile(listedFile)&&!CommanderLibrary.CanOpenFile(listedFile with {IsLink=true})&&!CommanderLibrary.CanOpenFile(list.Entries.Single(x=>x.IsFolder)),"Commander explicit regular-file opening only");
    File.Delete(aFile);
    Check(!CommanderLibrary.CanOpenFile(listedFile),"Commander revalidate missing file");
    using var canceled=new CancellationTokenSource();canceled.Cancel();
    try{CommanderLibrary.List(commanderRoot.FullName,canceled.Token);throw new Exception("Cancellation ignored");}
    catch(OperationCanceledException){Check(true,"Commander cancellation");}
    try{CommanderLibrary.List(Path.Combine(commanderRoot.FullName,"absent"),default);throw new Exception("Missing folder accepted");}
    catch(IOException){Check(true,"Commander inaccessible folder distinct from empty");}
    var statePath=Path.Combine(commanderRoot.FullName,"locations.json");
    var state=new CommanderLocations(commanderRoot.FullName,dir.FullName);
    CommanderLibrary.Save(statePath,state);
    Check(CommanderLibrary.Read(statePath,dir.FullName)==state,"Commander independent pane locations persisted");
    File.WriteAllText(statePath,"{broken");
    try{CommanderLibrary.Read(statePath,dir.FullName);throw new Exception("Malformed state accepted");}
    catch(System.Text.Json.JsonException){Check(File.ReadAllText(statePath)=="{broken","Commander malformed settings preserved");}
}
finally{commanderRoot.Delete(true);}

var transferRoot=Directory.CreateTempSubdirectory("nebula-transfer-");
try
{
    var sourceDir=transferRoot.CreateSubdirectory("source");
    var targetDir=transferRoot.CreateSubdirectory("target");
    var folder=sourceDir.CreateSubdirectory("Album");
    var one=Path.Combine(sourceDir.FullName,"one.txt");
    var nested=Path.Combine(folder.FullName,"nested.txt");
    File.WriteAllText(one,"one");File.WriteAllText(nested,"nested");
    // Fix synthetic metadata after writing all files so Windows lazy timestamp updates
    // do not make a freshly created directory appear changed during unrelated tests.
    var fixedTime=new DateTime(2020,1,2,3,4,0,DateTimeKind.Utc);
    File.SetLastWriteTimeUtc(one,fixedTime);File.SetLastWriteTimeUtc(nested,fixedTime);
    Directory.SetLastWriteTimeUtc(folder.FullName,fixedTime);
    Check(new[]{"..","../escape","a/b","a\\b","C:evil","NUL.txt","COM1","LPT².log","name.","name ","a\0b"}.All(n=>!CommanderFileOperations.ValidName(n))
       &&CommanderFileOperations.ValidName("Grüße 2026.txt"),"Commander invalid Windows names and reserved devices");
    var items=CommanderLibrary.List(sourceDir.FullName,default).Entries;
    var file=items.Single(e=>!e.IsFolder);
    var dir=items.Single(e=>e.IsFolder);
    CommanderFileOperations.CreateFolder(targetDir.FullName,"New",default);
    Check(Directory.Exists(Path.Combine(targetDir.FullName,"New")),"Commander new folder exclusive creation");
    try{CommanderFileOperations.CreateFolder(targetDir.FullName,"new",default);throw new Exception("Collision accepted");}
    catch(IOException){Check(Directory.Exists(Path.Combine(targetDir.FullName,"New")),"Commander case-insensitive new folder collision");}
    CommanderFileOperations.Rename(sourceDir.FullName,file,"renamed.txt",default);
    string renamed=Path.Combine(sourceDir.FullName,"renamed.txt");
    Check(!File.Exists(one)&&File.ReadAllText(renamed)=="one","Commander rename regular file");
    items=CommanderLibrary.List(sourceDir.FullName,default).Entries;
    file=items.Single(e=>!e.IsFolder);dir=items.Single(e=>e.IsFolder);
    try{CommanderFileOperations.Rename(sourceDir.FullName,file,"Album",default);throw new Exception("Rename conflict accepted");}
    catch(IOException){Check(File.ReadAllText(renamed)=="one"&&Directory.Exists(folder.FullName),"Commander rename target collision preserves source");}
    try{CommanderFileOperations.Prepare(sourceDir.FullName,folder.FullName,[dir],default);throw new Exception("Self copy accepted");}
    catch(IOException){Check(File.ReadAllText(nested)=="nested","Commander reject copy into itself");}
    try{CommanderFileOperations.Prepare(sourceDir.FullName,sourceDir.FullName,[file],default);throw new Exception("Same folder accepted");}
    catch(IOException){Check(true,"Commander reject identical source and target");}
    try{CommanderFileOperations.Prepare(sourceDir.FullName,targetDir.FullName,[file with{IsLink=true}],default);throw new Exception("Link accepted");}
    catch(IOException){Check(true,"Commander reject selected links");}
    File.WriteAllText(Path.Combine(targetDir.FullName,"RENAMED.txt"),"existing");
    try{CommanderFileOperations.Prepare(sourceDir.FullName,targetDir.FullName,[file,dir],default);throw new Exception("Copy collision accepted");}
    catch(IOException){Check(File.ReadAllText(Path.Combine(targetDir.FullName,"RENAMED.txt"))=="existing"&&!Directory.Exists(Path.Combine(targetDir.FullName,"Album")),"Commander preflight conflict keeps target and source");}
    File.Delete(Path.Combine(targetDir.FullName,"RENAMED.txt"));
    // Verify that the exact directory timestamp check is still enforced.
    Directory.SetLastWriteTimeUtc(folder.FullName,fixedTime.AddDays(1));
    try{CommanderFileOperations.Prepare(sourceDir.FullName,targetDir.FullName,[dir],default);throw new Exception("Stale directory accepted");}
    catch(IOException){Check(File.ReadAllText(nested)=="nested","Commander refreshed listing still rejects changed directory metadata");}
    items=CommanderLibrary.List(sourceDir.FullName,default).Entries;
    file=items.Single(e=>!e.IsFolder);dir=items.Single(e=>e.IsFolder);
    var plan=CommanderFileOperations.Prepare(sourceDir.FullName,targetDir.FullName,[file,dir],default);
    using(var cancel=new CancellationTokenSource())
    {
        try{CommanderFileOperations.Copy(plan,cancel.Token,(done,total)=>cancel.Cancel());throw new Exception("Copy not cancelled");}
        catch(CommanderCopyException ex){Check(ex.Published==0&&ex.Leftover==null&&File.Exists(renamed)&&!File.Exists(Path.Combine(targetDir.FullName,"renamed.txt"))&&
            !Directory.EnumerateDirectories(targetDir.FullName,".nebula-copy-*").Any(),"Commander cancel cleans only staging and keeps originals");}
    }
    Check(CommanderFileOperations.Copy(plan,default)==2,"Commander publish verified multi-selection");
    Check(File.ReadAllText(Path.Combine(targetDir.FullName,"renamed.txt"))=="one"&&
          File.ReadAllText(Path.Combine(targetDir.FullName,"Album","nested.txt"))=="nested"&&File.Exists(renamed)&&File.Exists(nested),
          "Commander copy nested data and retain originals");
    CommanderFileOperations.VerifyPublished(plan,default);
    File.WriteAllText(Path.Combine(targetDir.FullName,"renamed.txt"),"two");
    try{CommanderFileOperations.VerifyPublished(plan,default);throw new Exception("Tampered copy accepted");}
    catch(IOException){Check(File.ReadAllText(renamed)=="one","Commander verify catches changed published content");}
    var other=transferRoot.CreateSubdirectory("other");
    var stale=CommanderFileOperations.Prepare(sourceDir.FullName,other.FullName,[file],default);
    File.WriteAllText(renamed,"changed length");
    try{CommanderFileOperations.Copy(stale,default);throw new Exception("Stale source accepted");}
    catch(IOException){Check(File.ReadAllText(renamed)=="changed length"&&!Directory.EnumerateFileSystemEntries(other.FullName).Any(),
        "Commander source change before transfer preserves all files");}
}
finally{transferRoot.Delete(true);}

var removalRoot=Directory.CreateTempSubdirectory("nebula-removal-");
try
{
    var sourceDir=removalRoot.CreateSubdirectory("source");
    var targetDir=removalRoot.CreateSubdirectory("target");
    var first=Path.Combine(sourceDir.FullName,"one.txt");
    var second=sourceDir.CreateSubdirectory("Two");
    File.WriteAllText(first,"one");File.WriteAllText(Path.Combine(second.FullName,"two.txt"),"two");
    var fixedTime=new DateTime(2020,1,2,3,4,0,DateTimeKind.Utc);
    File.SetLastWriteTimeUtc(first,fixedTime);File.SetLastWriteTimeUtc(Path.Combine(second.FullName,"two.txt"),fixedTime);Directory.SetLastWriteTimeUtc(second.FullName,fixedTime);
    var selection=CommanderLibrary.List(sourceDir.FullName,default).Entries.ToArray();
    var removal=CommanderFileOperations.PrepareRemoval(sourceDir.FullName,selection,default);
    Check(removal.Roots.Count==2&&removal.Roots.Sum(r=>r.Nodes.Count)==3,"Commander removal snapshot of exact selected roots");
    try{CommanderFileOperations.PrepareRemoval(sourceDir.FullName,[selection[0] with{IsParent=true}],default);throw new Exception("Parent deletion accepted");}
    catch(IOException){Check(true,"Commander removal rejects parent navigation");}
    try{CommanderFileOperations.PrepareRemoval(sourceDir.FullName,[selection[0] with{IsLink=true}],default);throw new Exception("Link deletion accepted");}
    catch(IOException){Check(true,"Commander removal rejects links");}
    var plan=CommanderFileOperations.Prepare(sourceDir.FullName,targetDir.FullName,selection,default);
    int invoked=0;
    CommanderRemovalOutcome MockRecycle(CommanderRemovalPlan r,CommanderCopyPlan p,CancellationToken cancel)
    {
        invoked++;
        Check(r.Roots.Count==2&&p.Roots.Count==2&&File.Exists(first)&&File.Exists(Path.Combine(targetDir.FullName,"one.txt")),"Commander move callback only receives verified full copy");
        return new(0,0,r.Roots.Count,"Synthetic callback: no removal.");
    }
    try{CommanderFileOperations.CompleteMove(plan,removal,default,MockRecycle);throw new Exception("Removal without copies accepted");}
    catch(IOException){Check(invoked==0&&File.Exists(first),"Commander move prevents removal before target copies");}
    CommanderFileOperations.Copy(plan,default);
    var result=CommanderFileOperations.CompleteMove(plan,removal,default,MockRecycle);
    Check(invoked==1&&result.Remaining==2&&!result.Complete&&File.Exists(first),"Commander partial removal result retains existing target copies");
    File.WriteAllText(Path.Combine(targetDir.FullName,"one.txt"),"bad");
    try{CommanderFileOperations.CompleteMove(plan,removal,default,MockRecycle);throw new Exception("Damaged target accepted");}
    catch(IOException){Check(invoked==1&&File.ReadAllText(first)=="one","Commander move refuses altered target before removal");}
    File.WriteAllText(Path.Combine(targetDir.FullName,"one.txt"),"one");
    using var cancelled=new CancellationTokenSource();cancelled.Cancel();
    try{CommanderFileOperations.CompleteMove(plan,removal,cancelled.Token,MockRecycle);throw new Exception("Cancelled move accepted");}
    catch(OperationCanceledException){Check(invoked==1&&File.Exists(first),"Commander cancelled move never removes sources");}
    File.WriteAllText(first,"changed");
    try{CommanderFileOperations.ValidateRemoval(removal,default);throw new Exception("Stale removal accepted");}
    catch(IOException){Check(File.ReadAllText(first)=="changed","Commander removal refuses stale source");}
    Check(!CommanderFileOperations.RecycleAllowed(0,true,false)&&!CommanderFileOperations.RecycleAllowed(0x80,false,false)&&
        !CommanderFileOperations.RecycleAllowed(0x80,true,true)&&CommanderFileOperations.RecycleAllowed(0x80,true,false),
        "Commander shell veto missing recycle flag, wrong item, cancellation");
    Check(new CommanderRemovalOutcome(2,2,0,null).Complete&&!new CommanderRemovalOutcome(1,2,0,null).Complete&&
        !new CommanderRemovalOutcome(1,1,1,"cancelled").Complete,
        "Commander only confirmed full recycle is complete");
}
finally{removalRoot.Delete(true);}

var zipRoot=Directory.CreateTempSubdirectory("nebula-zip-");
try
{
    var sourceDir=zipRoot.CreateSubdirectory("source");
    var targetDir=zipRoot.CreateSubdirectory("target");
    var folder=sourceDir.CreateSubdirectory("Folder");
    folder.CreateSubdirectory("Empty");
    File.WriteAllText(Path.Combine(folder.FullName,"data.txt"),"unique zip payload 123");
    File.WriteAllBytes(Path.Combine(sourceDir.FullName,"zero.dat"),[]);
    var fixedTime=new DateTime(2020,1,2,3,4,0,DateTimeKind.Utc);
    File.SetLastWriteTimeUtc(Path.Combine(folder.FullName,"data.txt"),fixedTime);File.SetLastWriteTimeUtc(Path.Combine(sourceDir.FullName,"zero.dat"),fixedTime);
    Directory.SetLastWriteTimeUtc(Path.Combine(folder.FullName,"Empty"),fixedTime);Directory.SetLastWriteTimeUtc(folder.FullName,fixedTime);
    var selected=CommanderLibrary.List(sourceDir.FullName,default).Entries;
    var plan=CommanderFileOperations.PrepareArchive(sourceDir.FullName,selected,default);
    Check(CommanderZip.Create(plan,targetDir.FullName,"sample",0,default)==4,"Commander ZIP pack regular files, empty file and directory");
    CommanderEntry Find(string name)=>CommanderLibrary.List(targetDir.FullName,default).Entries.Single(e=>e.Name==name);
    string sample=Path.Combine(targetDir.FullName,"sample.zip");
    Check(CommanderZip.Extract(targetDir.FullName,Find("sample.zip"),targetDir.FullName,"Extracted",default)==4&&
        File.ReadAllText(Path.Combine(targetDir.FullName,"Extracted","Folder","data.txt"))=="unique zip payload 123"&&
        File.Exists(Path.Combine(targetDir.FullName,"Extracted","zero.dat"))&&Directory.Exists(Path.Combine(targetDir.FullName,"Extracted","Folder","Empty")),
        "Commander ZIP roundtrip including empty items");
    try{CommanderZip.Create(plan,targetDir.FullName,"SAMPLE.ZIP",5,default);throw new Exception("Archive collision allowed");}
    catch(IOException){Check(File.Exists(sample)&&File.Exists(Path.Combine(folder.FullName,"data.txt")),"Commander ZIP pack never overwrite existing archive");}
    try{CommanderZip.Extract(targetDir.FullName,Find("sample.zip"),targetDir.FullName,"EXTRACTED",default);throw new Exception("Extraction collision allowed");}
    catch(IOException){Check(File.ReadAllText(Path.Combine(targetDir.FullName,"Extracted","Folder","data.txt"))=="unique zip payload 123","Commander ZIP extraction no merge or overwrite");}
    try{CommanderZip.Create(plan,folder.FullName,"inside",5,default);throw new Exception("Nested archive target accepted");}
    catch(IOException){Check(!File.Exists(Path.Combine(folder.FullName,"inside.zip")),"Commander ZIP rejects target inside selected folder");}
    void Fixture(string file,params (string Name,string Data,int Attributes)[] entries)
    {
        using var output=File.Create(Path.Combine(targetDir.FullName,file));
        using var zip=new System.IO.Compression.ZipArchive(output,System.IO.Compression.ZipArchiveMode.Create);
        foreach(var item in entries)
        {
            var e=zip.CreateEntry(item.Name,System.IO.Compression.CompressionLevel.NoCompression);e.ExternalAttributes=item.Attributes;
            using var w=new StreamWriter(e.Open());w.Write(item.Data);
        }
    }
    void Reject(string name,string label)
    {
        string output="reject-"+Path.GetFileNameWithoutExtension(name);
        try{CommanderZip.Extract(targetDir.FullName,Find(name),targetDir.FullName,output,default);throw new Exception("Malicious ZIP accepted: "+name);}
        catch(Exception ex) when(ex is IOException or InvalidDataException)
        {Check(!Directory.Exists(Path.Combine(targetDir.FullName,output))&&File.Exists(Path.Combine(targetDir.FullName,name))&&
            !Directory.EnumerateDirectories(targetDir.FullName,".nebula-unzip-*").Any(),label);}
    }
    Fixture("traversal.zip",("../escape.txt","bad",0));
    Reject("traversal.zip","Commander ZIP traversal rejected before output");
    Check(!File.Exists(Path.Combine(targetDir.FullName,"escape.txt"))&&!File.Exists(Path.Combine(zipRoot.FullName,"escape.txt")),"Commander ZIP traversal cannot escape");
    Fixture("device.zip",("C:/bad.txt","bad",0));
    Reject("device.zip","Commander ZIP drive paths rejected");
    Fixture("ads.zip",("file.txt:stream","bad",0));
    Reject("ads.zip","Commander ZIP ADS rejected");
    Fixture("link.zip",("link","target",unchecked((int)0xa0000000)));
    Reject("link.zip","Commander ZIP symlink metadata rejected");
    Fixture("case.zip",("A/data","one",0),("a/other","two",0));
    Reject("case.zip","Commander ZIP case-colliding implicit parents rejected");
    Fixture("duplicate.zip",("file","first",0),("file","second",0));
    Reject("duplicate.zip","Commander ZIP duplicate entries rejected");
    Fixture("prefix.zip",("file","first",0),("file/sub","second",0));
    Reject("prefix.zip","Commander ZIP file-directory collision rejected");
    int Signature(byte[] b,uint sig)
    {
        for(int i=0;i<=b.Length-4;i++)if(System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i,4))==sig)return i;
        throw new Exception("Synthetic ZIP signature missing.");
    }
    Fixture("encrypted.zip",("data","secret",0));
    var encrypted=File.ReadAllBytes(Path.Combine(targetDir.FullName,"encrypted.zip"));
    int central=Signature(encrypted,0x02014b50);encrypted[central+8]|=1;
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"encrypted.zip"),encrypted);
    Reject("encrypted.zip","Commander ZIP encrypted header rejected");
    Fixture("bomb.zip",("data","small",0));
    var bomb=File.ReadAllBytes(Path.Combine(targetDir.FullName,"bomb.zip"));
    central=Signature(bomb,0x02014b50);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bomb.AsSpan(central+24,4),70*1024*1024);
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"bomb.zip"),bomb);
    Reject("bomb.zip","Commander ZIP expansion limit before output");
    Fixture("crc.zip",("data","CRC payload unique",0));
    var bad=File.ReadAllBytes(Path.Combine(targetDir.FullName,"crc.zip"));
    int local=Signature(bad,0x04034b50);
    int data=local+30+System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bad.AsSpan(local+26,2))+
        System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bad.AsSpan(local+28,2));
    bad[data]^=1;File.WriteAllBytes(Path.Combine(targetDir.FullName,"crc.zip"),bad);
    Reject("crc.zip","Commander ZIP CRC mismatch rolls back staging");
    // A small synthetic ZIP64 end record exercises the same offset/count logic
    // without creating multi-gigabyte test data.
    var classic=File.ReadAllBytes(sample);
    int classicEnd=Signature(classic,0x06054b50);
    var zip64Bytes=new byte[classic.Length+76];
    Buffer.BlockCopy(classic,0,zip64Bytes,0,classicEnd);
    void W16(int offset,ushort value)=>System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(zip64Bytes.AsSpan(offset,2),value);
    void W32(int offset,uint value)=>System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(zip64Bytes.AsSpan(offset,4),value);
    void W64(int offset,ulong value)=>System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(zip64Bytes.AsSpan(offset,8),value);
    W32(classicEnd,0x06064b50);W64(classicEnd+4,44);W16(classicEnd+12,45);W16(classicEnd+14,45);
    ushort entryCount=System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(classic.AsSpan(classicEnd+10,2));
    W64(classicEnd+24,entryCount);W64(classicEnd+32,entryCount);
    W64(classicEnd+40,System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(classic.AsSpan(classicEnd+12,4)));
    W64(classicEnd+48,System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(classic.AsSpan(classicEnd+16,4)));
    int locator=classicEnd+56;W32(locator,0x07064b50);W64(locator+8,(ulong)classicEnd);W32(locator+16,1);
    int end64=locator+20;Buffer.BlockCopy(classic,classicEnd,zip64Bytes,end64,classic.Length-classicEnd);
    W16(end64+8,65535);W16(end64+10,65535);W32(end64+12,uint.MaxValue);W32(end64+16,uint.MaxValue);
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"zip64.zip"),zip64Bytes);
    Check(CommanderZip.Extract(targetDir.FullName,Find("zip64.zip"),targetDir.FullName,"Zip64Extract",default)==4,
        "Commander ZIP64 single-volume synthetic end record");
    using(var packCancel=new CancellationTokenSource())
    {
        try{CommanderZip.Create(plan,targetDir.FullName,"CancelledPack",5,packCancel.Token,(done,total)=>packCancel.Cancel());throw new Exception("Pack cancellation ignored");}
        catch(CommanderArchiveException ex){Check(ex.Temporary==null&&!File.Exists(Path.Combine(targetDir.FullName,"CancelledPack.zip"))&&
            !Directory.EnumerateFiles(targetDir.FullName,".nebula-zip-*").Any()&&File.Exists(Path.Combine(folder.FullName,"data.txt")),"Commander ZIP cancelled packing removes only temporary archive");}
    }
    var countBad=File.ReadAllBytes(sample);
    int eocd=Signature(countBad,0x06054b50);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(countBad.AsSpan(eocd+8,2),1);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(countBad.AsSpan(eocd+10,2),1);
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"count.zip"),countBad);
    Reject("count.zip","Commander ZIP forged central entry count rejected");
    using var cancel=new CancellationTokenSource();
    try{CommanderZip.Extract(targetDir.FullName,Find("sample.zip"),targetDir.FullName,"CancelledZip",cancel.Token,(done,total)=>cancel.Cancel());throw new Exception("ZIP cancel ignored");}
    catch(CommanderArchiveException ex){Check(ex.Temporary==null&&!Directory.Exists(Path.Combine(targetDir.FullName,"CancelledZip"))&&File.Exists(sample),"Commander ZIP cancellation rolls back staging");}
}
finally{zipRoot.Delete(true);}

var aesRoot=Directory.CreateTempSubdirectory("nebula-aes-zip-");
try
{
    var sourceDir=aesRoot.CreateSubdirectory("source");
    var targetDir=aesRoot.CreateSubdirectory("target");
    var folder=sourceDir.CreateSubdirectory("Folder");
    folder.CreateSubdirectory("Empty");
    File.WriteAllText(Path.Combine(folder.FullName,"data.txt"),"AES ZIP test data 0123456789");
    File.WriteAllBytes(Path.Combine(sourceDir.FullName,"empty.dat"),[]);
    var fixedTime=new DateTime(2020,1,2,3,4,0,DateTimeKind.Utc);
    File.SetLastWriteTimeUtc(Path.Combine(folder.FullName,"data.txt"),fixedTime);File.SetLastWriteTimeUtc(Path.Combine(sourceDir.FullName,"empty.dat"),fixedTime);
    Directory.SetLastWriteTimeUtc(Path.Combine(folder.FullName,"Empty"),fixedTime);Directory.SetLastWriteTimeUtc(folder.FullName,fixedTime);
    const string password="Synthetic-Ünicode-123!";
    var selected=CommanderLibrary.List(sourceDir.FullName,default).Entries;
    var plan=CommanderFileOperations.PrepareArchive(sourceDir.FullName,selected,default);
    Check(CommanderAesZip.Create(plan,targetDir.FullName,"secure",5,password,default)==4,"Commander AES-256 ZIP creates encrypted regular and empty files");
    CommanderEntry Find(string name)=>CommanderLibrary.List(targetDir.FullName,default).Entries.Single(e=>e.Name==name);
    string archive=Path.Combine(targetDir.FullName,"secure.zip");
    using(var zip=new ICSharpCode.SharpZipLib.Zip.ZipFile(archive))
    {
        Check(zip.Cast<ICSharpCode.SharpZipLib.Zip.ZipEntry>().Where(e=>e.IsFile).All(e=>e.IsCrypted&&e.AESKeySize==256),"Commander AES ZIP no silent plain-file fallback");
    }
    Check(CommanderAesZip.Extract(targetDir.FullName,Find("secure.zip"),targetDir.FullName,"Extracted",password,default)==4&&
        File.ReadAllText(Path.Combine(targetDir.FullName,"Extracted","Folder","data.txt"))=="AES ZIP test data 0123456789"&&
        new FileInfo(Path.Combine(targetDir.FullName,"Extracted","empty.dat")).Length==0&&Directory.Exists(Path.Combine(targetDir.FullName,"Extracted","Folder","Empty")),
        "Commander AES ZIP Unicode password roundtrip");
    try{CommanderAesZip.Extract(targetDir.FullName,Find("secure.zip"),targetDir.FullName,"Wrong","wrong",default);throw new Exception("Wrong password accepted");}
    catch(InvalidDataException){Check(!Directory.Exists(Path.Combine(targetDir.FullName,"Wrong"))&&!Directory.EnumerateDirectories(targetDir.FullName,".nebula-aes-unzip-*").Any(),"Commander AES wrong password rejected before output");}
    try{CommanderZip.Extract(targetDir.FullName,Find("secure.zip"),targetDir.FullName,"NoPassword",default);throw new Exception("Encrypted ZIP accepted without password");}
    catch(InvalidDataException){Check(!Directory.Exists(Path.Combine(targetDir.FullName,"NoPassword")),"Commander password required for AES archive");}
    byte[] changed=File.ReadAllBytes(archive);
    using(var zip=new ICSharpCode.SharpZipLib.Zip.ZipFile(archive))
    {
        var entry=zip.Cast<ICSharpCode.SharpZipLib.Zip.ZipEntry>().First(e=>e.IsFile&&e.Size>0);
        int local=checked((int)entry.Offset);
        int startData=local+30+System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(changed.AsSpan(local+26,2))+
            System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(changed.AsSpan(local+28,2));
        changed[checked(startData+(int)entry.CompressedSize-1)]^=1; // corrupt the stored 10-byte authenticator
    }
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"tampered.zip"),changed);
    try{CommanderAesZip.Extract(targetDir.FullName,Find("tampered.zip"),targetDir.FullName,"Tampered",password,default);throw new Exception("Invalid authenticator accepted");}
    catch(InvalidDataException){Check(!Directory.Exists(Path.Combine(targetDir.FullName,"Tampered"))&&File.Exists(archive),"Commander AES ZIP MAC failure rejected before output");}
    try{CommanderAesZip.Create(plan,targetDir.FullName,"SECURE.ZIP",1,password,default);throw new Exception("AES archive overwritten");}
    catch(IOException){Check(File.Exists(archive)&&File.Exists(Path.Combine(folder.FullName,"data.txt")),"Commander AES ZIP existing destination preserved");}
    using var cancel=new CancellationTokenSource();
    try{CommanderAesZip.Extract(targetDir.FullName,Find("secure.zip"),targetDir.FullName,"Cancelled",password,cancel.Token,(done,total)=>cancel.Cancel());throw new Exception("AES cancellation ignored");}
    catch(CommanderArchiveException ex){Check(ex.Temporary==null&&!Directory.Exists(Path.Combine(targetDir.FullName,"Cancelled"))&&File.Exists(archive),"Commander AES ZIP rollback on cancellation");}
    using var packCancel=new CancellationTokenSource();
    try{CommanderAesZip.Create(plan,targetDir.FullName,"CancelledPack",5,password,packCancel.Token,(done,total)=>packCancel.Cancel());throw new Exception("AES pack cancellation ignored");}
    catch(CommanderArchiveException ex){Check(ex.Temporary==null&&!File.Exists(Path.Combine(targetDir.FullName,"CancelledPack.zip"))&&File.Exists(Path.Combine(folder.FullName,"data.txt")),"Commander AES ZIP cancelled packing preserves originals");}
    // Plain archive with a provided password must not masquerade as authenticated encrypted content.
    CommanderZip.Create(plan,targetDir.FullName,"plain",0,default);
    try{CommanderAesZip.Extract(targetDir.FullName,Find("plain.zip"),targetDir.FullName,"PlainAsEncrypted",password,default);throw new Exception("Plain archive accepted as AES");}
    catch(InvalidDataException){Check(!Directory.Exists(Path.Combine(targetDir.FullName,"PlainAsEncrypted")),"Commander AES mode does not silently treat plain ZIP as encrypted");}
}
finally{aesRoot.Delete(true);}

var otherArchiveRoot=Directory.CreateTempSubdirectory("nebula-7z-rar-");
try
{
    var sourceDir=otherArchiveRoot.CreateSubdirectory("source");
    var targetDir=otherArchiveRoot.CreateSubdirectory("target");
    var folder=sourceDir.CreateSubdirectory("Nested");
    folder.CreateSubdirectory("Empty");
    File.WriteAllText(Path.Combine(folder.FullName,"one.txt"),"Test data for seven zip.");
    File.WriteAllBytes(Path.Combine(sourceDir.FullName,"zero.dat"),[]);
    var fixedTime=new DateTime(2020,1,2,3,4,0,DateTimeKind.Utc);
    File.SetLastWriteTimeUtc(Path.Combine(folder.FullName,"one.txt"),fixedTime);File.SetLastWriteTimeUtc(Path.Combine(sourceDir.FullName,"zero.dat"),fixedTime);
    Directory.SetLastWriteTimeUtc(Path.Combine(folder.FullName,"Empty"),fixedTime);Directory.SetLastWriteTimeUtc(folder.FullName,fixedTime);
    var selected=CommanderLibrary.List(sourceDir.FullName,default).Entries;
    var plan=CommanderFileOperations.PrepareArchive(sourceDir.FullName,selected,default);
    CommanderEntry Find(string name)=>CommanderLibrary.List(targetDir.FullName,default).Entries.Single(e=>e.Name==name);
    Check(CommanderOtherArchives.CreateSevenZip(plan,targetDir.FullName,"sample",5,default)==4,"Commander 7z LZMA2 create and verify empty items");
    Check(CommanderOtherArchives.Extract(targetDir.FullName,Find("sample.7z"),targetDir.FullName,"Extracted","",default)==4&&
        File.ReadAllText(Path.Combine(targetDir.FullName,"Extracted","Nested","one.txt"))=="Test data for seven zip."&&
        Directory.Exists(Path.Combine(targetDir.FullName,"Extracted","Nested","Empty"))&&
        new FileInfo(Path.Combine(targetDir.FullName,"Extracted","zero.dat")).Length==0,"Commander 7z extract roundtrip");
    void SevenFixture(string name,string entry,bool compressedHeader)
    {
        using var output=File.Create(Path.Combine(targetDir.FullName,name));
        using var writer=new SharpCompress.Writers.SevenZip.SevenZipWriter(output,
            new SharpCompress.Writers.SevenZip.SevenZipWriterOptions{LeaveStreamOpen=true,CompressHeader=compressedHeader});
        using var data=new MemoryStream(System.Text.Encoding.UTF8.GetBytes("safe fixture"));
        writer.Write(entry,data,fixedTime);
    }
    SevenFixture("encoded.7z","folder/data.txt",true);
    Check(CommanderOtherArchives.Extract(targetDir.FullName,Find("encoded.7z"),targetDir.FullName,"Encoded","",default)==1&&
        File.ReadAllText(Path.Combine(targetDir.FullName,"Encoded","folder","data.txt"))=="safe fixture","Commander 7z bounded ordinary compressed metadata");
    SevenFixture("badpath.7z","../escape.txt",false);
    try{CommanderOtherArchives.Extract(targetDir.FullName,Find("badpath.7z"),targetDir.FullName,"BadPath","",default);throw new Exception("7z traversal accepted");}
    catch(InvalidDataException){Check(!Directory.Exists(Path.Combine(targetDir.FullName,"BadPath"))&&!File.Exists(Path.Combine(targetDir.FullName,"escape.txt")),"Commander 7z unsafe path rejected before output");}
    var badHeader=File.ReadAllBytes(Path.Combine(targetDir.FullName,"sample.7z"));
    System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(badHeader.AsSpan(20,8),long.MaxValue);
    uint headerCrc=CommanderZip.Transfer(new MemoryStream(badHeader.AsSpan(12,20).ToArray()),Stream.Null,20,default);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(badHeader.AsSpan(8,4),headerCrc);
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"oversized.7z"),badHeader);
    try{CommanderOtherArchives.Extract(targetDir.FullName,Find("oversized.7z"),targetDir.FullName,"Huge","",default);throw new Exception("Huge metadata accepted");}
    catch(InvalidDataException){Check(!Directory.Exists(Path.Combine(targetDir.FullName,"Huge")),"Commander 7z oversized metadata rejected before allocation");}
    using(var cancelled=new CancellationTokenSource())
    {
        try{CommanderOtherArchives.Extract(targetDir.FullName,Find("sample.7z"),targetDir.FullName,"Cancel7z","",cancelled.Token,(done,total)=>cancelled.Cancel());throw new Exception("7z cancellation ignored");}
        catch(CommanderArchiveException ex){Check(ex.Temporary==null&&!Directory.Exists(Path.Combine(targetDir.FullName,"Cancel7z")),"Commander 7z cancellation removes staging");}
    }
    // Synthetic single-volume RAR4 stored entry; no copyrighted fixtures or RAR writer dependency.
    byte[] RarFixture(string name,string message,bool corrupt)
    {
        using var output=new MemoryStream();
        output.Write(new byte[]{0x52,0x61,0x72,0x21,0x1a,0x07,0});
        void Header(byte type,ushort flags,byte[] tail)
        {
            using var body=new MemoryStream();
            using(var w=new BinaryWriter(body,System.Text.Encoding.UTF8,true)){w.Write(type);w.Write(flags);w.Write((ushort)(7+tail.Length));w.Write(tail);}
            var bytes=body.ToArray();uint crc=CommanderZip.Transfer(new MemoryStream(bytes),Stream.Null,bytes.Length,default);
            using var header=new BinaryWriter(output,System.Text.Encoding.UTF8,true);header.Write((ushort)crc);header.Write(bytes);
        }
        Header(0x73,0,new byte[6]);
        byte[] bytes=System.Text.Encoding.UTF8.GetBytes(message),nameBytes=System.Text.Encoding.ASCII.GetBytes(name);
        uint fileCrc=CommanderZip.Transfer(new MemoryStream(bytes),Stream.Null,bytes.Length,default);
        using var meta=new MemoryStream();
        using(var w=new BinaryWriter(meta,System.Text.Encoding.UTF8,true))
        {
            w.Write((uint)bytes.Length);w.Write((uint)bytes.Length);w.Write((byte)2);w.Write(fileCrc);
            w.Write((uint)0x50210000);w.Write((byte)20);w.Write((byte)0x30);w.Write((ushort)nameBytes.Length);w.Write((uint)0x20);w.Write(nameBytes);
        }
        Header(0x74,0x8000,meta.ToArray());if(corrupt)bytes[0]^=1;output.Write(bytes);
        Header(0x7b,0,[]);return output.ToArray();
    }
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"sample.rar"),RarFixture("note.txt","RAR stored sample",false));
    Check(CommanderOtherArchives.Extract(targetDir.FullName,Find("sample.rar"),targetDir.FullName,"RarExtract","",default)==1&&
        File.ReadAllText(Path.Combine(targetDir.FullName,"RarExtract","note.txt"))=="RAR stored sample","Commander RAR single-volume stored extraction");
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"bad.rar"),RarFixture("../escape.txt","RAR stored sample",false));
    try{CommanderOtherArchives.Extract(targetDir.FullName,Find("bad.rar"),targetDir.FullName,"RarBad","",default);throw new Exception("RAR traversal accepted");}
    catch(InvalidDataException){Check(!Directory.Exists(Path.Combine(targetDir.FullName,"RarBad"))&&!File.Exists(Path.Combine(targetDir.FullName,"escape.txt")),"Commander RAR traversal rejected");}
    File.WriteAllBytes(Path.Combine(targetDir.FullName,"corrupt.rar"),RarFixture("note.txt","RAR stored sample",true));
    try{CommanderOtherArchives.Extract(targetDir.FullName,Find("corrupt.rar"),targetDir.FullName,"RarCorrupt","",default);throw new Exception("RAR CRC accepted");}
    catch(CommanderArchiveException ex){Check(ex.Temporary==null&&!Directory.Exists(Path.Combine(targetDir.FullName,"RarCorrupt")),"Commander RAR CRC failure rolls back");}
}
finally{otherArchiveRoot.Delete(true);}


// Local synthetic bookshelf fixtures, no real books downloaded.
var ebookTestRoot=Directory.CreateTempSubdirectory("nebula-books-");
try
{
    var ebookDir=Path.Combine(ebookTestRoot.FullName,"library");
    var source=Path.Combine(ebookTestRoot.FullName,"Example.pdf");
    File.WriteAllText(source,"%PDF-1.7\nSynthetic fixture");
    var library=new EbookLibrary(ebookDir);
    var book=library.Import(source,default);
    Check(book.Title=="Example"&&book.Format=="PDF"&&File.ReadAllText(library.PathFor(book.Id))==File.ReadAllText(source),"eBook internal copy and title");
    Check(library.Import(source,default).Id==book.Id&&library.Books.Count==1,"eBook duplicate content does not overwrite");
    library.SetPosition(book.Id,12,5);
    library=new EbookLibrary(ebookDir);
    Check(library.Books.Single().Position==4&&EbookLibrary.ClampPosition(-8,5)==0,"eBook reading position persisted and clamped");
    var invalid=Path.Combine(ebookTestRoot.FullName,"bad.pdf");
    File.WriteAllText(invalid,"not a PDF");
    try{library.Import(invalid,default);throw new Exception("Invalid PDF accepted");}
    catch(InvalidDataException){Check(library.Books.Count==1&&!Directory.GetFiles(ebookDir,"*.tmp").Any(),"eBook invalid PDF rejected and staging removed");}
    using(var cancelled=new CancellationTokenSource())
    {
        cancelled.Cancel();
        try{library.Import(source,cancelled.Token);throw new Exception("Cancellation ignored");}
        catch(OperationCanceledException){Check(library.Books.Count==1&&!Directory.GetFiles(ebookDir,"*.tmp").Any(),"eBook cancellation preserves shelf");}
    }
    var epub=Path.Combine(ebookTestRoot.FullName,"Sample.epub");
    using(var archive=ZipFile.Open(epub,ZipArchiveMode.Create))
    {
        using(var writer=new StreamWriter(archive.CreateEntry("mimetype",CompressionLevel.NoCompression).Open(),new System.Text.UTF8Encoding(false)))writer.Write("application/epub+zip");
        using(var writer=new StreamWriter(archive.CreateEntry("META-INF/container.xml").Open()))writer.Write("<container/>");
    }
    var epubBook=library.Import(epub,default);
    Check(epubBook.Format=="EPUB"&&library.Books.Count==2,"eBook EPUB package signature accepted to shelf");
    var cover=Path.Combine(ebookTestRoot.FullName,"cover.png");
    File.WriteAllBytes(cover,new byte[]{137,80,78,71,13,10,26,10,1});
    library.SetCover(book.Id,cover,default);
    var copiedCover=library.CoverFor(book.Id)!;
    Check(copiedCover!=cover&&File.ReadAllBytes(copiedCover).SequenceEqual(File.ReadAllBytes(cover)),"eBook cover copied to owned path");
    library.ClearCover(book.Id);
    Check(library.CoverFor(book.Id)==null&&!File.Exists(copiedCover)&&File.Exists(cover),"eBook clear cover preserves source");
    string internalBook=library.PathFor(book.Id);
    library.Remove(book.Id);library=new EbookLibrary(ebookDir);
    Check(!File.Exists(internalBook)&&File.Exists(source)&&library.Books.Single().Id==epubBook.Id,"eBook removal preserves original file");
    var index=Path.Combine(ebookDir,"library.json");
    File.WriteAllText(index,File.ReadAllText(index).Replace(".epub","../outside.epub"));
    try{_ = new EbookLibrary(ebookDir);throw new Exception("Unsafe index accepted");}
    catch(InvalidDataException){Check(File.Exists(source)&&File.Exists(epub),"eBook malformed index rejected without touching original files");}
}
finally{ebookTestRoot.Delete(true);}


var epubTestRoot=Directory.CreateTempSubdirectory("nebula-epub-");
try
{
    var html="<html xmlns='http://www.w3.org/1999/xhtml'><head><title>Chapter One</title></head><body><h1>Heading</h1><p>Hello <strong>bold</strong> <em>italics</em>.</p><script>doNotRender()</script><img src='../Images/cover.png' alt='Cover'/><img src='https://invalid.example/image.png' alt='External image'/></body></html>";
    string MakeEpub(string name,string chapter,string? extraPath=null,bool encrypted=false,bool packageDtd=false)
    {
        string file=Path.Combine(epubTestRoot.FullName,name);
        using var zip=ZipFile.Open(file,ZipArchiveMode.Create);
        void Put(string p,string data,CompressionLevel level=CompressionLevel.Optimal)
        {
            using var writer=new StreamWriter(zip.CreateEntry(p,level).Open(),new System.Text.UTF8Encoding(false));writer.Write(data);
        }
        Put("mimetype","application/epub+zip",CompressionLevel.NoCompression);
        Put("META-INF/container.xml","<container xmlns='urn:oasis:names:tc:opendocument:xmlns:container'><rootfiles><rootfile full-path='OPS/package.opf'/></rootfiles></container>");
        Put("OPS/package.opf",(packageDtd?"<!DOCTYPE package [<!ENTITY x SYSTEM 'file:///hidden'>]>":"")+
            "<package xmlns='http://www.idpf.org/2007/opf'><metadata xmlns:dc='http://purl.org/dc/elements/1.1/'><dc:title>Fixture title</dc:title></metadata><manifest><item id='one' href='Text/ch%201.xhtml' media-type='application/xhtml+xml'/><item id='two' href='Text/ch2.xhtml' media-type='application/xhtml+xml'/><item id='cover' href='Images/cover.png' media-type='image/png' properties='cover-image'/></manifest><spine><itemref idref='one'/><itemref idref='two'/></spine></package>");
        Put("OPS/Text/ch 1.xhtml",chapter);Put("OPS/Text/ch2.xhtml","<html><body><p>Second chapter</p></body></html>");
        using(var cover=zip.CreateEntry("OPS/Images/cover.png").Open())cover.Write(new byte[]{137,80,78,71,13,10,26,10,1});
        if(extraPath!=null)Put(extraPath,"duplicate or unsafe");
        if(encrypted)Put("META-INF/encryption.xml","<encryption/>");
        return file;
    }
    string valid=MakeEpub("valid.epub",html);
    var package=EpubReader.Inspect(valid,default);
    Check(package.Title=="Fixture title"&&package.Chapters.SequenceEqual(new[]{"OPS/Text/ch 1.xhtml","OPS/Text/ch2.xhtml"})&&package.Cover=="OPS/Images/cover.png","EPUB package metadata and spine order");
    var chapter=EpubReader.Chapter(valid,package,0,default);
    var textBlocks=chapter.Blocks.SelectMany(b=>b.Text).ToArray();
    Check(chapter.Title=="Chapter One"&&chapter.Blocks[0].Heading==1&&textBlocks.Any(s=>s.Bold&&s.Text.Contains("bold"))&&textBlocks.Any(s=>s.Italic&&s.Text.Contains("italics")),"EPUB native paragraphs, heading and inline styles");
    Check(chapter.Blocks.Count(b=>b.Image!=null)==1&&textBlocks.Any(s=>s.Text.Contains("External image"))&&!textBlocks.Any(s=>s.Text.Contains("doNotRender")),"EPUB local image only, scripts ignored");
    Check(EpubReader.Chapter(valid,package,1,default).Blocks.SelectMany(b=>b.Text).Any(s=>s.Text=="Second chapter"),"EPUB chapter navigation on demand");
    var coverImage=EpubReader.Cover(valid,package,default);
    Check(coverImage?.Extension==".png"&&coverImage.Bytes.Length==9,"EPUB embedded cover bounded resource");
    var shelf=new EbookLibrary(Path.Combine(epubTestRoot.FullName,"reader"));
    var book=shelf.Import(valid,default);book=shelf.ApplyEpubMetadata(book.Id,package.Title,coverImage,default);
    string embedded=shelf.CoverFor(book.Id)!;
    var custom=Path.Combine(epubTestRoot.FullName,"custom.png");File.WriteAllBytes(custom,new byte[]{137,80,78,71,13,10,26,10,2});
    shelf.SetCover(book.Id,custom,default);var manual=shelf.CoverFor(book.Id);shelf.ClearCover(book.Id);
    Check(book.Title=="Fixture title"&&manual!=embedded&&shelf.CoverFor(book.Id)==embedded&&File.Exists(embedded),"EPUB custom cover fallback to embedded cover");
    shelf.SaveReaderSettings(new EpubSettings(500,"unknown",.4,90,"unknown"));
    shelf=new EbookLibrary(Path.Combine(epubTestRoot.FullName,"reader"));
    Check(shelf.ReaderSettings()==new EpubSettings(30,"Serif",1.2,14,"Sepia"),"EPUB reader settings preserved and clamped");
    try{EpubReader.Resolve("OPS/package.opf","../../outside");throw new Exception("Path escaped root");}
    catch(InvalidDataException){Check(EpubReader.Resolve("OPS/Text/ch.xhtml","../Images/cover.png")=="OPS/Images/cover.png","EPUB relative path containment");}
    try{EpubReader.Resolve("OPS/package.opf","%2fetc");throw new Exception("Encoded separator accepted");}
    catch(InvalidDataException){Check(true,"EPUB encoded separator rejected");}
    try{EpubReader.Inspect(MakeEpub("traversal.epub",html,"../outside"),default);throw new Exception("Traversal accepted");}
    catch(InvalidDataException){Check(true,"EPUB ZIP traversal rejected");}
    try{EpubReader.Inspect(MakeEpub("duplicate.epub",html,"OPS/TEXT/CH 1.XHTML"),default);throw new Exception("Duplicate accepted");}
    catch(InvalidDataException){Check(true,"EPUB case conflicting archive entry rejected");}
    try{EpubReader.Inspect(MakeEpub("encrypted.epub",html,encrypted:true),default);throw new Exception("Encryption accepted");}
    catch(InvalidDataException){Check(true,"EPUB DRM or obfuscation rejected");}
    try{EpubReader.Inspect(MakeEpub("doctype.epub",html,packageDtd:true),default);throw new Exception("OPF DTD allowed");}
    catch(System.Xml.XmlException){Check(true,"EPUB package DTD rejected");}
    string external=MakeEpub("external.epub","<!DOCTYPE html [<!ENTITY secret SYSTEM 'file:///not-allowed'>]><html><body><p>&secret;</p></body></html>");
    try{EpubReader.Chapter(external,EpubReader.Inspect(external,default),0,default);throw new Exception("Entity allowed");}
    catch(System.Xml.XmlException){Check(true,"EPUB XHTML external entity not expanded");}
    string oversized=MakeEpub("oversized.epub","<html><body><p>"+new string('x',2*1024*1024)+"</p></body></html>");
    try{EpubReader.Chapter(oversized,EpubReader.Inspect(oversized,default),0,default);throw new Exception("Oversized chapter accepted");}
    catch(InvalidDataException){Check(true,"EPUB chapter byte limit");}
    using(var cancelled=new CancellationTokenSource())
    {
        cancelled.Cancel();try{EpubReader.Chapter(valid,package,0,cancelled.Token);throw new Exception("EPUB cancellation ignored");}
        catch(OperationCanceledException){Check(true,"EPUB chapter cancellation");}
    }
    shelf.Remove(book.Id);Check(!File.Exists(embedded)&&File.Exists(valid)&&File.Exists(custom),"EPUB removal cleans embedded copy, original intact");
}
finally{epubTestRoot.Delete(true);}

var defaultWindow=new WindowPresentationState();
Check(!defaultWindow.FullScreen&&defaultWindow.WithApp(true).FullScreen,"window native normal or app fullscreen");
var appWindowMode=defaultWindow.WithApp(true);
Check(appWindowMode.WithVideo(true).WithVideo(false)==appWindowMode,"window app fullscreen survives DivX focus and exit");
Check(appWindowMode.WithBrowser(true).WithBrowser(false)==appWindowMode,"window app fullscreen survives browser media and exit");
Check(defaultWindow.WithLive(true).FullScreen&&defaultWindow.WithLive(true).FocusedMedia&&!defaultWindow.WithLive(true).WithLive(false).FullScreen,"live TV focused fullscreen returns to normal");
Check(defaultWindow.WithAudio(true).FullScreen&&defaultWindow.WithAudio(true).FocusedMedia&&appWindowMode.WithAudio(true).WithAudio(false)==appWindowMode,"audio cockpit fullscreen preserves app intent");
Check(!defaultWindow.WithApp(true).FocusedMedia&&!defaultWindow.WithLive(true).WithAudio(true).ExitAll().FocusedMedia,"focused chrome independent of app fullscreen and global exit");
Check(!defaultWindow.WithVideo(true).WithVideo(false).FullScreen&&!defaultWindow.WithBrowser(true).WithBrowser(false).FullScreen,"window media-only fullscreen returns to ordinary window");
Check(!appWindowMode.WithVideo(true).WithBrowser(true).ExitAll().FullScreen,"window global exit clears all fullscreen requests");
Check(WindowPresentationState.FitsWorkArea(-1700,50,1000,700,-1920,0,0,40,1920,1040),"window restore negative secondary-monitor coordinates");
Check(!WindowPresentationState.FitsWorkArea(-1700,50,2000,700,-1920,0,0,40,1920,1040)&&
    !WindowPresentationState.FitsWorkArea(10,10,0,500,0,0,0,0,1920,1080),"window unsafe saved bounds not restored");


// MobileRead synthetic HTML only. No requests/downloads in tests.
string CatalogRow(string title,string author,string genre,string link)=>$"<tr><td>{author}</td><td>Test</td><td>{title}</td><td>{genre}</td><td>Uploader</td><td>2020</td><td><a href='{link}'>ePub</a></td></tr>";
string catalogHtml="<table class='wikitable sortable'><tr><th>Title</th></tr>"+
    CatalogRow("Zwei &amp; Mehr","Autor B","Fiction","http://www.mobileread.com/forums/showthread.php?t=12&amp;s=abc")+
    CatalogRow("Alpha","Autor A","Science","https://www.mobileread.com/forums/showthread.php?t=13")+
    CatalogRow("Duplikat","Autor B","Fiction","https://mobileread.com/forums/showthread.php?t=12")+
    CatalogRow("Fremde Seite","Autor C","Science","https://evil.example/forums/showthread.php?t=14")+"</table>";
var mobileBooks=MobileReadCatalog.ParseCatalog(catalogHtml,default);
Check(mobileBooks.Count==2&&mobileBooks[0].Title=="Zwei & Mehr"&&mobileBooks[0].Thread.Scheme=="https"&&mobileBooks[0].Thread.Query=="?t=12","MobileRead catalog parse, normalized HTTPS thread and dedup");
Check(MobileReadCatalog.Filter(mobileBooks,null,null,MobileReadSort.Author)[0].Title=="Alpha"&&
    MobileReadCatalog.Filter(mobileBooks,"Mehr","Fiction",MobileReadSort.TitleAscending).Count==1&&
    MobileReadCatalog.Filter(mobileBooks,"Mehr","Science",MobileReadSort.TitleAscending).Count==0,"MobileRead sorting and genre/title filtering");
var thread=mobileBooks[0].Thread;
Check(MobileReadCatalog.ThreadUri(MobileReadCatalog.Source,"https://www.mobileread.com.evil.example/forums/showthread.php?t=12")==null&&
    MobileReadCatalog.ThreadUri(MobileReadCatalog.Source,"https://user@www.mobileread.com/forums/showthread.php?t=12")==null&&
    MobileReadCatalog.ThreadUri(MobileReadCatalog.Source,"https://www.mobileread.com:8080/forums/showthread.php?t=12")==null&&
    MobileReadCatalog.ThreadUri(MobileReadCatalog.Source,"https://www.mobileread.com/forums/showthread.php?t=12&t=13")==null,"MobileRead hostile host, credentials, port and ambiguous ID refused");
Check(MobileReadCatalog.AttachmentUri(thread,"attachment.php?attachmentid=42&amp;d=123&amp;s=ignore")?.AbsoluteUri=="https://www.mobileread.com/forums/attachment.php?attachmentid=42&d=123"&&
    MobileReadCatalog.AttachmentUri(thread,"https://evil.example/attachment.php?attachmentid=42")==null,"MobileRead local attachment URL normalized");
Func<Uri,Uri?> threadCanon=u=>MobileReadCatalog.ThreadUri(MobileReadCatalog.Source,u.AbsoluteUri);
Check(MobileReadCatalog.SameTarget(new Uri("https://mobileread.com/forums/showthread.php?t=12"),thread,threadCanon)&&
    !MobileReadCatalog.SameTarget(new Uri("https://mobileread.com/forums/showthread.php?t=13"),thread,threadCanon)&&
    !MobileReadCatalog.SameTarget(new Uri("http://www.mobileread.com/forums/showthread.php?t=12"),thread,threadCanon),"MobileRead redirect cannot change resource ID or downgrade HTTPS");
string validPost="<table id='post123'><tr><td id='td_post_123'><div id='post_message_123'>Fixture: public domain, check local rights.</div>"+
    "<fieldset class='fieldset'><legend>Attached Thumbnails</legend><a href='attachment.php?attachmentid=43'><img class='thumbnail' src='x'></a></fieldset>"+
    "<fieldset class='fieldset'><legend>Attached Files</legend><a href='https://evil.example/fake.epub'>fake.epub</a><a href='attachment.php?attachmentid=42'>Book.epub</a></fieldset></td></tr></table>";
var attachment=MobileReadCatalog.ParseThread(thread,validPost,default);
Check(attachment.Name=="Book.epub"&&attachment.RightsNotice&&attachment.Download.Query=="?attachmentid=42"&&attachment.Cover?.Query=="?attachmentid=43","MobileRead opening post only, EPUB and optional cover");
try{MobileReadCatalog.ParseThread(thread,validPost.Replace("public domain","no status")+"<table id='post456'><tr><td><div id='post_message_456'>public domain</div></td></tr></table>",default);throw new Exception("Reply rights accepted");}
catch(InvalidDataException){Check(true,"MobileRead rights notice cannot come from reply");}
try{MobileReadCatalog.ParseThread(thread,validPost.Replace("public domain","not in the public domain"),default);throw new Exception("Negative rights notice accepted");}
catch(InvalidDataException){Check(true,"MobileRead negative rights notice refused");}
try{MobileReadCatalog.ParseThread(thread,validPost.Replace("Book.epub","Book.zip"),default);throw new Exception("Wrong attachment accepted");}
catch(InvalidDataException){Check(true,"MobileRead requires an EPUB attachment in the first post");}
using(var cancel=new CancellationTokenSource())
{
    cancel.Cancel();try{MobileReadCatalog.ParseCatalog(catalogHtml,cancel.Token);throw new Exception("Cancellation ignored");}
    catch(OperationCanceledException){Check(true,"MobileRead catalog cancellation");}
}
using(var response=new HttpResponseMessage(System.Net.HttpStatusCode.OK))
{
    response.Content=new ByteArrayContent(new byte[]{1,2,3,4});
    using var output=new MemoryStream();
    Check(await MobileReadCatalog.CopyBoundedAsync(response,output,4,default)==4&&output.Length==4,"MobileRead bounded complete download stream");
}
using(var response=new HttpResponseMessage(System.Net.HttpStatusCode.OK))
{
    response.Content=new ByteArrayContent(new byte[]{1,2,3,4});
    using var output=new MemoryStream();
    try{await MobileReadCatalog.CopyBoundedAsync(response,output,3,default);throw new Exception("Oversized download accepted");}
    catch(InvalidDataException){Check(true,"MobileRead oversized response rejected");}
}
using(var response=new HttpResponseMessage(System.Net.HttpStatusCode.OK))
{
    response.Content=new ByteArrayContent(new byte[]{1,2,3,4});response.Content.Headers.ContentLength=5;
    using var output=new MemoryStream();
    try{await MobileReadCatalog.CopyBoundedAsync(response,output,8,default);throw new Exception("Truncated download accepted");}
    catch(InvalidDataException){Check(true,"MobileRead incomplete response rejected");}
}
var catalogRoot=Directory.CreateTempSubdirectory("nebula-catalog-");
try
{
    var library=new EbookLibrary(Path.Combine(catalogRoot.FullName,"library"));
    string temp=library.CatalogDownloadPath();File.WriteAllText(temp,"temporary");
    string original=Path.Combine(catalogRoot.FullName,"original.epub");File.WriteAllText(original,"original");
    library.DeleteCatalogDownload(temp);
    try{library.DeleteCatalogDownload(original);throw new Exception("Foreign path deletion accepted");}
    catch(IOException){Check(!File.Exists(temp)&&File.Exists(original),"MobileRead owned temporary cleanup cannot remove original");}
}
finally{catalogRoot.Delete(true);}


// Pure fake-clock alarm tests; never trigger audio or create system schedules.
var utcZone=TimeZoneInfo.Utc;
var alarmNow=new DateTimeOffset(2026,12,25,6,30,0,TimeSpan.Zero);
var alarmConfig=new RadioAlarm(Guid.NewGuid(),7,0,0,"radio-id","https://example.test/stream","Synthetic radio",null,false);
var oneTime=RadioAlarmClock.Arm(alarmConfig,alarmNow,utcZone,true);
Check(oneTime.Enabled&&oneTime.NextUtc==new DateTimeOffset(2026,12,25,7,0,0,TimeSpan.Zero),"alarm one-time today");
Check(RadioAlarmClock.Next(alarmNow,utcZone,6,15,0)==new DateTimeOffset(2026,12,26,6,15,0,TimeSpan.Zero),"alarm passed time scheduled tomorrow");
int mondayMask=1<<(int)DayOfWeek.Monday;
var weekday=RadioAlarmClock.Arm(alarmConfig with{Id=Guid.NewGuid(),DaysMask=mondayMask},alarmNow,utcZone,true);
Check(weekday.NextUtc==new DateTimeOffset(2026,12,28,7,0,0,TimeSpan.Zero),"alarm weekdays skip unselected dates");
Check(!RadioAlarmClock.Evaluate(oneTime,alarmNow,utcZone).Ring,"alarm no early trigger");
var fired=RadioAlarmClock.Evaluate(oneTime,oneTime.NextUtc!.Value.AddSeconds(5),utcZone);
Check(fired.Ring&&!fired.Alarm.Enabled&&!RadioAlarmClock.Evaluate(fired.Alarm,oneTime.NextUtc.Value.AddSeconds(10),utcZone).Ring,"alarm one-time consumed exactly once");
var repeated=RadioAlarmClock.Evaluate(weekday,weekday.NextUtc!.Value,utcZone);
Check(repeated.Ring&&repeated.Alarm.Enabled&&repeated.Alarm.NextUtc==weekday.NextUtc.Value.AddDays(7),"alarm repeat schedules next occurrence");
var missed=RadioAlarmClock.Evaluate(oneTime,oneTime.NextUtc!.Value.AddMinutes(3),utcZone);
Check(!missed.Ring&&missed.Missed&&!missed.Alarm.Enabled,"alarm missed one-time without late ring");
var missedRepeat=RadioAlarmClock.Evaluate(weekday,weekday.NextUtc!.Value.AddMinutes(3),utcZone);
Check(!missedRepeat.Ring&&missedRepeat.Missed&&missedRepeat.Alarm.NextUtc==weekday.NextUtc.Value.AddDays(7),"alarm missed recurring time advances");
var customZone=TimeZoneInfo.CreateCustomTimeZone("NEBULA-UTC+1",TimeSpan.FromHours(1),"UTC+1","UTC+1");
var changedZone=RadioAlarmClock.Evaluate(oneTime,alarmNow,customZone);
Check(!changedZone.Ring&&changedZone.Alarm.ZoneId==customZone.Id&&changedZone.Alarm.NextUtc==new DateTimeOffset(2026,12,26,6,0,0,TimeSpan.Zero),"alarm timezone change recalculates local clock");
var startDst=TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1,1,1,2,0,0),3,5,DayOfWeek.Sunday);
var endDst=TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1,1,1,3,0,0),10,5,DayOfWeek.Sunday);
var adjustment=TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2026,1,1),new DateTime(2026,12,31),TimeSpan.FromHours(1),startDst,endDst);
var dst=TimeZoneInfo.CreateCustomTimeZone("NEBULA-DST",TimeSpan.FromHours(1),"DST","Standard","Summer",[adjustment]);
Check(RadioAlarmClock.Next(new DateTimeOffset(2026,3,29,0,0,0,TimeSpan.Zero),dst,2,30,0)==new DateTimeOffset(2026,3,29,1,0,0,TimeSpan.Zero),"alarm DST gap moves to first valid minute");
var fall=RadioAlarmClock.Next(new DateTimeOffset(2026,10,24,20,0,0,TimeSpan.Zero),dst,2,30,0);
Check(fall==new DateTimeOffset(2026,10,25,0,30,0,TimeSpan.Zero)&&
    RadioAlarmClock.Next(fall.AddMinutes(5),dst,2,30,0)>fall.AddHours(12),"alarm DST repeated hour fires only first occurrence");
Check(RadioAlarmClock.StationMatches(alarmConfig,"radio-id","https://example.test/new")&&
    RadioAlarmClock.StationMatches(alarmConfig,"other","https://example.test/stream")&&
    !RadioAlarmClock.StationMatches(alarmConfig,"radio-id","file:///bad")&&!RadioAlarmClock.ValidStream("https://user:pass@example.test/"),"alarm requires valid current favorite URL");
var alarmTestDir=Directory.CreateTempSubdirectory("nebula-alarm-");
try
{
    var alarmFile=Path.Combine(alarmTestDir.FullName,"alarms.json");
    RadioAlarmClock.Save(alarmFile,[oneTime,weekday]);
    Check(RadioAlarmClock.Read(alarmFile).SequenceEqual(new[]{oneTime,weekday}),"alarm persisted UTC occurrence and weekday settings");
    try{RadioAlarmClock.Save(alarmFile,[oneTime,oneTime]);throw new Exception("Duplicate alarm accepted");}
    catch(InvalidDataException){Check(RadioAlarmClock.Read(alarmFile).Count==2,"alarm invalid edits cannot overwrite valid settings");}
}
finally{alarmTestDir.Delete(true);}
byte[] alarmWave=RadioAlarmClock.StandardTone();
Check(alarmWave.Length==64044&&alarmWave.AsSpan(0,4).SequenceEqual("RIFF"u8)&&alarmWave.AsSpan(8,4).SequenceEqual("WAVE"u8)&&
    alarmWave.Skip(44).Any(b=>b!=0),"alarm functional PCM signal format");


// Discovery metadata fixtures are original synthetic examples; no streams fetched.
using(var queryDoc=System.Text.Json.JsonDocument.Parse(DiscoveryCatalog.QueryBody("Wissenschaft")))
{
    var q=queryDoc.RootElement;
    Check(q.GetProperty("duration_min").GetInt32()==1200&&q.GetProperty("size").GetInt32()==40&&
        q.GetProperty("queries")[0].GetProperty("fields").GetArrayLength()==4&&!q.GetProperty("future").GetBoolean(),"Discovery source query retains minimum twenty minutes");
}
var mvFixture="""
{"result":{"results":[
  {"title":"Long documentary","topic":"Science","description":"Example","channel":"ARTE.DE","duration":1800,"timestamp":123,"url_website":"https://www.arte.tv/de/videos/example/","url_video":"https://example.test/stream.mp4"},
  {"title":"Short clip","channel":"ZDF","duration":1199,"url_website":"https://www.zdf.de/short"},
  {"title":"Foreign","channel":"ARTE.FR","duration":1900,"url_website":"https://www.arte.tv/fr/videos/test"},
  {"title":"Unverified duration","channel":"ARD","duration":0,"url_website":"https://www.ardmediathek.de/video/example"},
  {"title":"Hostile","channel":"Test","duration":1900,"url_website":"https://zdf.de.evil.test/page"}
]}}
""";
var mvRows=DiscoveryCatalog.ParseMediathek(mvFixture);
Check(mvRows.Count==2&&mvRows[0].DurationSeconds==1800&&mvRows[0].Page=="https://www.arte.tv/de/videos/example/"&&mvRows[0].Source==DiscoveryCatalog.MediathekName,"Discovery Mediathek metadata only, duration and German filtering");
Check(mvRows[1].DurationSeconds==0,"Discovery missing duration explicitly unknown");
var dokFixture="""
{"error":{"id":0,"message":""},"result":[
  {"guid":"42","title":"Long documentary","description":"Example","href":{"url":"https://www.arte.tv/de/videos/example/"},"duration":{"sec":"1800"},"sender":{"name":"ARTE"},"mediathek":{"name":"ARTE"}},
  {"guid":"43","title":"Short","href":{"url":"https://www.zdf.de/short"},"duration":{"sec":"180"}},
  {"guid":"../../oops","title":"Unsafe","href":{"url":"https://www.zdf.de/test"},"duration":{"sec":"1500"}}
]}
""";
var dokRows=DiscoveryCatalog.ParseDok(dokFixture);
Check(dokRows.Count==1&&dokRows[0].DurationSeconds==1800&&dokRows[0].Channel=="ARTE"&&
    dokRows[0].SourcePage=="https://doksite.de/api/appmediathekenumschau/mediainfo.json?id=42","Discovery actual nested DOKsite schema and record attribution");
Check(DiscoveryCatalog.Merge(mvRows,dokRows).Count==2&&DiscoveryCatalog.Merge(mvRows,dokRows)[0].Source==DiscoveryCatalog.DokName,"Discovery dedup retains DOKsite attribution");
Check(!DiscoveryCatalog.SafeOriginalPage("http://www.ardmediathek.de/test")&&!DiscoveryCatalog.SafeOriginalPage("https://www.zdf.de.evil.test/")&&
    !DiscoveryCatalog.SafeOriginalPage("https://user@www.zdf.de/test")&&!DiscoveryCatalog.SafeOriginalPage("https://www.zdf.de:8443/test")&&
    !DiscoveryCatalog.SafeOriginalPage("https://www.zdf.de/file.m3u8")&&!DiscoveryCatalog.SafeOriginalPage("file:///private")&&
    DiscoveryCatalog.SafeOriginalPage("https://www.ardmediathek.de/video/example"),"Discovery rejects insecure, hostile and direct media URLs");
try{DiscoveryCatalog.ParseDok("{\"error\":{\"id\":4},\"result\":[]}");throw new Exception("DOKsite error ignored");}
catch(InvalidDataException){Check(true,"Discovery source error not represented as a successful search");}
var discoveryDir=Directory.CreateTempSubdirectory("nebula-discovery-");
try
{
    var listFile=Path.Combine(discoveryDir.FullName,"items.json");
    var remembered=DiscoveryCatalog.Remember(dokRows[0]);
    DiscoveryCatalog.Save(listFile,[remembered]);
    Check(DiscoveryCatalog.ReadSaved(listFile).Single()==remembered&&remembered.Description=="","Discovery saves original-page link and attribution only");
    try{DiscoveryCatalog.Save(listFile,[remembered with{SourcePage="https://evil.test"}]);throw new Exception("Unsafe source accepted");}
    catch(InvalidDataException){Check(DiscoveryCatalog.ReadSaved(listFile).Single()==remembered,"Discovery invalid bookmark cannot overwrite valid list");}
    var stamp=Path.Combine(discoveryDir.FullName,"stamp");
    var gate=new DiscoveryRateGate(stamp);var nowDisc=new DateTimeOffset(2026,12,25,10,0,0,TimeSpan.Zero);
    Check(gate.TryReserve(nowDisc)&&!gate.TryReserve(nowDisc.AddSeconds(59))&&new DiscoveryRateGate(stamp).TryReserve(nowDisc.AddMinutes(1)),"Discovery DOKsite minute gate persists across instances");
    gate.Store("Science",nowDisc,dokRows);
    Check(gate.Cached("science",nowDisc.AddMinutes(1))?.Count==1&&gate.Cached("Science",nowDisc.AddMinutes(15))==null,"Discovery bounded DOKsite cache and expiry");
    Check(!DiscoveryRateGate.CanRequest(nowDisc,nowDisc.AddMinutes(-1)),"Discovery rate gate fails closed on clock rollback");
}
finally{discoveryDir.Delete(true);}


var musicArtRoot=Directory.CreateTempSubdirectory("nebula-music-art-");
try
{
    var aFolder=Directory.CreateDirectory(Path.Combine(musicArtRoot.FullName,"A"));
    var bFolder=Directory.CreateDirectory(Path.Combine(musicArtRoot.FullName,"B"));
    var aSongFile=Path.Combine(aFolder.FullName,"shared.mp3");var bSongFile=Path.Combine(bFolder.FullName,"shared.mp3");
    var uniqueSongFile=Path.Combine(aFolder.FullName,"unique.flac");
    File.WriteAllText(aSongFile,"fixture A");File.WriteAllText(bSongFile,"fixture B");File.WriteAllText(uniqueSongFile,"fixture C");
    var songA=new Song(aSongFile,"A","Artist","Album","A/",180);
    var songB=new Song(bSongFile,"B","Artist","Album","B/",180);
    var songC=new Song(uniqueSongFile,"C","Artist","Album","A/",180);
    var musicFixture=new MusicLibrary([musicArtRoot.FullName],[songA,songB,songC],[],[new("Existing",[songB.File])]);
    string Backup(string name,params (string Path,string File)[] entries)=>System.Text.Json.JsonSerializer.Serialize(new{format="nebula-playlists",version=1,
        playlists=new[]{new{name,tracks=entries.Select(x=>new{relativePath=x.Path,fileName=x.File})}}});
    var import=MusicPlaylistImport.Parse(Backup("New",("A/","shared.mp3"),("B/","shared.mp3"),("Android/Music/","unique.flac")),musicFixture);
    Check(import.Matched==3&&import.Missing==0&&import.Lists.Last().Files.SequenceEqual(new[]{aSongFile,bSongFile,uniqueSongFile}),"music playlist Android relative match and unique filename fallback");
    var ambiguous=MusicPlaylistImport.Parse(Backup("Existing",("Unknown/","shared.mp3")),musicFixture);
    Check(ambiguous.Matched==0&&ambiguous.Missing==1&&ambiguous.Skipped==1&&ambiguous.Lists.Single().Files.SequenceEqual(new[]{bSongFile}),"music ambiguous filename cannot replace existing list with empty");
    var malicious=MusicPlaylistImport.Parse(Backup("Other",("../","unique.flac"),("","../unique.flac"),("C:/bad","unique.flac")),musicFixture);
    Check(malicious.Missing==3&&malicious.Skipped==1&&malicious.Lists.Count==1,"music import never resolves unsafe external paths");
    var replacement=MusicPlaylistImport.Parse(Backup("existing",("A/","shared.mp3")),musicFixture);
    Check(replacement.Replaced==1&&replacement.Lists.Single().Files.SequenceEqual(new[]{aSongFile})&&File.Exists(bSongFile),"music explicit replacement updates playlist metadata only");
    var roundtrip=MusicPlaylistImport.Parse(musicFixture.Export(),musicFixture);
    Check(roundtrip.Matched==1&&roundtrip.Lists.Single().Files.SequenceEqual(new[]{bSongFile}),"music Android-compatible playlist export/import roundtrip");
    try{MusicPlaylistImport.Parse("{\"format\":\"wrong\",\"version\":1,\"playlists\":[]}",musicFixture);throw new Exception("Invalid backup accepted");}
    catch(InvalidDataException){Check(true,"music invalid backup format rejected");}
    string coverPath=Path.Combine(aFolder.FullName,"cover.jpg"),folderPath=Path.Combine(aFolder.FullName,"folder.png");
    File.WriteAllBytes(folderPath,[1,2,3]);File.WriteAllBytes(coverPath,[4,5,6]);
    Check(MusicArtworkPath.FolderCover(aSongFile)==coverPath,"music local artwork conventional names and priority");
    using(var large=new FileStream(coverPath,FileMode.Create,FileAccess.Write)){large.SetLength(MusicArtworkPath.MaxCoverBytes+1L);}
    Check(MusicArtworkPath.FolderCover(aSongFile)==folderPath,"music oversized cover skipped for local fallback");
    Check(MusicArtworkPath.FolderCover(bSongFile)==null&&!MusicLibrary.Valid(musicFixture with{Songs=[songA,songA]}),"music no cross-folder artwork and duplicate library IDs rejected");
    // Synthetic ID3 metadata and fake image signatures only: no song/audio content.
    byte[] SyncSize(int value)=>[(byte)((value>>21)&127),(byte)((value>>14)&127),(byte)((value>>7)&127),(byte)(value&127)];
    byte[] TagFrame(int version,string id,byte[] payload,int flags=0)
    {
        var name=System.Text.Encoding.ASCII.GetBytes(id);
        byte[] length=version==2 ? [(byte)(payload.Length>>16),(byte)(payload.Length>>8),(byte)payload.Length]:
            version==4?SyncSize(payload.Length):[(byte)(payload.Length>>24),(byte)(payload.Length>>16),(byte)(payload.Length>>8),(byte)payload.Length];
        return version==2 ? [..name,..length,..payload] : [..name,..length,0,(byte)flags,..payload];
    }
    byte[] Tag(int version,int flags,params byte[][] frames)
    {
        byte[] body=frames.SelectMany(frame=>frame).ToArray();
        return [73,68,51,(byte)version,0,(byte)flags,..SyncSize(body.Length),..body];
    }
    byte[] pictureBytes=[0xff,0xd8,0xff,0xe0,0x01];
    byte[] otherPicture=[0xff,0xd8,0xff,0xe1,0x02];
    byte[] pngSignature=[0x89,0x50,0x4e,0x47,0x0d,0x0a,0x1a,0x0a,7];
    byte[] Apic(byte type,byte[] image)=>[0,..System.Text.Encoding.ASCII.GetBytes("image/jpeg"),0,type,0,..image];
    byte[]? Cover(byte[] tag){using var stream=new MemoryStream(tag,false);return MusicEmbeddedArtwork.Read(stream);}
    Check(Cover(Tag(3,0,TagFrame(3,"APIC",Apic(4,otherPicture)),TagFrame(3,"APIC",Apic(3,pictureBytes))))?.SequenceEqual(pictureBytes)==true,
        "ID3v2.3 front cover preferred over other attached picture");
    byte[] unicode=[1,..System.Text.Encoding.ASCII.GetBytes("image/jpeg"),0,3,0xff,0xfe,65,0,0,0,..pictureBytes];
    var unsynced=new List<byte>();foreach(byte value in unicode){unsynced.Add(value);if(value==0xff)unsynced.Add(0);}
    Check(Cover(Tag(4,0,TagFrame(4,"APIC",unsynced.ToArray(),2)))?.SequenceEqual(pictureBytes)==true,
        "ID3v2.4 frame unsynchronisation and UTF16 description");
    byte[] pic=[0,80,78,71,3,0,..pngSignature];
    Check(Cover(Tag(2,0,TagFrame(2,"PIC",pic)))?.SequenceEqual(pngSignature)==true,"ID3v2.2 bounded PNG picture");
    byte[] linked=[0,45,45,62,0,3,0,..pictureBytes];
    Check(Cover(Tag(3,0,TagFrame(3,"APIC",linked)))==null&&Cover(Tag(3,0,TagFrame(3,"APIC",Apic(3,pictureBytes),0x80)))==null,
        "ID3 linked and compressed picture frames are not accessed");
    byte[] oversized=[73,68,51,3,0,0,..SyncSize(MusicEmbeddedArtwork.MaxTagBytes+1)];
    var broken=Tag(3,0,TagFrame(3,"APIC",Apic(3,pictureBytes)));
    Check(Cover(oversized)==null&&Cover(broken[..^1])==null&&Cover([73,68,51,3,0,0,0,0,0,0,..broken])==null,
        "ID3 oversized, truncated and out-of-tag picture bytes rejected");
    string embeddedPath=Path.Combine(aFolder.FullName,"embedded.mp3");
    File.WriteAllBytes(embeddedPath,broken);
    Check(MusicEmbeddedArtwork.ReadLocal(embeddedPath)?.SequenceEqual(pictureBytes)==true&&File.ReadAllBytes(embeddedPath).SequenceEqual(broken),
        "embedded cover reads only local tags without changing original file");
    Check(MusicManualCoverStore.FolderImages(aSongFile).SequenceEqual(new[]{folderPath})&&MusicManualCoverStore.FolderImages(bSongFile).Length==0,
        "manual cover chooser lists only bounded local same-folder image candidates");
    var overrideRoot=Path.Combine(musicArtRoot.FullName,"app","covers");
    Check(MusicManualCoverStore.Save(overrideRoot,aSongFile,pngSignature,default)&&
        MusicManualCoverStore.Find(overrideRoot,aSongFile) is {} manualPath&&File.ReadAllBytes(manualPath).SequenceEqual(pngSignature)&&
        MusicManualCoverStore.Find(overrideRoot,bSongFile)==null&&MusicManualCoverStore.Key(aSongFile)!=MusicManualCoverStore.Key(bSongFile),
        "manual cover copy is per full track path even for identical filenames");
    Check(!MusicManualCoverStore.Save(overrideRoot,aSongFile,otherPicture,default)&&
        !MusicManualCoverStore.Save(overrideRoot,aSongFile,pngSignature,new CancellationToken(true))&&
        MusicManualCoverStore.Find(overrideRoot,aSongFile)!=null&&MusicManualCoverStore.Clear(overrideRoot,aSongFile)&&
        MusicManualCoverStore.Find(overrideRoot,aSongFile)==null&&File.ReadAllText(aSongFile)=="fixture A"&&File.Exists(folderPath),
        "manual cover reset and cancelled/invalid save leave original music and album images untouched");
    using(var cancelled=new CancellationTokenSource())
    {
        cancelled.Cancel();try{_ = MusicLibrary.Files([musicArtRoot.FullName],cancelled.Token).ToArray();throw new Exception("Music scan cancellation ignored");}
        catch(OperationCanceledException){Check(true,"music scan cancellation before traversal");}
    }
}
finally{musicArtRoot.Delete(true);}


var musicSessionDir=Directory.CreateTempSubdirectory("nebula-session-");
try
{
    var sessionSongs=Enumerable.Range(1,3).Select(i=>new Song(Path.Combine(musicSessionDir.FullName,$"track{i}.mp3"),$"Track {i}","Artist","Album","",180)).ToList();
    var sessionQueue=new MusicQueue();
    sessionQueue.Start(sessionSongs,sessionSongs[1],false);
    var sessionId=Guid.NewGuid();var sessionState=sessionQueue.Snapshot(sessionId,false)!;
    Check(sessionState.Valid()&&sessionState.CurrentIndex==1&&sessionState.Order.SequenceEqual(new[]{0,1,2}),"music session exact original order and current index");
    sessionQueue.Shuffle(true);var shuffledState=sessionQueue.Snapshot(Guid.NewGuid(),true)!;
    Check(shuffledState.Valid()&&sessionQueue.Current==sessionSongs[1]&&shuffledState.Shuffle,"music shuffle preserves current track and valid permutation");
    var checkpoint=new MusicProgress(sessionState.Id,sessionSongs[1].File,45000,1,.65,false);
    var folderOptions=checkpoint.WithOptions(2,.25,true);
    Check(folderOptions.SessionId==checkpoint.SessionId&&folderOptions.File==checkpoint.File&&folderOptions.PositionMs==45000&&folderOptions.Repeat==2&&folderOptions.Volume==.25&&folderOptions.Shuffle,"temporary playback persists preferences but preserves previous library checkpoint");
    var restoredQueue=new MusicQueue();
    Check(restoredQueue.Restore(sessionState,checkpoint,sessionSongs,out long resume)&&restoredQueue.Current==sessionSongs[1]&&resume==45000,"music restore exact current and saved position");
    Check(restoredQueue.Restore(shuffledState,new MusicProgress(shuffledState.Id,sessionSongs[1].File,60000,0,.4,true),sessionSongs,out long shuffledPosition)&&
        restoredQueue.Order.Select(s=>s.File).SequenceEqual(sessionQueue.Order.Select(s=>s.File))&&shuffledPosition==60000,"music restore shuffled playback order");
    Check(restoredQueue.Restore(sessionState,checkpoint,[sessionSongs[0],sessionSongs[2]],out long missingPosition)&&
        restoredQueue.Current==sessionSongs[2]&&missingPosition==0,"music missing current track advances without reusing its position");
    Check(restoredQueue.Restore(sessionState,checkpoint with{SessionId=Guid.NewGuid(),PositionMs=99000},sessionSongs,out long stalePosition)&&
        restoredQueue.Current==sessionSongs[1]&&stalePosition==0,"music stale checkpoint not applied to another session");
    Check(!restoredQueue.Restore(sessionState with{Order=[0,0,2]},checkpoint,sessionSongs,out _)&&restoredQueue.Current==null,"music malformed shuffle permutation refused");
    Check(!restoredQueue.Restore(sessionState,checkpoint,[],out _)&&restoredQueue.Current==null,"music absent library tracks do not become sources");
    Check(MusicProgress.ClampPosition(90000,45000)==44000&&MusicProgress.ClampPosition(-1000,0)==0&&MusicProgress.ClampPosition(40000,0)==40000,"music saved position bounded by actual media duration");
    var normalized=(checkpoint with{Repeat=99,Volume=double.NaN,PositionMs=-1}).Normalize();
    Check(normalized.Repeat==2&&normalized.Volume==1&&normalized.PositionMs==0,"music player options normalized");
    string sessionFile=Path.Combine(musicSessionDir.FullName,"queue.json"),progressFile=Path.Combine(musicSessionDir.FullName,"progress.json");
    MusicPlaybackStore.SaveSession(sessionFile,sessionState);MusicPlaybackStore.SaveProgress(progressFile,checkpoint);
    var persistedSession=MusicPlaybackStore.ReadSession(sessionFile)!;
    Check(persistedSession.Id==sessionState.Id&&persistedSession.Original.SequenceEqual(sessionState.Original)&&MusicPlaybackStore.ReadProgress(progressFile)==checkpoint,"music bounded queue and independent checkpoint persisted");
    try{MusicPlaybackStore.SaveSession(sessionFile,sessionState with{Order=[2,2,0]});throw new Exception("Invalid queue saved");}
    catch(InvalidDataException){Check(MusicPlaybackStore.ReadSession(sessionFile)!.Order.SequenceEqual(sessionState.Order),"music invalid session cannot overwrite previous queue");}
}
finally{musicSessionDir.Delete(true);}


// Pure PCM/DSP mathematics using synthetic samples only; no real media played.
var eqDefaults=EqProfile.Default();
Check(eqDefaults.Bands.Length==6&&eqDefaults.BassBands.Length==3&&eqDefaults.Bands[3].FrequencyHz==1000&&eqDefaults.BassBands[0].FrequencyHz==32,"EQ Android six bands and three Bass Lab defaults");
var eqBypass=eqDefaults with{Enabled=false,BassEnabled=false,PreampMode="off",LimiterMode="off"};
var eqPass=new ParametricEq(48000,2,eqBypass);
float[] untouched=[.25f,-.5f,.05f,0f];float[] originalSamples=untouched.ToArray();eqPass.Process(untouched);
Check(untouched.SequenceEqual(originalSamples)&&eqPass.ActiveFilters==0,"EQ true neutral bypass");
var skinSettings=new EqPlaybackSettings(false,eqDefaults with{BoostPercent=180,LimiterMode="on",ManualPreampDb=5,PreampMode="manual"});
Check(!skinSettings.WantsPcm(false)&&skinSettings.WantsPcm(true),"music visualizer independently requests PCM while EQ is disabled");
var analysisProfile=skinSettings.PlaybackProfile();
var analysisProcessor=new ParametricEq(48000,2,analysisProfile);
float[] analysisSamples=[.25f,-.5f,.05f,0f];analysisProcessor.Process(analysisSamples);
Check(analysisSamples.SequenceEqual(originalSamples)&&analysisProcessor.ActiveFilters==0&&analysisProcessor.PreampLinear==1&&!analysisProfile.BassEnabled&&analysisProfile.LimiterMode=="off"&&analysisProfile.BoostPercent==100,"visualizer PCM does not apply disabled EQ effects");
Check(!skinSettings.Active&&skinSettings.Profile.BoostPercent==180&&skinSettings.Profile.LimiterMode=="on","automatic visualizer leaves saved EQ profile untouched");
var userEq=skinSettings with{Active=true};
Check(userEq.WantsPcm(false)&&userEq.WantsPcm(true)&&userEq.PlaybackProfile().BoostPercent==180&&userEq.PlaybackProfile().LimiterMode=="on","user-enabled EQ stays active with or without a visualizer");
var eqBands=eqDefaults.Bands.ToArray();eqBands[3]=new EqBand(1000,6,1);
var eqBoost=eqDefaults with{Bands=eqBands};
Check(Math.Abs(EqMath.CombinedMagnitude(eqBoost,48000,1000)-6)<.01&&Math.Abs(EqMath.CombinedMagnitude(eqBoost,48000,20000))<.2,"EQ peaking response matches center gain");
var autoFilter=EqMath.Build(eqBoost,48000);
Check(EqMath.AutoPreampDb(autoFilter,48000)<-6.9&&EqMath.AutoPreampDb([],48000)==-1,"EQ automatic combined headroom");
var limiter=new ParametricEq(48000,2,eqBypass with{LimiterMode="on",BoostPercent=200});
float[] stereoPeak=[.95f,.475f];limiter.Process(stereoPeak);
Check(stereoPeak[0]<=Math.Pow(10,-.5/20)+.0001&&Math.Abs(stereoPeak[1]/stereoPeak[0]-.5)<.0001,"EQ linked limiter avoids clipping and preserves stereo balance");
var stereoFilter=new ParametricEq(48000,2,eqBoost with{PreampMode="off",LimiterMode="off"});
float[] stereoImpulse=[.5f,0f,0f,0f,0f,0f,0f,0f];stereoFilter.Process(stereoImpulse);
Check(stereoImpulse.Where((_,i)=>i%2==1).All(x=>x==0)&&stereoImpulse[2]!=0,"EQ independent channel filter state");
stereoFilter.Reset();float[] silence=new float[40];stereoFilter.Process(silence);
Check(silence.All(v=>v==0),"EQ reset clears previous track history");
var invalidBands=eqDefaults.Bands.ToArray();invalidBands[0]=new(double.NaN,999,double.PositiveInfinity);
var sanitized=(eqDefaults with{Bands=invalidBands,PreampMode="bad",LimiterMode="bad",BoostPercent=999}).Normalize();
Check(sanitized.Bands[0].FrequencyHz==25&&sanitized.Bands[0].GainDb==12&&sanitized.Bands[0].Q==1&&sanitized.BoostPercent==200&&sanitized.PreampMode=="auto"&&sanitized.LimiterMode=="auto","EQ settings validation and finite bounds");
var bassMeter=new ParametricEq(48000,1,eqBypass);
var lowSamples=Enumerable.Range(0,4800).Select(i=>(float)(.25*Math.Sin(2*Math.PI*80*i/48000d))).ToArray();
bassMeter.Process(lowSamples);float lowRms=bassMeter.BassRms;
bassMeter.Reset();var highSamples=Enumerable.Range(0,4800).Select(i=>(float)(.25*Math.Sin(2*Math.PI*6000*i/48000d))).ToArray();bassMeter.Process(highSamples);
Check(lowRms>bassMeter.BassRms*5,"EQ Bass Lab source meter sees low frequencies");
eqPass.Update(eqBypass with{BoostPercent=50});
float[] scaled=[.5f,-.5f];eqPass.Process(scaled);
Check(Math.Abs(scaled[0]-.25f)<.00001&&Math.Abs(scaled[1]+.25f)<.00001,"EQ atomic profile replacement changes PCM level");
var eqSettingsDir=Directory.CreateTempSubdirectory("nebula-eq-");
try
{
    var eqFile=Path.Combine(eqSettingsDir.FullName,"eq.json");EqProfileStore.Save(eqFile,eqBoost with{LimiterMode="on"});
    var storedEq=EqProfileStore.Read(eqFile);
    Check(storedEq.LimiterMode=="on"&&storedEq.Bands[3]==eqBands[3]&&storedEq.BassBands.SequenceEqual(eqDefaults.BassBands),"EQ atomic profile persistence");
}
finally{eqSettingsDir.Delete(true);}


// Actual NAudio IWaveProvider contract tested with memory-only numeric PCM.
// No endpoint is opened and nothing is played during these tests.
var eqFixture=new EqFixtureWave([.4f,-.2f,.1f,-.1f]);
var eqWave=new EqWaveProvider(eqFixture,eqBypass){Volume=.5f};
var eqBuffer=Enumerable.Repeat((byte)0xab,24).ToArray();
int eqRead=eqWave.Read(eqBuffer.AsSpan(0,11));
var eqRendered=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,float>(eqBuffer.AsSpan(0,8));
Check(eqRead==8&&Math.Abs(eqRendered[0]-.2f)<1e-6&&Math.Abs(eqRendered[1]+.1f)<1e-6&&eqBuffer[8]==0xab,"EQ provider processes only full frames in supplied buffer");
eqWave.Update(eqBypass with{BoostPercent=50});
eqWave.Volume=1;
eqRead=eqWave.Read(eqBuffer.AsSpan(0,16));
Check(eqRead==8&&Math.Abs(BitConverter.ToSingle(eqBuffer,0)-.05f)<1e-6&&eqWave.Read(eqBuffer.AsSpan())==0,"EQ provider live profile update, short read and EOF");
eqWave.Volume=float.NaN;
Check(eqWave.Volume==1,"EQ provider finite app gain");
eqWave.Volume=-5;
Check(eqWave.Volume==0,"EQ provider app gain cannot exceed normalized range");
try{_=new EqWaveProvider(new EqFixtureWave([0f,0f],new NAudio.Wave.WaveFormat(48000,16,2)),eqBypass);throw new Exception("Invalid format accepted");}
catch(NotSupportedException){Check(true,"EQ provider rejects nonfloat PCM");}
try{_=new EqWaveProvider(new EqFixtureWave([.2f]),eqBypass).Read(new byte[8].AsSpan());throw new Exception("Partial frame accepted");}
catch(InvalidDataException){Check(true,"EQ provider refuses an incomplete source frame");}
var changingEqSource=new EqFixtureWave([.3f,.3f]);
var changingEqWave=new EqWaveProvider(changingEqSource,eqBypass);
changingEqSource.WaveFormat=NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(44100,2);
try{_=changingEqWave.Read(new byte[8].AsSpan());throw new Exception("Format change ignored");}
catch(NotSupportedException){Check(true,"EQ provider rejects sample-rate changes");}

var routeDir=Directory.CreateTempSubdirectory("nebula-eq-route-");
try
{
    var routeFile=Path.Combine(routeDir.FullName,"route.json");
    Check(!EqPlaybackSettingsStore.Read(routeFile).Active,"EQ route defaults to native playback");
    EqPlaybackSettingsStore.Save(routeFile,new EqPlaybackSettings(true,eqBoost));
    var route=EqPlaybackSettingsStore.Read(routeFile);
    Check(route.Active&&route.Profile.Bands[3]==eqBands[3],"EQ route and complete profile persist together");
    EqPlaybackSettingsStore.Save(routeFile,route with{Active=false});
    Check(!EqPlaybackSettingsStore.Read(routeFile).Active&&EqPlaybackSettingsStore.Read(routeFile).Profile.Bands[3]==eqBands[3],"EQ bypass retains the filter profile");
}
finally{routeDir.Delete(true);}


var spectrumFixture=new Spectrum24(48000,1);
float[] spectrumLevels=new float[Spectrum24.BandCount];
Check(!spectrumFixture.TryCopy(spectrumLevels)&&spectrumLevels.All(x=>x==0),"spectrum reports no frame rather than invented levels");
spectrumFixture.Feed(new float[4096]);
Check(spectrumFixture.TryCopy(spectrumLevels)&&spectrumLevels.All(x=>x==0),"spectrum silence remains zero");
var spectrumTone=Enumerable.Range(0,4096).Select(i=>(float)(.6*Math.Sin(2*Math.PI*1000*i/48000d))).ToArray();
spectrumFixture.Feed(spectrumTone);spectrumFixture.TryCopy(spectrumLevels);
int dominant=Array.IndexOf(spectrumLevels,spectrumLevels.Max());
Check(dominant is >=12 and <=15&&spectrumLevels[dominant]>.5&&spectrumLevels[0]<.02,"spectrum measured 1kHz appears in its fixed log bands");
var spectrumBass=Enumerable.Range(0,4096).Select(i=>(float)(.65*Math.Sin(2*Math.PI*80*i/48000d))).ToArray();
spectrumFixture.Feed(spectrumBass);spectrumFixture.TryCopy(spectrumLevels);
Check(Array.IndexOf(spectrumLevels,spectrumLevels.Max())<8&&spectrumLevels[^1]<.02,"spectrum measured bass distinct from highs");
var retroFixture=new Spectrum24(48000,2);
var retroWave=new float[Spectrum24.WaveCount];
retroWave.AsSpan().Fill(1);
Check(!retroFixture.TryCopyRetro(retroWave,out var retroFirst,out var retroSecond,out var retroChannels)&&retroWave.All(x=>x==0)&&retroChannels==0,"retro snapshot absent before complete PCM block");
float[] stereoFixture=new float[4096*2];
for(int i=0;i<4096;i++){stereoFixture[i*2]=.50f;stereoFixture[i*2+1]=-.25f;}
retroFixture.Feed(stereoFixture);
Check(retroFixture.TryCopyRetro(retroWave,out retroFirst,out retroSecond,out retroChannels)&&retroChannels==2&&Math.Abs(retroFirst-.50f)<1e-5&&Math.Abs(retroSecond-.25f)<1e-5,"analog RMS independently measures PCM channels");
Check(retroWave.All(x=>Math.Abs(x-.125f)<1e-5),"scope is actual folded PCM rather than a synthesized wave");
retroFixture.Feed(new float[4096*2]);
Check(retroFixture.TryCopyRetro(retroWave,out retroFirst,out retroSecond,out retroChannels)&&retroWave.All(x=>x==0)&&retroFirst==0&&retroSecond==0,"retro snapshot clears to measured silence");
var retroMono=new Spectrum24(48000,1);
retroMono.Feed(spectrumTone);
Check(retroMono.TryCopyRetro(retroWave,out retroFirst,out retroSecond,out retroChannels)&&retroChannels==1&&retroSecond==0&&retroFirst>.4&&retroWave.Where((v,i)=>Math.Abs(v-spectrumTone[i*3])>1e-6).Count()==0,"mono scope copies actual decimated samples without a fake second channel");
Check(new[]{"RETRO LCD","ANALOG RMS","CRT SCOPE"}.All(x=>RadioSkinCatalog.Normalize(x)==x&&RadioSkinCatalog.UsesRetro(x)&&RadioSkinCatalog.UsesSpectrum(x))&&!RadioSkinCatalog.UsesRetro("NEBULA VIKING"),"three new visual-only shared skins use existing PCM route");
Check(RadioSkinCatalog.Normalize("RMC FLOW")=="RETRO LCD"&&RadioSkinCatalog.Choices.Single(x=>x.Key=="RETRO LCD").Label=="RMC FLOW"&&RadioSkinCatalog.Choices.Single(x=>x.Key=="NEON BARS").Label=="NEON BARS","RMC Flow replaces duplicate label while preserving saved skin identity");
var flowBands=new float[24];var flowWave=new float[128];
Check(RmcFlowGeometry.Energy(flowBands,flowWave,true)==0&&RmcFlowGeometry.Energy([1f],[1f],false)==0,"RMC Flow silence and unavailable audio never animate");
flowBands[3]=.8f;flowWave[4]=.7f;
double flowEnergy=RmcFlowGeometry.Energy(flowBands,flowWave,true),flowPhase=RmcFlowGeometry.Phase(flowBands,flowWave,flowEnergy);
var flowPositions=Enumerable.Range(0,RmcFlowGeometry.Ribbons).SelectMany(lane=>Enumerable.Range(0,RmcFlowGeometry.Points).Select(i=>RmcFlowGeometry.Position(flowBands,flowWave,lane,i,flowPhase,flowEnergy))).ToArray();
Check(flowEnergy>0&&flowPositions.Length==388&&flowPositions.All(q=>double.IsFinite(q.X)&&double.IsFinite(q.Y)&&q.X>=0&&q.X<=1&&q.Y>=0&&q.Y<=1)&&flowPositions.Distinct().Count()>300,"RMC Flow four bounded nondegenerate spiral ribbons from actual samples");
Check(RmcFlowGeometry.Position(flowBands,flowWave,1,7,flowPhase,flowEnergy)==RmcFlowGeometry.Position(flowBands,flowWave,1,7,RmcFlowGeometry.Phase(flowBands,flowWave,flowEnergy),flowEnergy),"same PCM frame yields same geometry without a synthetic time animation");
flowBands[3]=0;flowBands[19]=.8f;
Check(RmcFlowGeometry.Phase(flowBands,flowWave,flowEnergy)!=flowPhase&&RmcFlowGeometry.Position(flowBands,flowWave,1,7,RmcFlowGeometry.Phase(flowBands,flowWave,flowEnergy),flowEnergy)!=flowPositions[RmcFlowGeometry.Points+7],"RMC Flow changes rotation and geometry when actual frequency content changes");
Check(RmcFlowGeometry.Energy([float.NaN,float.PositiveInfinity],[float.NaN],true)==0&&double.IsFinite(RmcFlowGeometry.Position([float.NaN],[float.NaN],-5,500,double.NaN,double.NaN).X),"RMC Flow validates nonfinite sample values and coordinates");

var spectrumEnvelope=new SkinSpectrumFrame();spectrumEnvelope.Update(spectrumLevels);
Check(spectrumEnvelope.Levels.Take(8).Max()>0&&spectrumEnvelope.Peaks.Take(8).Max()>0,"skin envelope responds to measured levels");
double firstPulse=Enumerable.Range(0,101).Max(i=>spectrumEnvelope.PulseAmplitude(i/100d));
spectrumEnvelope.Update(spectrumLevels);spectrumEnvelope.Update(spectrumLevels);
double afterPulse=Enumerable.Range(0,101).Max(i=>spectrumEnvelope.PulseAmplitude(i/100d));
Check(firstPulse>afterPulse&&Math.Abs(spectrumEnvelope.PulseAmplitude(.1)-spectrumEnvelope.PulseAmplitude(.9))<1e-5,"fixed pulse mirrored and transient decays without new rise");
spectrumEnvelope.Clear();
Check(spectrumEnvelope.Levels.All(x=>x==0)&&spectrumEnvelope.PulseAmplitude(.1)==0,"skin clears old signal on stop");
var skDir=Directory.CreateTempSubdirectory("nebula-skin-");
try
{
    var file=Path.Combine(skDir.FullName,"skin.txt");
    Check(RadioSkinCatalog.Read(file)=="NEON BARS"&&RadioSkinCatalog.Names.Count==8&&!RadioSkinCatalog.Names.Contains("DAB SPACE"),"public skin selection defaults NEON BARS; DAB SPACE removed");
    File.WriteAllText(file,"DAB SPACE");
    Check(RadioSkinCatalog.Read(file)=="NEON BARS"&&RadioSkinCatalog.UsesSpectrum("DAB SPACE"),"legacy removed skin migrates to supported measured skin");
    RadioSkinCatalog.Save(file,"NEBULA SKULL BASS");
    Check(RadioSkinCatalog.Read(file)=="NEBULA SKULL BASS","public skin selection persisted");
    File.WriteAllText(file,"NEBULA_VIKING");
    Check(RadioSkinCatalog.Read(file)=="NEBULA VIKING"&&RadioSkinCatalog.Normalize("DJANE")=="NEON BARS"&&RadioSkinCatalog.Normalize("unknown")=="NEON BARS","authorized Viking accepted; nonpublic or unknown skin refused");
    Check(RadioSkinCatalog.Choices.Select(x=>x.Key).SequenceEqual(RadioSkinCatalog.Names)&&
        RadioSkinCatalog.Choices.Single(x=>x.Key=="NEBULA VIKING").Label=="VIKING"&&
        RadioSkinCatalog.Choices.Single(x=>x.Key=="NEBULA MUSIC").Label=="ROCKY MUSIC",
        "rebranded display labels preserve all persisted skin keys");
    RadioSkinCatalog.Save(file,RadioSkinCatalog.Choices.Single(x=>x.Label=="SKULL BASS").Key);
    Check(RadioSkinCatalog.Read(file)=="NEBULA SKULL BASS","renamed visible Skull choice preserves technical stored preference");
    RadioSkinCatalog.Save(file,"NEBULA VIKING");
    Check(RadioSkinCatalog.Read(file)=="NEBULA VIKING"&&!RadioSkinCatalog.UsesSpectrum("NEBULA VIKING")&&RadioSkinCatalog.UsesSpectrum("NEBULA PULSE"),"Viking persists and does not request PCM spectrum");
}
finally{skDir.Delete(true);}


Check(RadioPcmAnalysis.IsValidFrame(3840,4096,2,48000)&&RadioPcmAnalysis.IsValidFrame(0,0,2,48000),"radio graph only actual aligned frame length");
Check(!RadioPcmAnalysis.IsValidFrame(4096,3840,2,48000)&&!RadioPcmAnalysis.IsValidFrame(7,4096,2,48000)&&!RadioPcmAnalysis.IsValidFrame(384008,400000,2,48000),"radio graph rejects over-capacity partial and oversized frames");
Check(!RadioPcmAnalysis.IsValidFrame(8,8,0,48000)&&!RadioPcmAnalysis.IsValidFrame(8,8,2,4000),"radio graph validates stream format");
var radioPcmFixture=new RadioPcmAnalysis(48000,1);
var radioLevels=new float[24];
Check(!radioPcmFixture.TryCopy(radioLevels,out var noRadioBass)&&noRadioBass==0,"radio analysis has no fabricated data before a frame");
radioPcmFixture.Feed(spectrumBass);
Check(radioPcmFixture.TryCopy(radioLevels,out var measuredRadioBass)&&measuredRadioBass>.15&&radioLevels.Take(8).Max()>.5,"radio own-stream PCM bass and spectrum");
Check(radioPcmFixture.TryCopyRetro(retroWave,out retroFirst,out retroSecond,out retroChannels)&&retroChannels==1&&retroFirst>.4,"radio PCM exposes same measured retro snapshot");
radioPcmFixture.Invalidate();
Check(!radioPcmFixture.TryCopyRetro(retroWave,out retroFirst,out retroSecond,out retroChannels)&&retroWave.All(x=>x==0)&&retroChannels==0,"radio retro snapshot invalidates on stop");
Check(!radioPcmFixture.TryCopy(radioLevels,out noRadioBass)&&noRadioBass==0&&radioLevels.All(x=>x==0),"radio pause or stop invalidates old analysis");


var radioRoute=new RadioRouteState();
Check(!radioRoute.Current.Graph&&!radioRoute.Current.Play,"radio starts on stopped native route");
var pausedGraph=radioRoute.Change(true,false);
Check(radioRoute.IsCurrent(pausedGraph)&&!radioRoute.CanStart(pausedGraph),"radio graph selection while paused never autoplays");
var playingGraph=radioRoute.Change(true,true);
Check(radioRoute.CanStart(playingGraph)&&!radioRoute.IsCurrent(pausedGraph),"radio explicit play supersedes prior paused request");
var nativeFallback=radioRoute.Change(false,true);
Check(!radioRoute.IsCurrent(playingGraph)&&radioRoute.CanStart(nativeFallback)&&!nativeFallback.Graph,"radio late graph open cannot replace native fallback");
var radioStopped=radioRoute.Change(false,false);
Check(!radioRoute.CanStart(nativeFallback)&&!radioRoute.CanStart(radioStopped),"radio stop invalidates all pending play requests");


Check(RadioLogoPolicy.Parse("https://example.com/radio.png")!=null&&RadioLogoPolicy.Parse("http://example.com/logo.jpg")!=null,"radio logo eligible public default-port metadata URL");
Check(RadioLogoPolicy.Parse("https://user:pass@example.com/logo.png")==null&&RadioLogoPolicy.Parse("https://example.com:8443/logo.png")==null&&RadioLogoPolicy.Parse("file:///C:/logo.png")==null,"radio logo credentials special ports and file rejected");
Check(new[]{"http://127.1/a","http://2130706433/a","http://192.168.1.1/a","http://[::1]/a","http://[::ffff:10.0.0.1]/a","http://metadata.local/a","http://router/a"}.All(x=>RadioLogoPolicy.Parse(x)==null),"radio logo private literal loopback and local DNS refused");
Check(RadioLogoPolicy.IsPublic(System.Net.IPAddress.Parse("8.8.8.8"))&&RadioLogoPolicy.IsPublic(System.Net.IPAddress.Parse("2606:4700:4700::1111"))&&!RadioLogoPolicy.IsPublic(System.Net.IPAddress.Parse("100.64.0.1"))&&!RadioLogoPolicy.IsPublic(System.Net.IPAddress.Parse("fe80::1")),"radio logo public addresses only");
Check(!RadioLogoPolicy.ResolvedPublic([System.Net.IPAddress.Parse("8.8.8.8"),System.Net.IPAddress.Parse("169.254.169.254")]),"radio logo DNS mixed public and private refused");
var radioLogoBase=new Uri("https://example.com/logo.png");
Check(RadioLogoPolicy.Redirect(radioLogoBase,new Uri("/icon.png",UriKind.Relative))?.AbsoluteUri=="https://example.com/icon.png"&&RadioLogoPolicy.Redirect(radioLogoBase,new Uri("https://127.0.0.1/logo.png"))==null&&RadioLogoPolicy.Redirect(radioLogoBase,new Uri("http://example.com/logo.png"))==null,"radio logo validates redirect and blocks TLS downgrade");
Check(RadioLogoPolicy.AllowsContent("image/png")&&!RadioLogoPolicy.AllowsContent("image/svg+xml")&&!RadioLogoPolicy.AllowsContent("text/html"),"radio logo only raster content type");
Check(RadioLogoPolicy.AcceptDimensions(1024,1024)&&!RadioLogoPolicy.AcceptDimensions(5000,32)&&!RadioLogoPolicy.AcceptDimensions(4096,4096),"radio logo decoded dimensions and area bounded");
byte[] logoHeader=[137,80,78,71,13,10,26,10,0,0,0,0];
Check(await RadioLogoClient.ReadRasterAsync(new MemoryStream(logoHeader),CancellationToken.None)!=null&&await RadioLogoClient.ReadRasterAsync(new MemoryStream("<html>not an image</html>"u8.ToArray()),CancellationToken.None)==null,"radio logo validates binary signature without network");
byte[] bigLogo=new byte[RadioLogoPolicy.MaxBytes+1];logoHeader.CopyTo(bigLogo,0);
Check(await RadioLogoClient.ReadRasterAsync(new MemoryStream(bigLogo),CancellationToken.None)==null,"radio logo streaming hard size cap");


Check(MiniPlayerLayout.Size(MiniPlayback.Music,1)==new MiniWindowSize(490,390)&&MiniPlayerLayout.Size(MiniPlayback.Radio,1)==new MiniWindowSize(490,320),"both retro minis have room for shared volume and music seek");
Check(MiniPlayerLayout.Size(MiniPlayback.Music,1.5,600,400)==new MiniWindowSize(600,400)&&MiniPlayerLayout.Size(MiniPlayback.Music,double.NaN)==new MiniWindowSize(490,390),"mini default dimensions respect DPI and display work area");
Check(MiniPlayerLayout.SeekMilliseconds(22.5,120000)==22500&&MiniPlayerLayout.SeekMilliseconds(200,120000)==120000&&MiniPlayerLayout.SeekMilliseconds(-1,120000)==0&&MiniPlayerLayout.SeekMilliseconds(double.NaN,120000)==0,"mini seek converts and clamps actual track time");
Check(MiniPlayerLayout.NeedsMeter(true,true)&&!MiniPlayerLayout.NeedsMeter(false,true)&&!MiniPlayerLayout.NeedsMeter(true,false),"mini meter runs only while visible and playing");
Check(MiniPlayerLayout.LevelSegments(null)==0&&MiniPlayerLayout.LevelSegments(0)==0&&MiniPlayerLayout.LevelSegments(double.NaN)==0&&MiniPlayerLayout.LevelSegments(.001)==0,"mini meter is neutral without measured signal");
Check(MiniPlayerLayout.LevelSegments(1)==10&&MiniPlayerLayout.LevelSegments(.1)==6&&MiniPlayerLayout.LevelSegments(.01)==2,"mini meter uses measured dBFS levels only");
var miniTimers=new MiniPlayerTimers();
var miniNow=new DateTimeOffset(2026,12,25,12,0,0,TimeSpan.Zero);
Check(!miniTimers.Any&&miniTimers.Remaining(MiniPlayback.Radio,miniNow)==TimeSpan.Zero,"mini timers start inactive");
miniTimers.Start(MiniPlayback.Radio,30,miniNow);miniTimers.Start(MiniPlayback.Music,60,miniNow);
Check(miniTimers.Remaining(MiniPlayback.Radio,miniNow.AddMinutes(10))==TimeSpan.FromMinutes(20)&&miniTimers.Remaining(MiniPlayback.Music,miniNow.AddMinutes(10))==TimeSpan.FromMinutes(50),"mini timers independent countdowns");
Check(miniTimers.TakeExpired(MiniPlayback.Radio,miniNow.AddMinutes(30))&&!miniTimers.TakeExpired(MiniPlayback.Radio,miniNow.AddMinutes(31))&&miniTimers.Remaining(MiniPlayback.Music,miniNow.AddMinutes(30))==TimeSpan.FromMinutes(30),"mini timer one-shot expiration only matching playback");
miniTimers.Extend(MiniPlayback.Music,15,miniNow.AddMinutes(30));
Check(miniTimers.Remaining(MiniPlayback.Music,miniNow.AddMinutes(30))==TimeSpan.FromMinutes(45),"mini timer extend active remaining");
Check(miniTimers.Cancel(MiniPlayback.Music)&&!miniTimers.Any,"mini timer cancel never expires");
try{miniTimers.Start(MiniPlayback.Radio,721,miniNow);throw new Exception("Invalid timer accepted");}
catch(ArgumentOutOfRangeException){Check(!miniTimers.Any,"mini timer duration bounded");}

var inventory=CodecInventory.Build([("Z decoder",new[]{"H264","h264"," ","HEVC"}),("A decoder",new[]{"AAC"}),(" ",Array.Empty<string>())]);
Check(inventory.Count==2&&!inventory.Limited&&inventory.Text.StartsWith("A decoder")&&inventory.Text.Contains("H264 · HEVC")&&!inventory.Text.Contains("h264"),"codec inventory orders entries and deduplicates subtypes");
var emptyInventory=CodecInventory.Build([]);
Check(emptyInventory.Count==0&&emptyInventory.Text==""&&!emptyInventory.Limited,"codec inventory empty is honest");
var hugeInventory=CodecInventory.Build(Enumerable.Range(0,200).Select(i=>("Decoder "+i,(IEnumerable<string>)new[]{"H264"})));
Check(hugeInventory.Count==CodecInventory.MaxCodecs&&hugeInventory.Limited,"codec inventory row limit");
var largeSubtypes=CodecInventory.Build([("Decoder",Enumerable.Range(0,25).Select(i=>"type"+i))]);
Check(largeSubtypes.Limited&&!largeSubtypes.Text.Contains("type16"),"codec inventory subtype limit");
var largeNames=CodecInventory.Build([(new string('a',1000),new[]{new string('b',1000)})]);
Check(largeNames.Limited&&largeNames.Text.Length<200,"codec inventory display text bounded");

var tvSlot=new LivePlaybackSlot<LiveLeaseFixture>();
Check(tvSlot.Current==null,"TV playback slot initially empty");
var tvFirst=new LiveLeaseFixture();
tvFirst.OnDispose=()=>Check(!tvSlot.IsCurrent(tvFirst),"TV playback invalidates callbacks before dispose");
tvSlot.Own(tvFirst);
Check(tvSlot.IsCurrent(tvFirst),"TV explicit source owns single playback");
var tvSecond=new LiveLeaseFixture();
try{tvSlot.Own(tvSecond);throw new Exception("Second TV lease was accepted");}
catch(InvalidOperationException){Check(tvSlot.IsCurrent(tvFirst)&&tvFirst.Disposals==0,"TV refuses a second simultaneous lease");}
tvSlot.Clear();
Check(tvFirst.Disposals==1&&tvSlot.Current==null,"TV release disposes exactly once");
tvSlot.Own(tvSecond);
Check(tvSlot.IsCurrent(tvSecond)&&!tvSlot.IsCurrent(tvFirst),"TV source switch rejects stale player");
tvSlot.Clear();tvSlot.Clear();
Check(tvSecond.Disposals==1&&tvSlot.Current==null,"TV repeated stop is harmless");

var tvGallery=new TvLogoGalleryState(null);
Check(tvGallery.Selected==null&&tvGallery.Visible.Length==9&&tvGallery.Count==TvLogos.Files.Length,"TV gallery first page bounded no implicit assignment");
tvGallery.Move(int.MaxValue);
Check(tvGallery.Index==tvGallery.Pages-1&&tvGallery.Visible.Length is >0 and <=9,"TV gallery last page clamped");
tvGallery.Move(int.MinValue);
Check(tvGallery.Index==0,"TV gallery previous clamps");
tvGallery.Filter(" ZDF ");
Check(tvGallery.Visible.Length>0&&tvGallery.Visible.All(x=>x.Contains("zdf",StringComparison.OrdinalIgnoreCase))&&tvGallery.Index==0,"TV gallery filename search case-insensitive trimmed");
Check(tvGallery.Choose("ZDF.PNG")&&tvGallery.Selected=="zdf.png"&&TvLogos.ImageUri("ZDF.PNG")?.AbsolutePath.EndsWith("/zdf.png")==true,"TV gallery explicit canonical selection");
tvGallery.Filter("not-an-existing-logo");
Check(tvGallery.Count==0&&tvGallery.Visible.Length==0&&tvGallery.Selected=="zdf.png"&&!tvGallery.Choose("ard.png"),"TV gallery empty search retains explicit choice and rejects off-page choice");
var restoredGallery=new TvLogoGalleryState("ZDF.PNG");
Check(restoredGallery.Visible.Contains("zdf.png")&&restoredGallery.Selected=="zdf.png"&&TvLogos.Manual("zdf.de","ZDF",new Dictionary<string,string>{{"id:zdf-de","ZDF.PNG"}})=="zdf.png","TV gallery stored choice opened on correct page");
Check(new TvLogoGalleryState("../other.png").Selected==null&&TvLogos.Manual("","ZDF",new Dictionary<string,string>{{"name:zdf","../other.png"}})==null,"TV gallery invalid filename never selected");

var backupDir=Path.Combine(Path.GetTempPath(),"nebula-public-backup-"+Guid.NewGuid().ToString("N"));
var backupStore=Path.Combine(backupDir,"store");
var backupFile=Path.Combine(backupDir,"export.json");
try
{
    Directory.CreateDirectory(backupStore);
    var emptyPublic=PublicBackupStore.Capture(backupStore);
    Check(emptyPublic.Playlists.Lists.Count==0&&emptyPublic.RadioFavorites.Count==0&&emptyPublic.BrowserFavorites.Count==0,"public backup missing stores are empty");
    string radioFile=Path.Combine(backupStore,"radio-favorites.json");
    File.WriteAllText(radioFile,"[{\"Name\":\"Station\",\"Url\":\"https://example.org/radio\"}]");
    File.WriteAllText(Path.Combine(backupStore,"browser-favorites.json"),"[{\"Title\":\"Home\",\"Address\":\"https://example.org/\"}]");
    File.WriteAllText(Path.Combine(backupStore,"guide-order.json"),"[\"zdf.de\",\"ard.de\"]");
    File.WriteAllText(Path.Combine(backupStore,"tv-logos.json"),"{\"id:zdf-de\":\"zdf.png\"}");
    File.WriteAllText(Path.Combine(backupStore,"private-placeholder.json"),"{\"private_marker\":1}");
    var publicListId=Guid.NewGuid();
    var publicPlaylist=new PlaylistLibrary([new(publicListId,"My channels",[new("Example","Group","id","","", [new("https://example.org/tv","Test")])])],publicListId);
    File.WriteAllText(Path.Combine(backupStore,"playlists.json"),System.Text.Json.JsonSerializer.Serialize(publicPlaylist));
    var captured=PublicBackupStore.Capture(backupStore);
    Check(captured.Playlists.Active?.Id==publicListId&&captured.Playlists.Active.Channels.Single().Sources.Single().Url=="https://example.org/tv","public backup retains actual user playlist and active id");
    Check(captured.RadioFavorites.Single().Name=="Station"&&captured.GuideOrder.SequenceEqual(new[]{"zdf.de","ard.de"})&&captured.TvLogos.Count==1,"public backup captures allowlisted stores");
    PublicBackupStore.Export(backupStore,backupFile);
    var savedBackup=PublicBackupStore.Open(backupFile);
    Check(savedBackup.Format==PublicBackupStore.Format&&savedBackup.Version==1&&savedBackup.Data.BrowserFavorites.Single().Title=="Home","public backup export and versioned round trip");
    Check(!File.ReadAllText(backupFile).Contains("private_marker"),"public backup never traverses arbitrary app files");
    try{PublicBackupStore.Export(backupStore,radioFile);throw new Exception("Export inside store accepted");}
    catch(InvalidDataException){Check(PublicBackupStore.Capture(backupStore).RadioFavorites.Single().Name=="Station","public backup refuses export over app store");}
    var replacement=savedBackup with {Data=savedBackup.Data with {RadioFavorites=[new("New","https://example.org/new")],GuideOrder=["ard.de"],BrowserFavorites=[]}};
    PublicBackupStore.Queue(backupStore,replacement);
    Check(PublicBackupStore.HasPending(backupStore)&&PublicBackupStore.Capture(backupStore).RadioFavorites.Single().Name=="Station","public restore queued without editing current settings");
    try{PublicBackupStore.Queue(backupStore,replacement);throw new Exception("Pending replacement overwritten");}
    catch(InvalidOperationException){Check(PublicBackupStore.HasPending(backupStore),"public restore refuses to overwrite a pending operation");}
    Check(PublicBackupStore.ApplyPending(backupStore)==PublicRestoreResult.Applied&&!PublicBackupStore.HasPending(backupStore),"public restore processes pending journal");
    var after=PublicBackupStore.Capture(backupStore);
    Check(after.RadioFavorites.Single().Name=="New"&&after.BrowserFavorites.Count==0&&after.GuideOrder.Single()=="ard.de"&&after.Playlists.Active?.Id==publicListId,"public restore replaces validated public sections");
    Check(PublicBackupStore.Open(Path.Combine(backupStore,PublicBackupStore.PreviousFile)).Data.RadioFavorites.Single().Name=="Station"&&File.Exists(Path.Combine(backupStore,"private-placeholder.json")),"public restore preserves previous backup and unrelated file");
    Check(PublicBackupStore.ApplyPending(backupStore)==PublicRestoreResult.None,"public restore no repeated application");
    try{PublicBackupStore.Validate(replacement.Data with {RadioFavorites=[new("bad","file:///test")]});throw new Exception("Non-web address accepted");}
    catch(InvalidDataException){Check(true,"public backup rejects non-web radio address");}
    try{PublicBackupStore.Validate(replacement.Data with {BrowserFavorites=[new("bad","https://user:pass@example.org/")]});throw new Exception("URL userinfo accepted");}
    catch(InvalidDataException){Check(true,"public backup forbids embedded URL credentials");}
    try{PublicBackupStore.Validate(replacement.Data with {Playlists=new([],Guid.NewGuid())});throw new Exception("Dangling playlist id accepted");}
    catch(InvalidDataException){Check(true,"public backup rejects dangling playlist selection");}
    try{PublicBackupStore.Validate(replacement.Data with {TvLogos=new(){{"id:test","../wrong.png"}}});throw new Exception("Invalid logo accepted");}
    catch(InvalidDataException){Check(true,"public backup rejects unlisted logo");}
    try{PublicBackupStore.Queue(backupStore,replacement with {Version=2});throw new Exception("Unsupported version accepted");}
    catch(InvalidDataException){Check(!PublicBackupStore.HasPending(backupStore),"public backup unsupported version never queued");}
    string large=Path.Combine(backupDir,"large.json");
    using(var oversized=File.Create(large))oversized.SetLength(PublicBackupStore.MaxBytes+1L);
    try{PublicBackupStore.Open(large);throw new Exception("Oversized backup accepted");}
    catch(InvalidDataException){Check(true,"public backup byte cap before reading");}
    File.WriteAllText(Path.Combine(backupStore,PublicBackupStore.PendingFile),"{\"Version\":99}");
    Check(PublicBackupStore.ApplyPending(backupStore)==PublicRestoreResult.PendingFailed&&PublicBackupStore.Capture(backupStore).RadioFavorites.Single().Name=="New","invalid pending journal never changes existing settings");
}
finally{Directory.Delete(backupDir,true);}

var guardDir=Path.Combine(Path.GetTempPath(),"nebula-backup-guard-"+Guid.NewGuid().ToString("N"));
try
{
    var beforeGuard=PublicBackupStore.Empty();
    var changedGuard=beforeGuard with {RadioFavorites=[new("New","https://example.org/new")]};
    var guardEnvelope=new PublicBackupEnvelope(PublicBackupStore.Format,1,DateTimeOffset.UtcNow,changedGuard);
    using(var firstScope=PublicBackupStartupScope.Open(guardDir))
    {
        Check(firstScope.Result==PublicRestoreResult.None,"backup startup guard normal start");
        PublicBackupStore.Queue(guardDir,guardEnvelope);
        Check(PublicBackupStore.CanCancelPending(guardDir)&&PublicBackupStore.CancelPending(guardDir)&&!PublicBackupStore.HasPending(guardDir),"backup cancel only a queued restore");
        PublicBackupStore.Queue(guardDir,guardEnvelope);
        using(var secondScope=PublicBackupStartupScope.Open(guardDir))
        {
            Check(secondScope.Result==PublicRestoreResult.Deferred&&PublicBackupStore.HasPending(guardDir),"backup restore deferred while another instance holds the app store");
            Check(PublicBackupStore.Capture(guardDir).RadioFavorites.Count==0,"backup deferred startup leaves data unchanged");
        }
    }
    using(var nextScope=PublicBackupStartupScope.Open(guardDir))
        Check(nextScope.Result==PublicRestoreResult.Applied&&PublicBackupStore.Capture(guardDir).RadioFavorites.Count==1,"backup next exclusive startup applies pending restore");
    File.WriteAllText(Path.Combine(guardDir,PublicBackupStore.PendingFile),System.Text.Json.JsonSerializer.Serialize(new PublicRestoreJournal(1,changedGuard,beforeGuard,true)));
    Check(!PublicBackupStore.CanCancelPending(guardDir)&&!PublicBackupStore.CancelPending(guardDir),"backup recovery journal cannot be cancelled");
    using(var recoveryScope=PublicBackupStartupScope.Open(guardDir))
        Check(recoveryScope.Result==PublicRestoreResult.FailedRolledBack&&PublicBackupStore.Capture(guardDir).RadioFavorites.Count==0,
            "backup startup resumes durable rollback");
}
finally{Directory.Delete(guardDir,true);}

var diagnosticDir=Path.Combine(Path.GetTempPath(),"nebula-diagnostic-"+Guid.NewGuid().ToString("N"));
var diagnosticStore=Path.Combine(diagnosticDir,"store");
try
{
    var log=new PublicDiagnosticLog(diagnosticStore,256);
    Check(!log.LoadOptions().Enabled&&!Directory.Exists(diagnosticStore),"diagnostics default off and no files created");
    using(var service=new PublicDiagnosticService(log))
    {
        Check(service.Completion.IsCompleted&&!service.Record(DiagnosticModule.App,DiagnosticCode.Started)&&!Directory.Exists(diagnosticStore),"disabled diagnostics has no worker or log writes");
        service.SetOptions(new(true,DiagnosticModule.Radio));
        Check(log.LoadOptions().Enabled&&log.LoadOptions().Modules==DiagnosticModule.Radio,"diagnostics persists opt-in and module filter");
        Check(!service.Record(DiagnosticModule.Browser,DiagnosticCode.Opened)&&!service.Record(DiagnosticModule.Radio,(DiagnosticCode)999),"diagnostics drops disabled module and unknown event code");
        Check(service.Record(DiagnosticModule.Radio,DiagnosticCode.Started)&&service.Emergency(DiagnosticModule.Radio,DiagnosticCode.Failed),"diagnostics accepts explicitly enabled fixed event");
        log.SaveOptions(new(false,DiagnosticModule.Radio));
        Check(!service.Emergency(DiagnosticModule.Radio,DiagnosticCode.Failed),"diagnostics checks persisted opt-in before writing across instances");
        service.SetOptions(new(false,DiagnosticModule.Radio));await service.Completion;
        Check(!service.Record(DiagnosticModule.Radio,DiagnosticCode.Started)&&!log.LoadOptions().Enabled,"diagnostics disable immediately blocks new writes");
    }
    var nowDiagnostic=new DateTimeOffset(2026,12,25,12,0,0,TimeSpan.Zero);
    var diagEntry=new DiagnosticEntry(nowDiagnostic,DiagnosticModule.LiveTv,DiagnosticCode.Opened);
    var validLine=PublicDiagnosticLog.Format(diagEntry);
    Check(PublicDiagnosticLog.SafeLine(validLine)&&validLine.Contains("2026-12-25T12:00:00.000Z")&&!PublicDiagnosticLog.SafeLine(validLine+" | https://example.org/private"),"diagnostics only accepts exact fixed-format UTC rows");
    Check(!PublicDiagnosticLog.SafeLine("2026-12-25T12:00:00.000Z | 2 | Started")&&!log.Append(new(nowDiagnostic,DiagnosticModule.All,DiagnosticCode.Failed)),"diagnostics rejects numeric and multi-module forged rows");
    log.Clear();
    bool allWritten=true;
    for(int i=0;i<30;i++)allWritten&=log.Append(new(nowDiagnostic.AddSeconds(i),DiagnosticModule.LiveTv,DiagnosticCode.Opened));
    string currentDiag=Path.Combine(diagnosticStore,PublicDiagnosticLog.CurrentFile),previousDiag=Path.Combine(diagnosticStore,PublicDiagnosticLog.PreviousFile);
    Check(allWritten&&File.Exists(previousDiag)&&new FileInfo(currentDiag).Length<=256&&new FileInfo(previousDiag).Length<=256,"diagnostics rotates at two bounded files");
    Check(log.Preview().Contains("12:00:29.000Z")&&!log.Preview().Contains("12:00:00.000Z"),"diagnostics preview keeps latest bounded records");
    File.WriteAllText(currentDiag,validLine+"\nRAW PRIVATE CONTENT https://example.org/\n");
    string diagExport=Path.Combine(diagnosticDir,"export.txt");
    log.Export(diagExport);
    Check(File.ReadAllText(diagExport).Contains(validLine)&&!File.ReadAllText(diagExport).Contains("RAW PRIVATE CONTENT"),"diagnostics export filters non-event content");
    try{log.Export(Path.Combine(diagnosticStore,"overlap.txt"));throw new Exception("Export inside store accepted");}
    catch(InvalidDataException){Check(!File.Exists(Path.Combine(diagnosticStore,"overlap.txt")),"diagnostics export cannot overwrite app store");}
    File.WriteAllText(Path.Combine(diagnosticStore,"unrelated.json"),"{}");
    log.Clear();log.Clear();
    Check(log.Preview()==""&&File.Exists(Path.Combine(diagnosticStore,"unrelated.json"))&&File.Exists(Path.Combine(diagnosticStore,PublicDiagnosticLog.OptionsFile)),"diagnostics clear removes only its two log files");
    using(var oversized=File.Create(currentDiag))oversized.SetLength(257);
    Check(!log.Append(diagEntry)&&new FileInfo(currentDiag).Length==257,"diagnostics does not truncate unexpected oversized external log");
}
finally{Directory.Delete(diagnosticDir,true);}

Check(VideoTransportMath.Next(VideoAspectMode.Fit)==VideoAspectMode.Fill&&VideoTransportMath.Next(VideoAspectMode.Fill)==VideoAspectMode.Zoom&&
    VideoTransportMath.Next(VideoAspectMode.Zoom)==VideoAspectMode.FourThree&&VideoTransportMath.Next(VideoAspectMode.FourThree)==VideoAspectMode.SixteenNine&&
    VideoTransportMath.Next(VideoAspectMode.SixteenNine)==VideoAspectMode.Fit&&VideoTransportMath.Next((VideoAspectMode)99)==VideoAspectMode.Fit,"video aspect cycles fit stretch zoom 4:3 and 16:9 safely");
Check(VideoTransportMath.FixedAspect(1920,1080,VideoAspectMode.FourThree)==(1440d,1080d)&&
    VideoTransportMath.FixedAspect(1200,900,VideoAspectMode.SixteenNine)==(1200d,675d)&&
    VideoTransportMath.FixedAspect(1920,1080,VideoAspectMode.Fit)==null&&VideoTransportMath.FixedAspect(0,100,VideoAspectMode.FourThree)==null,
    "forced aspect fits requested ratio inside viewport while natural mode stays unconstrained");
Check(VideoTransportMath.ShowFocusedControls(true,false,false,TimeSpan.FromSeconds(2))&&
    !VideoTransportMath.ShowFocusedControls(true,false,false,TimeSpan.FromSeconds(5))&&
    VideoTransportMath.ShowFocusedControls(false,false,false,TimeSpan.FromSeconds(20))&&
    VideoTransportMath.ShowFocusedControls(true,true,false,TimeSpan.FromSeconds(20))&&
    VideoTransportMath.ShowFocusedControls(true,false,true,TimeSpan.FromSeconds(20)),
    "focused video controls hide only while playing and idle without pointer or pending seek");
Check(VideoTransportMath.Volume(.4)==.4&&VideoTransportMath.Volume(-1)==0&&VideoTransportMath.Volume(2)==1&&VideoTransportMath.Volume(double.NaN)==1,"video per-player volume bounds");
var vidDuration=TimeSpan.FromMinutes(2);
Check(VideoTransportMath.TryStep(true,vidDuration,TimeSpan.FromSeconds(30),1,out var jump)&&jump==TimeSpan.FromSeconds(40),"video forward ten seconds");
Check(VideoTransportMath.TryStep(true,vidDuration,TimeSpan.FromSeconds(30),-1,out jump)&&jump==TimeSpan.FromSeconds(20),"video backward ten seconds");
Check(VideoTransportMath.TryStep(true,vidDuration,TimeSpan.FromSeconds(2),-1,out jump)&&jump==TimeSpan.Zero,"video seek clamps beginning");
Check(VideoTransportMath.TryStep(true,vidDuration,TimeSpan.FromSeconds(117),1,out jump)&&jump==vidDuration,"video seek clamps end");
Check(!VideoTransportMath.TryStep(false,vidDuration,TimeSpan.Zero,1,out _)&&!VideoTransportMath.TryStep(true,TimeSpan.Zero,TimeSpan.Zero,1,out _)&&
    !VideoTransportMath.TryStep(true,vidDuration,TimeSpan.Zero,3,out _),"video seek rejects unsupported media duration and direction");
Check(VideoTransportMath.TryStep(true,TimeSpan.MaxValue,TimeSpan.MaxValue-TimeSpan.FromSeconds(1),1,out jump)&&jump==TimeSpan.MaxValue&&
    !VideoTransportMath.TryStep(true,vidDuration,vidDuration,1,out _),"video seek handles extreme duration without overflow");

var compactNormal=new WindowPresentationState().WithCompact(true);
Check(compactNormal.Compact&&compactNormal.Video&&!compactNormal.FullScreen&&compactNormal.Mode==WindowMode.Compact,"compact video uses exclusive native mode");
Check(compactNormal.WithCompact(false).Mode==WindowMode.Normal&&!compactNormal.WithCompact(false).Video,"compact exit restores normal video view");
var compactFocused=new WindowPresentationState().WithVideo(true).WithCompact(true);
Check(compactFocused.WithCompact(false).Mode==WindowMode.FullScreen&&compactFocused.WithCompact(false).Video,"compact exit restores focused fullscreen video");
var compactApp=new WindowPresentationState().WithApp(true).WithCompact(true);
Check(compactApp.WithCompact(false).App&&!compactApp.WithCompact(false).Video&&compactApp.WithCompact(false).Mode==WindowMode.FullScreen,"compact exit preserves app fullscreen intent");
Check(compactFocused.WithCompact(true).WithCompact(false).Video,"repeated compact entry does not overwrite prior focus");
Check(compactApp.WithVideo(false).Mode==WindowMode.FullScreen&&!compactApp.WithVideo(false).Compact,"stop compact video preserves independent app fullscreen");
Check(compactNormal.WithVideo(false).Mode==WindowMode.Normal&&compactFocused.ExitAll().Mode==WindowMode.Normal,"stop or global reset cannot leave stale compact state");

var deferred=new DeferredSetup();
int setupCount=0;
Check(!deferred.IsReady&&setupCount==0,"deferred module no initialization at construction");
bool reentered=true;
Check(deferred.Ensure(()=>{setupCount++;reentered=deferred.Ensure(()=>setupCount++);})&&!reentered&&deferred.IsReady&&setupCount==1,"deferred module allows one first-use setup and rejects reentrancy");
Check(deferred.Ensure(()=>setupCount++)&&setupCount==1,"deferred module cannot be set up twice");
var retrySetup=new DeferredSetup();
try{retrySetup.Ensure(()=>throw new IOException());throw new Exception("Setup failure swallowed");}
catch(IOException){Check(!retrySetup.IsReady&&retrySetup.Ensure(()=>setupCount++)&&setupCount==2,"failed lazy initialization can be retried");}
var preferenceDir=Directory.CreateTempSubdirectory("nebula-preferences-");
try
{
    var small=Path.Combine(preferenceDir.FullName,"prefs.json");
    File.WriteAllText(small,"[\"a\",\"b\"]");
    Check(BoundedPreferences.Read<List<string>>(small,64).SequenceEqual(new[]{"a","b"}),"small preference json round trip");
    using(var oversized=File.Create(small))oversized.SetLength(65);
    try{BoundedPreferences.Read<List<string>>(small,64);throw new Exception("oversized preference accepted");}
    catch(InvalidDataException){Check(new FileInfo(small).Length==65,"preference byte guard preserves oversized file");}
    File.WriteAllText(small,"null");
    try{BoundedPreferences.Read<List<string>>(small,64);throw new Exception("null preference accepted");}
    catch(InvalidDataException){Check(File.ReadAllText(small)=="null","preference invalid object is not rewritten");}
    using(var oversized=File.Create(small))oversized.SetLength(256*1024+1L);
    try{BrowserLibrary.Read(small);throw new Exception("oversized bookmarks accepted");}
    catch(InvalidDataException){Check(new FileInfo(small).Length==256*1024+1L,"browser favorites bounded without truncation");}
    try{CommanderLibrary.Read(small,preferenceDir.FullName);throw new Exception("oversized commander settings accepted");}
    catch(InvalidDataException){Check(new FileInfo(small).Length==256*1024+1L,"commander preferences bounded without truncation");}
}
finally{preferenceDir.Delete(true);}

var radioEndpoints=RadioBrowserClient.Endpoints(new[]{"DE2.API.RADIO-BROWSER.INFO.","de2.api.radio-browser.info","fake.api.radio-browser.info.evil.test","https://bad.api.radio-browser.info","de3.api.radio-browser.info"});
Check(radioEndpoints.Length<=4&&radioEndpoints.Contains("https://de1.api.radio-browser.info")&&radioEndpoints.Contains("https://all.api.radio-browser.info")&&radioEndpoints.All(x=>x.EndsWith(".api.radio-browser.info")),"radio endpoints bounded and fallback retained");
Check(RadioBrowserClient.SearchPath("A&B").Contains("name=A%26B&limit=60"),"radio search query properly encoded");
try{RadioBrowserClient.SearchPath(new string('x',513));throw new Exception("long search accepted");}
catch(ArgumentException){Check(true,"radio term bound");}
using(var content=new System.Net.Http.StringContent("""[{"name":"Sample","url":"https://example.org/raw","url_resolved":"https://example.org/resolved","bitrate":128,"stationuuid":"station-a","favicon":"https://example.org/icon.png"},{"name":"skip","url":"file:///invalid"},{"url":"https://example.org/other"}]"""))
{
    var list=await RadioBrowserClient.ReadPageAsync(content,CancellationToken.None);
    Check(list.Count==2&&list[0].Url=="https://example.org/resolved"&&list[0].Bitrate=="128 kbps"&&list[0].StationUuid=="station-a"&&list[1].Name=="example.org","radio page uses resolved URL and original metadata");
}
using(var many=new System.Net.Http.StringContent("["+string.Join(",",Enumerable.Repeat("{\"url\":\"https://example.org/r\"}",65))+"]"))
    Check((await RadioBrowserClient.ReadPageAsync(many,CancellationToken.None)).Count==60,"radio result limit even if remote exceeds requested page");
using(var huge=new System.Net.Http.ByteArrayContent(new byte[RadioBrowserClient.MaxResponseBytes+1]))
{
    try{await RadioBrowserClient.ReadPageAsync(huge,CancellationToken.None);throw new Exception("oversized radio response accepted");}
    catch(InvalidDataException){Check(true,"radio response byte limit");}
}
using(var chunked=new System.Net.Http.StreamContent(new RadioFixtureNonSeekStream(new byte[RadioBrowserClient.MaxResponseBytes+1])))
{
    try{await RadioBrowserClient.ReadPageAsync(chunked,CancellationToken.None);throw new Exception("chunked oversized radio response accepted");}
    catch(InvalidDataException){Check(chunked.Headers.ContentLength==null,"radio body limit for unknown content length");}
}
using(var canceled=new System.Net.Http.StringContent("[]"))
{
    try{await RadioBrowserClient.ReadPageAsync(canceled,new CancellationToken(true));throw new Exception("canceled radio response accepted");}
    catch(OperationCanceledException){Check(true,"radio response respects cancellation");}
}
using(var malformed=new System.Net.Http.StringContent("{}"))
{
    try{await RadioBrowserClient.ReadPageAsync(malformed,CancellationToken.None);throw new Exception("non-array radio response accepted");}
    catch(System.Text.Json.JsonException){Check(true,"radio response schema validation");}
}
var radioDir=Directory.CreateTempSubdirectory("nebula-radio-favorites-");
try
{
    var path=Path.Combine(radioDir.FullName,"radio-favorites.json");
    Check(RadioFavoriteStore.Read(path).Count==0,"missing favorites starts empty");
    RadioFavoriteStore.Save(path,new[]{new RadioStation{Name="My local station",Url="http://127.0.0.1:8000/r",StationUuid="local",Favicon="https://example.org/f.png"}});
    var list=RadioFavoriteStore.Read(path);
    Check(list.Count==1&&list[0].StationUuid=="local"&&list[0].Url=="http://127.0.0.1:8000/r","radio favorites round trip retains custom local URL");
    var original=File.ReadAllText(path);
    try{RadioFavoriteStore.Save(path,new[]{new RadioStation{Name="invalid",Url="file:///not-an-audio-stream"}});throw new Exception("invalid favorite accepted");}
    catch(InvalidDataException){Check(File.ReadAllText(path)==original,"invalid favorite cannot replace original");}
    File.WriteAllText(path,"[{\"Name\":\"valid\",\"Url\":\"https://example.org/ok\"},null]");
    var bad=File.ReadAllText(path);
    try{RadioFavoriteStore.Read(path);throw new Exception("partial favorite list accepted");}
    catch(InvalidDataException){Check(File.ReadAllText(path)==bad,"partially invalid list rejected without dropping original entries");}
    using(var oversized=File.Create(path))oversized.SetLength(RadioFavoriteStore.MaxBytes+1L);
    try{RadioFavoriteStore.Read(path);throw new Exception("oversized radio favorites accepted");}
    catch(InvalidDataException){Check(new FileInfo(path).Length==RadioFavoriteStore.MaxBytes+1L,"oversized favorites preserve original");}
    var row="{\"Url\":\"https://example.org/r\"}";
    var excess=System.Text.Encoding.UTF8.GetBytes("["+string.Join(",",Enumerable.Repeat(row,RadioFavoriteStore.MaxCount+1))+"]");
    try{RadioFavoriteStore.Decode(excess);throw new Exception("too many favorites accepted");}
    catch(InvalidDataException){Check(true,"favorites count bound before loading excess items");}
}
finally{radioDir.Delete(true);}

using(var source=new MemoryStream(new byte[64]))
using(var destination=new MemoryStream())
{
    await LiveFeedStorage.CopyBoundedAsync(source,destination,64,CancellationToken.None);
    Check(destination.Length==64,"live feed bounded copy accepts exact limit");
}
using(var source=new MemoryStream(new byte[65]))
using(var destination=new MemoryStream())
{
    try{await LiveFeedStorage.CopyBoundedAsync(source,destination,64,CancellationToken.None);throw new Exception("oversized feed copied");}
    catch(InvalidDataException){Check(destination.Length<=64,"live feed bounded copy refuses excess bytes");}
}
using(var source=new MemoryStream(new byte[64]))
using(var destination=new MemoryStream())
{
    try{await LiveFeedStorage.CopyBoundedAsync(source,destination,64,new CancellationToken(true));throw new Exception("canceled feed copied");}
    catch(OperationCanceledException){Check(destination.Length==0,"live feed copy respects cancellation");}
}
using(var fixtureReader=new StringReader(new string('a',8191)+"\r\n\rB\nC"))
{
    var lines=new BoundedLiveLines(fixtureReader);
    Check(lines.ReadLine(default)?.Length==8191&&lines.ReadLine(default)==""&&lines.ReadLine(default)=="B"&&lines.ReadLine(default)=="C"&&lines.ReadLine(default)==null,"live line reader preserves CRLF across buffer boundary");
}
using(var fixtureReader=new StringReader(new string('a',LiveFeedStorage.MaxLineChars+1)))
{
    try{new BoundedLiveLines(fixtureReader).ReadLine(default);throw new Exception("oversized feed line accepted");}
    catch(InvalidDataException){Check(true,"live line reader limits huge single line");}
}
var liveFeedDir=Directory.CreateTempSubdirectory("nebula-live-streaming-");
try
{
    var feed=Path.Combine(liveFeedDir.FullName,"stations.m3u");
    File.WriteAllLines(feed,Enumerable.Range(1,3005).Select(i=>$"#EXTINF:-1,Station {i}\nhttps://example.org/tv/{i}"));
    var entries=LiveFeedStorage.ParseFile(feed,"Fixture",default);
    Check(entries.Count==3005&&entries[3004].Name=="Station 3005","streamed M3U preserves large channel list");
    var imported=new PlaylistLibrary([],null).ImportFile("Fixture",feed,default);
    Check(imported.Active?.Channels.Count==3005&&imported.Active.Channels[0].Sources[0].Provider=="Fixture","streamed local M3U import retains metadata");
    var catalog=Path.Combine(liveFeedDir.FullName,"cache.json");
    await LiveFeedStorage.SaveCatalogAsync(catalog,entries,default);
    var restored=await LiveFeedStorage.ReadCatalogAsync(catalog,default);
    Check(restored.Count==entries.Count&&restored[0].Name==entries[0].Name,"streamed television cache round trip");
    var before=File.ReadAllText(catalog);
    try{await LiveFeedStorage.SaveCatalogAsync(catalog,entries,new CancellationToken(true));throw new Exception("canceled cache save accepted");}
    catch(OperationCanceledException){Check(File.ReadAllText(catalog)==before&&!Directory.EnumerateFiles(liveFeedDir.FullName,"*.tmp").Any(),"canceled cache save preserves original and removes temp");}
    using(var oversized=File.Create(feed))oversized.SetLength(LiveFeedStorage.MaxBytes+1L);
    try{LiveFeedStorage.ParseFile(feed,"Fixture",default);throw new Exception("oversized local list accepted");}
    catch(InvalidDataException){Check(new FileInfo(feed).Length==LiveFeedStorage.MaxBytes+1L,"oversized local list rejected without truncation");}
    var libraryPath=Path.Combine(liveFeedDir.FullName,"playlists.json");
    using(var oversized=File.Create(libraryPath))oversized.SetLength(LiveFeedStorage.MaxBytes+1L);
    try{await PlaylistLibrary.ReadAsync(libraryPath);throw new Exception("oversized library accepted");}
    catch(InvalidDataException){Check(new FileInfo(libraryPath).Length==LiveFeedStorage.MaxBytes+1L,"oversized playlist library preserved");}
    using var gzInput=new MemoryStream(compressed.ToArray());
    var streamedGuide=LiveCatalog.Guide(gzInput,DateTimeOffset.Parse("2026-01-01T09:30:00Z"),default);
    Check(streamedGuide.Shows.SequenceEqual(guide)&&gzInput.CanRead,"gzip EPG stream retains exact programme data and caller ownership");
}
finally{liveFeedDir.Delete(true);}

Check(TabletLayoutPolicy.HomeColumns(1200)==3&&TabletLayoutPolicy.HomeColumns(820)==3,"tablet home uses three cards on wide content");
Check(TabletLayoutPolicy.HomeColumns(819)==2&&TabletLayoutPolicy.HomeColumns(560)==2&&TabletLayoutPolicy.HomeColumns(559)==1,"tablet home card breakpoints");
Check(TabletLayoutPolicy.RadioColumns(940)==3&&TabletLayoutPolicy.RadioColumns(939)==2&&TabletLayoutPolicy.RadioColumns(560)==2&&TabletLayoutPolicy.RadioColumns(559)==1,"tablet radio pane breakpoints use content width");
Check(TabletLayoutPolicy.RadioHeight(3,200)==430&&TabletLayoutPolicy.RadioHeight(3,700)==700,"tablet radio wide pane minimum and full available height");
Check(TabletLayoutPolicy.RadioHeight(2,450)==700&&TabletLayoutPolicy.RadioHeight(1,450)==1110,"tablet stacked panes have finite scrollable height");
Check(TabletLayoutPolicy.RadioHeight(2,double.NaN)==700&&TabletLayoutPolicy.RadioHeight(1,double.PositiveInfinity)==1110,"tablet radio avoids infinite layout height");
Check(TabletLayoutPolicy.CompactMusicFilters(559)&&!TabletLayoutPolicy.CompactMusicFilters(560)&&TabletLayoutPolicy.StackHomeActions(439),"tablet music search and home action wrapping");
Check(TabletLayoutPolicy.SplitVideo(720)&&!TabletLayoutPolicy.SplitVideo(719)&&!TabletLayoutPolicy.SplitVideo(double.NaN),"tablet video uses stacked layout below desktop breakpoint");
Check(TabletLayoutPolicy.MediaLayoutHeight(350,true,false)==620&&TabletLayoutPolicy.MediaLayoutHeight(350,false,false)==1080&&TabletLayoutPolicy.MediaLayoutHeight(900,true,false)==900,"tablet video list and controls remain reachable with finite outer scroll");
Check(TabletLayoutPolicy.MediaLayoutHeight(350,false,true)==350&&TabletLayoutPolicy.MediaLayoutHeight(1080,true,true)==1080,"focused video uses exact viewport without tablet margins");
Check(TabletLayoutPolicy.SplitCommander(580)&&!TabletLayoutPolicy.SplitCommander(579)&&TabletLayoutPolicy.CommanderLayoutHeight(250,true)==500&&TabletLayoutPolicy.CommanderLayoutHeight(250,false)==1008,"commander retains equal finite panes on wide and narrow tablet");
Check(TabletLayoutPolicy.CompactBrowserHeader(639)&&!TabletLayoutPolicy.CompactBrowserHeader(640)&&
    TabletLayoutPolicy.CompactDiscoveryHeader(579)&&!TabletLayoutPolicy.CompactDiscoveryHeader(580)&&
    TabletLayoutPolicy.CompactReaderHeader(539)&&!TabletLayoutPolicy.CompactReaderHeader(540),"browser, discovery and ebook keep actions reachable by stacking narrow headers");
Check(TabletLayoutPolicy.HeaderHeight(120)==64&&TabletLayoutPolicy.HeaderHeight(1000)==240&&
    Math.Abs(TabletLayoutPolicy.HeaderHeight(400)-168)<.001&&TabletLayoutPolicy.HeaderHeight(double.NaN)==240,
    "scrollable headers retain finite content viewport on short displays");
Check(TabletLayoutPolicy.DialogHeight(160)==100&&TabletLayoutPolicy.DialogHeight(1000)==420&&
    Math.Abs(TabletLayoutPolicy.DialogHeight(400)-220)<.001&&TabletLayoutPolicy.DialogHeight(double.PositiveInfinity)==280,
    "long dialog scroll region uses bounded available height and initial fallback");
Check(TabletLayoutPolicy.CompactLiveControls(439)&&!TabletLayoutPolicy.CompactLiveControls(440),"tablet live TV source label is kept on its own row in narrow pane");
Check(TabletLayoutPolicy.ShellPadding(1280)==24&&TabletLayoutPolicy.ShellPadding(1000)==16&&TabletLayoutPolicy.ShellPadding(600)==10&&TabletLayoutPolicy.ShellGap(600)==8,"tablet shell uses smaller margins without smaller fonts");
Check(TabletLayoutPolicy.HomeRows(9,3)==3&&TabletLayoutPolicy.HomeRows(9,2)==5&&TabletLayoutPolicy.HomeRows(9,1)==9,"media-center home keeps all nine destinations by adding scroll rows");
Check(TabletLayoutPolicy.CompactHeight(500)&&!TabletLayoutPolicy.CompactHeight(700)&&TabletLayoutPolicy.ShellPadding(1280,500)==8&&TabletLayoutPolicy.ShellGap(1280,500)==6,"short landscape tablet makes room for content");
Check(!TabletLayoutPolicy.CompactHeight(double.NaN)&&TabletLayoutPolicy.HomeRows(0,0)==1,"initial unmeasured layout uses safe defaults");
Check(TabletLayoutPolicy.SplitMusic(1000)&&TabletLayoutPolicy.SplitMusic(800)&&!TabletLayoutPolicy.SplitMusic(799),"music player uses two panes when wide and stacked controls when narrow");
Check(Math.Abs(TabletLayoutPolicy.MusicListHeight(400,false)-220)<.0001&&TabletLayoutPolicy.MusicListHeight(320,true)==200&&TabletLayoutPolicy.MusicListHeight(900,true)==620,"music lists remain explicitly bounded and scrollable on tablet and desktop");
Check(!TabletLayoutPolicy.SplitMusic(double.NaN)&&TabletLayoutPolicy.MusicListHeight(0,false)==264&&TabletLayoutPolicy.MusicListHeight(double.PositiveInfinity,true)==300,"music responsive layout safely handles initial unmeasured viewport");

var sourceSnapshot=BrowserSourceSnapshot.DecodeDom(System.Text.Json.JsonSerializer.Serialize(new{Text="<html>ä &amp; مرحبا</html>",Truncated=false}));
Check(sourceSnapshot.Text=="<html>ä &amp; مرحبا</html>"&&!sourceSnapshot.Truncated&&!sourceSnapshot.Original,"DOM source retains literal markup and Unicode, not original network HTML");
var limitedSnapshot=BrowserSourceSnapshot.DecodeDom("""{"Text":"<html>partial","Truncated":true}""");
Check(limitedSnapshot.Truncated&&limitedSnapshot.Text=="<html>partial","DOM marked truncated independent of preview size");
try{BrowserSourceSnapshot.DecodeDom("null");throw new Exception("null DOM accepted");}
catch(InvalidDataException){Check(true,"unavailable DOM rejected");}
try{BrowserSourceSnapshot.DecodeDom("""{"Text":"x"}""");throw new Exception("missing DOM marker accepted");}
catch(InvalidDataException){Check(true,"DOM result schema checked");}
try{BrowserSourceSnapshot.DecodeDom(System.Text.Json.JsonSerializer.Serialize(new{Text=new string('x',BrowserSourceSnapshot.MaxCharacters+1),Truncated=false}));throw new Exception("oversized DOM accepted");}
catch(InvalidDataException){Check(true,"DOM source size limit");}
var pageSource=new BrowserSourceSnapshot(new string('a',BrowserSourceSnapshot.PageCharacters-1)+"😀"+new string('b',BrowserSourceSnapshot.PageCharacters),false);
Check(pageSource.PageCount==3&&string.Concat(Enumerable.Range(0,pageSource.PageCount).Select(pageSource.Page))==pageSource.Text&&
    pageSource.Page(1).StartsWith("😀",StringComparison.Ordinal),"source preview pages preserve Unicode pairs and complete capture");
var pageSourceFixtureDirectory=Directory.CreateTempSubdirectory("nebula-page-source-");
try
{
    var file=Path.Combine(pageSourceFixtureDirectory.FullName,"source.txt");
    await pageSource.SaveTxtAsync(file,default);
    Check(File.ReadAllText(file)==pageSource.Text,"source TXT export saves entire snapshot not visible page");
    try{await pageSource.SaveTxtAsync(Path.Combine(pageSourceFixtureDirectory.FullName,"source.html"),default);throw new Exception("non-TXT source export accepted");}
    catch(InvalidDataException){Check(!File.Exists(Path.Combine(pageSourceFixtureDirectory.FullName,"source.html")),"source export restricted to TXT");}
    try{await sourceSnapshot.SaveTxtAsync(file,new CancellationToken(true));throw new Exception("canceled TXT export accepted");}
    catch(OperationCanceledException){Check(File.ReadAllText(file)==pageSource.Text&&!Directory.EnumerateFiles(pageSourceFixtureDirectory.FullName,"*.tmp").Any(),"canceled source export preserves existing file");}
}
finally{pageSourceFixtureDirectory.Delete(true);}

Check(BrowserOriginalSource.SameDocument("https://example.org/a?q=1#one","https://example.org/a?q=1#two")&&!BrowserOriginalSource.SameDocument("https://example.org/a?q=1","https://example.org/a?q=2"),"original HTML compares exact document address ignoring fragment only");
Check(!BrowserOriginalSource.SameDocument("https://example.org/a","https://other.example.org/a")&&!BrowserOriginalSource.SameDocument("https://example.org/a","file:///a"),"original HTML refuses different origin and non-web URL");
Check(BrowserOriginalSource.Eligible("https://example.org/a","https://example.org/a","GET","document",200,"text/html; charset=utf-8"),"original HTML accepts only matching successful document response");
Check(!BrowserOriginalSource.Eligible("https://example.org/a","https://example.org/a","POST","document",200,"text/html")&&
    !BrowserOriginalSource.Eligible("https://example.org/a","https://example.org/a","GET","iframe",200,"text/html")&&
    !BrowserOriginalSource.Eligible("https://example.org/a","https://example.org/a","GET","empty",200,"text/html"),"original HTML never captures POST subframes or XHR");
Check(!BrowserOriginalSource.Eligible("https://example.org/a","https://example.org/a","GET","document",403,"text/html")&&
    !BrowserOriginalSource.Eligible("https://example.org/a","https://example.org/a","GET","document",200,"application/json"),"original HTML rejects access errors and non-HTML content");
var originalLeaseFixture=new BrowserOriginalLease("https://example.org/a");
Check(!originalLeaseFixture.TryClaim(7,"https://example.org/a","GET","document",200,"text/html")&&
    originalLeaseFixture.ObserveNavigation(7,"https://example.org/a")&&
    originalLeaseFixture.TryClaim(7,"https://example.org/a","GET","document",200,"text/html")&&
    !originalLeaseFixture.TryClaim(7,"https://example.org/a","GET","document",200,"text/html"),"original HTML lease requires navigation and only captures once");
Check(!originalLeaseFixture.ObserveNavigation(8,"https://example.org/a")&&!originalLeaseFixture.IsCurrent(7,"https://example.org/a"),"original HTML lease invalidated by new navigation even to same URL");
var originalTextFixture=BrowserOriginalSource.Decode(System.Text.Encoding.UTF8.GetBytes("<html>ä</html>"),"text/html; charset=utf-8",null);
Check(originalTextFixture.Original&&!originalTextFixture.Truncated&&originalTextFixture.Text=="<html>ä</html>","original HTML decoded without DOM rewriting");
var originalBomFixture=BrowserOriginalSource.Decode(new byte[]{239,187,191,60,112,62,195,164,60,47,112,62},"text/html; charset=iso-8859-1",null);
Check(originalBomFixture.Text=="<p>ä</p>","original HTML BOM precedes declared encoding");
Check(BrowserOriginalSource.Decode(new byte[]{60,112,62,128,60,47,112,62},"text/html; charset=windows-1252",null).Text=="<p>€</p>","original HTML supports declared legacy encoding");
var truncOriginalFixture=BrowserOriginalSource.Decode(System.Text.Encoding.UTF8.GetBytes(new string('a',BrowserSourceSnapshot.MaxCharacters+1)),"text/html","utf-8");
Check(truncOriginalFixture.Original&&truncOriginalFixture.Truncated&&truncOriginalFixture.Text.Length==BrowserSourceSnapshot.MaxCharacters,"original HTML character bound separately marks truncation");
try{BrowserOriginalSource.Decode(new byte[BrowserOriginalSource.MaxBytes+1],"text/html",null);throw new Exception("oversized original HTML accepted");}
catch(InvalidDataException){Check(true,"original response byte bound");}

Check(LanguagePreferenceStore.SupportedLanguages.Length==10&&LanguagePreferenceStore.Normalize(" DE-de ")=="de-DE"&&LanguagePreferenceStore.Normalize("AR")=="ar"&&LanguagePreferenceStore.Normalize("not-a-language")==null,"language preference canonicalizes supported codes");
Check(LanguagePreferenceStore.IsRtl("AR")&&LanguagePreferenceStore.IsRtl("fa")&&!LanguagePreferenceStore.IsRtl("ce")&&!LanguagePreferenceStore.IsRtl("de-DE"),"Arabic and Persian use RTL even with case variation");
Check(LanguagePreferenceStore.SystemLanguage("en")=="en-US"&&LanguagePreferenceStore.SystemLanguage("FR")=="fr"&&LanguagePreferenceStore.SystemLanguage("ja")=="de-DE","supported system language and German fallback");
var languageFixtureDirectory=Directory.CreateTempSubdirectory("nebula-language-");
try
{
    var languageFile=Path.Combine(languageFixtureDirectory.FullName,"language.txt");
    Check(LanguagePreferenceStore.Read(languageFile)==null,"missing language preference uses system default");
    Check(LanguagePreferenceStore.Write(languageFile,"FA")&&LanguagePreferenceStore.Read(languageFile)=="fa"&&File.ReadAllText(languageFile)=="fa","language preference atomic canonical round trip");
    Check(!LanguagePreferenceStore.Write(languageFile,"ja")&&File.ReadAllText(languageFile)=="fa","invalid language cannot overwrite existing setting");
    using(var oversizedLanguage=File.Create(languageFile))oversizedLanguage.SetLength(65);
    Check(LanguagePreferenceStore.Read(languageFile)==null&&new FileInfo(languageFile).Length==65,"oversized language preference is not rewritten");
}
finally{languageFixtureDirectory.Delete(true);}

// Check the actual committed catalogs and XAML, not a copied fixture, in
// the existing automated x64 regression job. No Windows UI is started here.
var resourceProjectRoot=new DirectoryInfo(Directory.GetCurrentDirectory());
while(resourceProjectRoot!=null&&!Directory.Exists(Path.Combine(resourceProjectRoot.FullName,"src","Nebula.Windows","Strings")))
    resourceProjectRoot=resourceProjectRoot.Parent;
if(resourceProjectRoot==null)throw new InvalidOperationException("Localization project not found.");
var resourceProjectDir=Path.Combine(resourceProjectRoot.FullName,"src","Nebula.Windows");
var resourceCatalogueDir=Path.Combine(resourceProjectDir,"Strings");
var catalogueFolders=Directory.GetDirectories(resourceCatalogueDir).Select(Path.GetFileName).ToHashSet(StringComparer.Ordinal);
Check(catalogueFolders.SetEquals(LanguagePreferenceStore.SupportedLanguages),"all ten supported Windows language folders exist");
var keySets=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
bool catalogueValid=true;
foreach(var lang in LanguagePreferenceStore.SupportedLanguages)
{
    var doc=System.Xml.Linq.XDocument.Load(Path.Combine(resourceCatalogueDir,lang,"Resources.resw"));
    var rows=doc.Root!.Elements("data").Select(node=>(Key:(string?)node.Attribute("name"),Value:(string?)node.Element("value"))).ToArray();
    var names=rows.Select(r=>r.Key??"").ToArray();
    if(rows.Any(r=>string.IsNullOrWhiteSpace(r.Key)||string.IsNullOrWhiteSpace(r.Value))||
        names.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=names.Length||
        names.Any(key=>names.Any(other=>other.StartsWith(key+".",StringComparison.OrdinalIgnoreCase))))catalogueValid=false;
    keySets[lang]=names.ToHashSet(StringComparer.Ordinal);
}
var englishKeys=keySets["en-US"];
Check(catalogueValid&&englishKeys.Count>=510&&keySets.Values.All(set=>set.SetEquals(englishKeys)),"localization catalogs match exactly and contain no empty or conflicting PRI keys");
IEnumerable<string> PublicProjectFiles(string pattern)=>Directory.EnumerateFiles(resourceProjectDir,pattern,SearchOption.AllDirectories)
    .Where(file=>!Path.GetRelativePath(resourceProjectDir,file).Split(Path.DirectorySeparatorChar).Any(seg=>seg is "bin" or "obj"));
var xamlNamespace=System.Xml.Linq.XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
int xamlResourceCount=0;bool xamlResourcesValid=true;
foreach(var file in PublicProjectFiles("*.xaml"))
{
    var doc=System.Xml.Linq.XDocument.Load(file);
    foreach(var node in doc.Descendants().Where(n=>n.Attribute(xamlNamespace+"Uid")!=null))
    {
        xamlResourceCount++;
        string uid=(string)node.Attribute(xamlNamespace+"Uid")!;
        string? property=node.Name.LocalName switch
        {
            "TextBlock"=>"Text","TextBox"=>"PlaceholderText","Slider"=>"Header",
            "Button" or "ToggleButton" or "CheckBox" or "NavigationViewItem" or "ComboBoxItem"=>"Content",
            _=>null
        };
        if(property!=null?!englishKeys.Contains(uid+"."+property):!englishKeys.Any(key=>key.StartsWith(uid+".",StringComparison.Ordinal)))
        {xamlResourcesValid=false;Console.WriteLine("Missing XAML resource: "+uid);}
    }
}
Check(xamlResourcesValid&&xamlResourceCount>=165,"every XAML x:Uid has its actual property resource");
// Local movie shelf uses synthetic files only; original media is never copied/deleted.
var movieFixture=Directory.CreateTempSubdirectory("nebula-movie-library-");
try
{
    var sourceFolder=Path.Combine(movieFixture.FullName,"source");Directory.CreateDirectory(sourceFolder);
    var root=Path.Combine(movieFixture.FullName,"shelf");
    var firstMovie=Path.Combine(sourceFolder,"Zeta.mp4");var secondMovie=Path.Combine(sourceFolder,"Alpha.mkv");
    File.WriteAllBytes(firstMovie,[1,2,3,4]);File.WriteAllBytes(secondMovie,[5,6,7,8]);
    var movies=new MovieLibrary(root);long movieNow=DateTime.UtcNow.Ticks;
    var shelfRoot=Path.Combine(movieFixture.FullName,"folder-regals");var folderMovies=new MovieLibrary(shelfRoot);
    var folderImport=folderMovies.Import([firstMovie],movieNow,default,newShelfName:"Collection");
    Check(folderImport.ShelfId is Guid&&folderImport.Assigned==1&&folderMovies.Shelves.Single().Name=="Collection"&&folderMovies.View(folderImport.ShelfId,false,MovieSort.Title).Count==1,"movie folder import creates populated named shelf atomically");
    var sameShelf=folderMovies.Import([firstMovie,secondMovie],movieNow,default,newShelfName:"collection");
    Check(sameShelf.ShelfId==folderImport.ShelfId&&sameShelf.Added==1&&sameShelf.Existing==1&&sameShelf.Assigned==1&&folderMovies.Shelves.Count==1,"same-name folder import reuses existing shelf without duplicate movie");
    var secondShelf=folderMovies.CreateShelf("Other");
    var alreadyIndexed=folderMovies.Import([firstMovie,secondMovie],movieNow,default,shelfId:secondShelf.Id);
    Check(alreadyIndexed.Added==0&&alreadyIndexed.Assigned==2&&folderMovies.View(secondShelf.Id,false,MovieSort.Title).Count==2,"import into selected shelf assigns previously indexed films too");
    folderMovies.RenameShelf(secondShelf.Id,"Renamed");
    Check(new MovieLibrary(shelfRoot).Shelves.Any(x=>x.Id==secondShelf.Id&&x.Name=="Renamed"),"rename selected movie shelf persists independently");
    var emptyFolder=folderMovies.Import([Path.Combine(sourceFolder,"missing.mp4")],movieNow,default,newShelfName:"Empty");
    Check(emptyFolder.ShelfId==null&&!folderMovies.Shelves.Any(x=>x.Name=="Empty"),"empty folder import does not create phantom shelf");
    try{folderMovies.Import([firstMovie],movieNow,new CancellationToken(true),newShelfName:"Cancelled");throw new Exception("cancelled shelf import accepted");}
    catch(OperationCanceledException){Check(!folderMovies.Shelves.Any(x=>x.Name=="Cancelled")&&File.Exists(firstMovie),"cancelled folder import preserves originals and shelves");}
    var imported=movies.Import([firstMovie,secondMovie,firstMovie,Path.Combine(sourceFolder,"missing.mp4")],movieNow,default);
    Check(imported.Added==2&&imported.Existing==1&&imported.Unavailable==1&&movies.Count==2,"movie shelf registers unique local paths without copying");
    Check(File.Exists(firstMovie)&&File.Exists(secondMovie)&&Directory.EnumerateFiles(root).All(f=>Path.GetExtension(f)==".json"),"movie shelf stores only metadata, original videos stay outside");
    var zeta=movies.View(null,false,MovieSort.Title).Single(m=>m.Title=="Zeta");
    var alpha=movies.View(null,false,MovieSort.Title).Single(m=>m.Title=="Alpha");
    Check(movies.View(null,false,MovieSort.Title)[0].Id==alpha.Id&&movies.View(null,false,MovieSort.Title,"ZET").Single().Id==zeta.Id,"movie shelf title ordering and search");
    movies.Rename(zeta.Id,"First film");
    Check(movies.Get(zeta.Id).Title=="First film"&&movies.Get(zeta.Id).File==firstMovie&&movies.Resolve(zeta.Id)?.Bytes==4,"movie title edit preserves local identity");
    var shelf1=movies.CreateShelf("Family");var shelf2=movies.CreateShelf("Favourite");
    movies.Assign(zeta.Id,[shelf1.Id,shelf2.Id]);
    Check(movies.View(shelf1.Id,false,MovieSort.Title).Single().Id==zeta.Id&&movies.View(shelf2.Id,false,MovieSort.Title).Single().Id==zeta.Id,"movie can belong to several custom shelves");
    movies.RenameShelf(shelf1.Id,"Weekend");movies.DeleteShelf(shelf2.Id);
    Check(movies.Count==2&&movies.Get(zeta.Id).ShelfIds.SequenceEqual([shelf1.Id])&&movies.Shelves.Single().Name=="Weekend","deleting shelf preserves films and other memberships");
    try{movies.CreateShelf("weekend");throw new Exception("duplicate shelf accepted");}
    catch(InvalidDataException){Check(movies.Shelves.Count==1,"movie shelf names must be distinct");}
    var actual=movies.Resolve(zeta.Id)!;
    Check(movies.Watch(actual,42000,120000,movieNow+100,true)&&movies.ResumeAt(actual,120000)==42000&&
        movies.View(null,true,MovieSort.Watched).Single().Id==zeta.Id,"movie checkpoint enables continue watching");
    Check(!movies.Watch(actual,43000,120000,movieNow+200)&&movies.Get(zeta.Id).PositionMs==42000,"movie checkpoint avoids unnecessary index writes");
    movies.Watch(actual,120000,120000,movieNow+300,true);
    Check(movies.View(null,true,MovieSort.Watched).Count==0&&movies.View(null,false,MovieSort.Watched)[0].Id==zeta.Id,"watched movie clears resume but retains last viewed sort");
    string sidecar=Path.Combine(sourceFolder,"Zeta.jpg");File.WriteAllBytes(sidecar,[255,216,255,1,2,3,4,5]);
    Check(movies.CoverFor(zeta.Id)==sidecar,"movie discovers matching sidecar cover without copying");
    string chosen=Path.Combine(sourceFolder,"manual.png");File.WriteAllBytes(chosen,[137,80,78,71,13,10,26,10,1,2]);
    movies.SetCover(zeta.Id,chosen,default);
    string ownedCover=movies.CoverFor(zeta.Id)!;
    Check(ownedCover!=chosen&&File.ReadAllBytes(ownedCover).SequenceEqual(File.ReadAllBytes(chosen))&&File.Exists(chosen),"movie manual cover copied into shelf without touching source");
    movies.ClearCover(zeta.Id);
    Check(!File.Exists(ownedCover)&&File.Exists(chosen)&&movies.CoverFor(zeta.Id)==sidecar,"movie clear cover returns to original sidecar");
    movies.Watch(actual,25000,100000,movieNow+400,true);
    var reopenedMovies=new MovieLibrary(root);
    Check(reopenedMovies.Get(zeta.Id).Title=="First film"&&reopenedMovies.ResumeAt(actual,100000)==25000&&reopenedMovies.Shelves.Single().Id==shelf1.Id,"movie shelf metadata and resume survive restart");
    string replacement=Path.Combine(sourceFolder,"Moved.mp4");File.Move(firstMovie,replacement);
    Check(reopenedMovies.Resolve(zeta.Id)==null&&reopenedMovies.Count==2,"missing movie remains in shelf for explicit relink");
    reopenedMovies.Relink(zeta.Id,replacement);
    Check(reopenedMovies.Resolve(zeta.Id)?.File==replacement&&reopenedMovies.Get(zeta.Id).PositionMs==0&&reopenedMovies.Get(zeta.Id).Title=="First film","movie relink preserves shelf identity and resets stale resume");
    reopenedMovies.Remove(zeta.Id);
    Check(reopenedMovies.Count==1&&File.Exists(replacement)&&File.Exists(sidecar)&&File.Exists(secondMovie),"movie removal never deletes original or sidecar");
    var before=File.ReadAllText(Path.Combine(root,"library.json"));
    try{reopenedMovies.Import([replacement],movieNow,new CancellationToken(true));throw new Exception("canceled movie import accepted");}
    catch(OperationCanceledException){Check(reopenedMovies.Count==1&&File.ReadAllText(Path.Combine(root,"library.json"))==before,"canceled movie import preserves metadata");}
    File.WriteAllText(Path.Combine(root,"library.json"),"invalid");
    try{_ = new MovieLibrary(root);throw new Exception("invalid movie index accepted");}
    catch(System.Text.Json.JsonException){Check(File.ReadAllText(Path.Combine(root,"library.json"))=="invalid","corrupt movie index never silently overwritten");}
}
finally{movieFixture.Delete(true);}

Check(new CommanderEntry("folder","Folder",true,false,0,DateTime.MinValue).CanOpenFolder&&
    new CommanderEntry("parent","..",true,false,0,DateTime.MinValue,true).CanOpenFolder&&
    !new CommanderEntry("link","Link",true,true,0,DateTime.MinValue).CanOpenFolder&&
    !new CommanderEntry("file","File",false,false,0,DateTime.MinValue).CanOpenFolder,
    "commander inline open is available for folders and parent, never files or links");
Check(CommanderLibrary.OperationSelectionLimit==256&&CommanderLibrary.BulkSelectable(new CommanderEntry("dir","Dir",true,false,0,DateTime.MinValue))&&
    CommanderLibrary.BulkSelectable(new CommanderEntry("file","File",false,false,0,DateTime.MinValue))&&
    !CommanderLibrary.BulkSelectable(new CommanderEntry("parent","..",true,false,0,DateTime.MinValue,true))&&
    !CommanderLibrary.BulkSelectable(new CommanderEntry("link","Link",true,true,0,DateTime.MinValue)),"commander bulk marking excludes parent and links without weakening operation limit");
var settingsDocument=System.Xml.Linq.XDocument.Load(Path.Combine(resourceProjectDir,"MainWindow.xaml"));
var focusRoot=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="FocusedVideoRoot");
var rootLayout=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="RootLayout");
Check(focusRoot.Parent==rootLayout&&(int?)focusRoot.Attribute("Grid.RowSpan")==3&&rootLayout.Elements().Last()==focusRoot&&
    (string?)focusRoot.Attribute("Background")=="#000000"&&(string?)focusRoot.Attribute("Visibility")=="Collapsed",
    "focused video surface overlays the entire black root outside navigation and starts hidden");
var focusedVideoSource=File.ReadAllText(Path.Combine(resourceProjectDir,"MainWindow.FocusedVideo.cs"));
Check(focusedVideoSource.Contains("original.SetMediaPlayer(null);")&&focusedVideoSource.Contains("view.SetMediaPlayer(player);")&&
    focusedVideoSource.Contains("original.SetMediaPlayer(player)")&&!focusedVideoSource.Contains("new MediaPlayer(")&&
    focusedVideoSource.Contains("_focusedExit.Click+=(_,_)=>ToggleWindowFullscreen()"),
    "focused video transfers a single existing player view and keeps a reachable return control");
var browserFocusRoot=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="FocusedBrowserRoot");
var browserFocusExit=browserFocusRoot.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="FocusedBrowserExit");
Check(browserFocusRoot.Parent==rootLayout&&(int?)browserFocusRoot.Attribute("Grid.RowSpan")==3&&
    (string?)browserFocusRoot.Attribute("Visibility")=="Collapsed"&&(string?)browserFocusExit.Attribute("VerticalAlignment")=="Bottom"&&
    (string?)browserFocusExit.Attribute("Click")=="WindowFullscreen_Click","browser fullscreen overlays navigation with a fixed bottom touch return");
var webFocusCode=File.ReadAllText(Path.Combine(resourceProjectDir,"MainWindow.WebMedia.cs"));
Check(webFocusCode.Contains("WebHost.Children.RemoveAt(originalIndex);")&&webFocusCode.Contains("FocusedBrowserSurface.Children.Add(web)")&&
    webFocusCode.Contains("WebHost.Children.Add(web)")&&!webFocusCode.Contains("new WebView2(")&&webFocusCode.Contains("!NativeFullscreen"),
    "browser fullscreen transfers only the existing session after native fullscreen confirmation");
var personalViewerCode=File.ReadAllText(Path.Combine(resourceProjectDir,"Personal","MainWindow.PersonalViewer.cs"));
var personalPreviewCode=File.ReadAllText(Path.Combine(resourceProjectDir,"Personal","MainWindow.PersonalPreview.cs"));
Check(personalPreviewCode.Contains("fixedActions.Children.Add(_personalExpand!)")&&personalPreviewCode.Contains("lockViewer.Click+=(_,_)=>LockPersonalView()")&&
    personalViewerCode.Contains("!_personalAudioGate.Allowed")&&personalViewerCode.Contains("step<=PersonalAudioGate.Required")&&
    personalPreviewCode.Contains("AreTransportControlsEnabled=false"),"private viewer keeps fixed exit and lock without bypassing audio consent");
foreach(var (headerName,bodyName) in new[]{("BrowserHeaderScroll","WebHost"),("DiscoveryHeaderScroll","DiscoveryResults"),("CatalogHeaderScroll","CatalogBooks")})
{
    var header=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")==headerName);
    var body=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")==bodyName);
    Check(header.Name.LocalName=="ScrollViewer"&&(string?)header.Attribute("VerticalScrollBarVisibility")=="Auto"&&
       (double?)header.Attribute("MaxHeight")==240&&header.Parent==body.Parent&&!header.Descendants().Contains(body),
       "bounded "+headerName+" scrolls controls without wrapping its media or virtualized list");
}
var musicCoverControl=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="MusicCoverFrame");
Check(musicCoverControl.Name.LocalName=="Button"&&(string?)musicCoverControl.Attribute("Click")=="MusicCover_Click"&&
    musicCoverControl.Descendants().Any(n=>(string?)n.Attribute(xamlNamespace+"Name")=="MusicCoverImage"),"music cover placeholder is directly mouse and keyboard selectable");
var musicManage=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="MusicLibraryExpander");
var musicTrackList=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="MusicTracks");
Check((int?)musicManage.Attribute("Grid.Row")==2&&(int?)musicTrackList.Attribute("Grid.Row")==3,"music management is visible above the track list");
var appTheme=System.Xml.Linq.XDocument.Load(Path.Combine(resourceProjectDir,"App.xaml"));
foreach(var (doc,scope) in new[]{(appTheme,"application"),(settingsDocument,"shell")})
{
    var dark=doc.Descendants().Single(n=>n.Name.LocalName=="ResourceDictionary"&&(string?)n.Attribute(xamlNamespace+"Key")=="Dark");
    string? ColorOf(string key)=>(string?)dark.Elements().Single(n=>(string?)n.Attribute(xamlNamespace+"Key")==key).Attribute("Color");
    Check(ColorOf("RmcPageBrush")=="#000000"&&ColorOf("RmcPanelBrush")=="#080B12"&&ColorOf("ContentDialogBackground")=="#080B12"&&
        ColorOf("ListViewItemCheckBrush")=="#FFFFFF"&&ColorOf("ListViewItemCheckBoxBorderBrush")=="#69C9FF"&&
        ColorOf("ListViewItemCheckBoxSelectedBrush")=="#00679F","RMC dark palette and high visibility marking in "+scope);
}
var settingsRoot=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="SettingsContent");
var settingsExpanders=settingsRoot.Descendants().Where(n=>n.Name.LocalName=="Expander").ToArray();
var expectedSettingsGroups=new[]{"SettingsPlaylistExpander","SettingsAlarmExpander","SettingsWeatherExpander","SettingsLanguageExpander","SettingsDiagnosticExpander","SettingsBackupExpander"};
Check(settingsExpanders.Select(n=>(string?)n.Attribute(xamlNamespace+"Name")).SequenceEqual(expectedSettingsGroups)&&
    settingsExpanders.All(n=>(string?)n.Attribute("IsExpanded")=="False"),"all six settings groups including weather are compact by default while retaining expandable content");
Check(settingsDocument.Descendants().Count(n=>(string?)n.Attribute(xamlNamespace+"Name")=="PlaylistEditorPanel")==1&&
    settingsDocument.Descendants().Count(n=>(string?)n.Attribute(xamlNamespace+"Name")=="PlaylistControls")==1&&
    settingsRoot.Descendants().Count(n=>(string?)n.Attribute(xamlNamespace+"Name")=="SettingsPlaylistHost")==1,
    "settings uses the same single playlist editor rather than duplicate state");
var movieUiSource=File.ReadAllText(Path.Combine(resourceProjectDir,"MainWindow.MovieShelf.cs"));
var movieDivxSource=File.ReadAllText(Path.Combine(resourceProjectDir,"MainWindow.Divx.cs"));
var musicUiSourceForShelf=File.ReadAllText(Path.Combine(resourceProjectDir,"MainWindow.Music.cs"));
var movieCoreSource=File.ReadAllText(Path.Combine(resourceProjectDir,"MovieLibrary.cs"));
Check(movieUiSource.Contains("\"movies\"")&&movieCoreSource.Contains("\"library.json\"")&&musicUiSourceForShelf.Contains("\"music.json\"")&&!movieUiSource.Contains("CommitMusicAsync"),"movie shelf and music playlists remain independently stored");
Check(movieUiSource.Contains("tab.Click+=(_,_)=>SelectMovieShelf(option)")&&movieUiSource.Contains("_movieFilterShelf=selected.Id")&&
    movieUiSource.Contains("tab.IsChecked=active")&&movieUiSource.Contains("MovieActiveShelf")&&!movieUiSource.Contains("_movieShelfChoice"),
    "movie shelf selector uses visible named tabs with explicit managed identity and active heading");
Check(movieUiSource.Contains("dialog.DefaultButton=ContentDialogButton.Primary")&&movieUiSource.Contains("input.SelectAll()")&&
    movieUiSource.Contains("MovieShelfNameError")&&movieUiSource.Contains("MovieShelfExists"),
    "movie shelf name forms save on Enter and communicate invalid or existing names");
var divxUi=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")=="DivxContent");
foreach(var (scrollName,listName,playerName) in new[]{("LiveMediaScroll","LiveStations","LiveVideoHost"),("DivxMediaScroll","DivxFiles","DivxMediaHost"),("CommanderPaneScroll","CommanderLeftHost","CommanderRightHost")})
{
    var scroll=settingsDocument.Descendants().Single(n=>(string?)n.Attribute(xamlNamespace+"Name")==scrollName);
    Check(scroll.Name.LocalName=="ScrollViewer"&&(string?)scroll.Attribute("VerticalScrollBarVisibility")=="Auto"&&
        scroll.Descendants().Any(n=>(string?)n.Attribute(xamlNamespace+"Name")==listName)&&
        scroll.Descendants().Any(n=>(string?)n.Attribute(xamlNamespace+"Name")==playerName)&&
        scroll.Elements().Single().Attribute("Height")!=null,"tablet finite scroll host contains both named panes: "+scrollName);
}
Check(divxUi.Descendants().Count(n=>(string?)n.Attribute("Click")=="MovieShelf_Click")==2&&
    movieUiSource.Contains("DivxContent.Children.Add(pane)")&&movieUiSource.Contains("DivxMediaScroll.Visibility=DivxListPane.Visibility=DivxVideoPane.Visibility=Visibility.Collapsed")&&movieUiSource.Contains("SetDivxFullScreen(true)"),"movie library opens from DivX and player using existing full-screen presentation");
Check(movieUiSource.Contains("MoviePageSize=24")&&movieUiSource.Contains("Take(MoviePageSize)")&&
    movieUiSource.Contains("if(!_movieRenderRunning)")&&movieUiSource.Contains("DecodePixelHeight")&&movieUiSource.Contains("_movieCovers?.Cancel()"),"movie shelf page caps cover decoding and cancels stale page");
Check(movieUiSource.Contains("await PlayDivxAsync(movie,true)")&&movieDivxSource.Contains("WatchMovie(current,position,duration,forceMovie)")&&
    movieDivxSource.Contains("WatchMovie(actual,0,")&&movieDivxSource.Contains("movieSelection&&(actual.Bytes!=video.Bytes"),"movie shelf reuses DivX with identity check and actual playback checkpoint");
var literalResourceKeys=PublicProjectFiles("*.cs").SelectMany(file=>System.Text.RegularExpressions.Regex.Matches(
    File.ReadAllText(file),"""\b(?:GetString|T|t|CockpitT|MT)\("([A-Za-z0-9._/]+)"\)""").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Groups[1].Value.Replace('/','.'))).ToHashSet(StringComparer.Ordinal);
var movieResourceKeys=System.Text.RegularExpressions.Regex.Matches(movieUiSource,"""\b(?:Command|Item)\("([A-Za-z0-9._]+)",[^\n]*""").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Groups[1].Value);
var dynamicResourceKeys=new[]{"MusicTracks","MusicArtists","MusicAlbums","MusicFolders","MusicFavorites","WebKindStream","WebKindVideo","WebKindAudio",
    "GroupGerman","GroupEnglish","GroupFrench","GroupSpanish","GroupItalian","GroupDutch","GroupPolish","GroupTurkish","GroupRussian","GroupPortuguese","GroupArabic","GroupOther"};
Check(literalResourceKeys.Count>=263&&literalResourceKeys.Concat(dynamicResourceKeys).Concat(movieResourceKeys).All(englishKeys.Contains),"actual literal UI and dynamic group/media resource keys resolve");

// Offline weather fixtures only; no real user location or network API request.
Check(WeatherHeaderPolicy.Visible(false,false,false,false,false,false)&&!WeatherHeaderPolicy.Visible(true,false,false,false,false,false)&&!WeatherHeaderPolicy.Visible(false,false,true,false,false,false)&&!WeatherHeaderPolicy.Visible(false,false,false,true,false,false)&&!WeatherHeaderPolicy.Visible(false,false,false,false,true,false)&&!WeatherHeaderPolicy.Visible(false,false,false,false,false,true),"weather header only in app menus and never focused media/private");
var weatherNow=new DateTimeOffset(2026,12,26,9,0,0,TimeSpan.Zero);
var weatherPlace=new WeatherPlace("Test City","Test Region","Test Country",51.123456,7.987654);
Check(!WeatherPreferences.Default.Enabled&&WeatherPreferences.Default.RefreshMinutes==30&&new WeatherPreferences(true,99,weatherPlace).Normalize().RefreshMinutes==30,"weather default is opt-in and interval validated");
Check(new WeatherPreferences(true,15,weatherPlace with{Latitude=double.NaN}).Normalize().Place==null&&WeatherPreferences.Intervals.SequenceEqual(new[]{15,30,60}),"weather invalid coordinates rejected; three intervals");
var forecastUri=WeatherApi.ForecastUri(weatherPlace);
Check(forecastUri.Scheme=="https"&&forecastUri.Host=="api.open-meteo.com"&&forecastUri.Query.Contains("latitude=51.1235")&&forecastUri.Query.Contains("current=temperature_2m,weather_code,is_day")&&!forecastUri.Query.Contains("Test"),"weather request contains only rounded coordinates, current variables, no place name");
var searchUri=WeatherApi.SearchUri("City & Country","de-DE");
Check(searchUri.Host=="geocoding-api.open-meteo.com"&&searchUri.Query.Contains("name=City%20%26%20Country")&&searchUri.Query.Contains("language=de"),"weather selected query escaped and language applied");
byte[] weatherJson=System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new{current=new{temperature_2m=4.2,weather_code=61,is_day=1,time=weatherNow.ToUnixTimeSeconds()}}));
var measuredWeather=WeatherApi.ParseForecast(weatherJson,weatherNow);
Check(measuredWeather.Kind==WeatherKind.Rain&&measuredWeather.Icon=="🌧"&&measuredWeather.Temperature(System.Globalization.CultureInfo.InvariantCulture)=="4 °C","weather parses actual rain code and rounded Celsius");
Check((measuredWeather with{Code=0,Day=false}).Icon=="☾"&&(measuredWeather with{Code=75}).Kind==WeatherKind.Snow&&(measuredWeather with{Code=95}).Kind==WeatherKind.Thunder&&(measuredWeather with{Code=45}).Kind==WeatherKind.Fog,"weather condition icons include night snow thunder and fog");
Check(measuredWeather.Fresh(weatherNow.AddMinutes(29),30)&&!measuredWeather.Fresh(weatherNow.AddMinutes(46),30)&&WeatherApi.Due(weatherNow.AddMinutes(30),weatherNow,30)&&!WeatherApi.Due(weatherNow.AddMinutes(29),weatherNow,30),"weather freshness and interval throttle");
try{WeatherApi.ParseForecast(weatherJson,weatherNow.AddHours(3));throw new Exception("Stale weather accepted");}
catch(InvalidDataException){Check(true,"weather stale API observation rejected");}
var places=WeatherApi.ParsePlaces(System.Text.Encoding.UTF8.GetBytes("{\"results\":[{\"name\":\"A\",\"latitude\":12.5,\"longitude\":4.3,\"admin1\":\"R\",\"country\":\"C\"},{\"name\":\"A\",\"latitude\":12.5,\"longitude\":4.3,\"admin1\":\"R\",\"country\":\"C\"},{\"name\":\"Invalid\",\"latitude\":120,\"longitude\":4}]}"));
Check(places.Count==1&&places[0].Label=="A · R · C","weather geocoding validates and deduplicates results");
var weatherDir=Directory.CreateTempSubdirectory("rmc-weather-");
try
{
    var weatherFile=Path.Combine(weatherDir.FullName,"weather.json");
    Check(WeatherPreferenceStore.Read(weatherFile)==WeatherPreferences.Default,"weather missing preference stays opt-in");
    var savedWeather=new WeatherPreferences(true,60,weatherPlace);WeatherPreferenceStore.Save(weatherFile,savedWeather);
    Check(WeatherPreferenceStore.Read(weatherFile)==savedWeather,"weather configured location and interval persist locally");
}
finally{weatherDir.Delete(true);}

sealed class RadioFixtureNonSeekStream(byte[] data):MemoryStream(data)
{
    public override bool CanSeek=>false;
}
sealed class LiveLeaseFixture:IDisposable
{
    internal int Disposals {get;private set;}
    internal Action? OnDispose {get;set;}
    public void Dispose(){Disposals++;OnDispose?.Invoke();}
}
sealed class EqFixtureWave : NAudio.Wave.IWaveProvider
{
    private readonly byte[] input;
    private int position;
    public NAudio.Wave.WaveFormat WaveFormat {get;set;}
    public EqFixtureWave(float[] samples,NAudio.Wave.WaveFormat? format=null)
    {
        WaveFormat=format??NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000,2);
        input=System.Runtime.InteropServices.MemoryMarshal.AsBytes(samples.AsSpan()).ToArray();
    }
    public int Read(Span<byte> buffer)
    {
        int n=Math.Min(input.Length-position,buffer.Length);
        input.AsSpan(position,n).CopyTo(buffer);
        position+=n;return n;
    }
    public int Read(byte[] buffer,int offset,int count)=>Read(buffer.AsSpan(offset,count));
}

