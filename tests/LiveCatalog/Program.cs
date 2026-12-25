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
    var removed = restored.DeleteActive();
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
