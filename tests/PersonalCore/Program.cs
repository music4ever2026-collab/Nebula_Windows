using Nebula.Windows.Personal;
using ICSharpCode.SharpZipLib.Zip;

static void Check(bool success,string scenario)
{
    if(!success)throw new InvalidOperationException(scenario);
    Console.WriteLine("OK "+scenario);
}
var entryGesture=new PersonalEntryGesture();var entryTime=DateTimeOffset.UtcNow;
Check(Enumerable.Range(0,5).All(i=>!entryGesture.Tap(entryTime.AddMilliseconds(i*180)))&&entryGesture.Tap(entryTime.AddMilliseconds(900)),"Personal entry requires six continuous Commander title taps");
Check(!entryGesture.Tap(entryTime.AddMilliseconds(1080)),"Personal entry resets after activation");
entryGesture.Reset();
for(int i=0;i<5;i++)entryGesture.Tap(entryTime.AddMilliseconds(i*100));
Check(!entryGesture.Tap(entryTime.AddSeconds(4)),"Personal entry times out after idle gap");
entryGesture.Reset();
for(int i=0;i<5;i++)entryGesture.Tap(entryTime.AddMilliseconds(i*100));
entryGesture.Reset();
Check(!entryGesture.Tap(entryTime.AddMilliseconds(500)),"Personal navigation resets partial gesture");
Check(new[]{"de-DE","en-US","ar","fr","tr","am","ru","ce","fa","lv"}.All(PersonalText.Complete)&&
    PersonalText.Get("unknown",PersonalLabel.Unlock)==PersonalText.Get("en-US",PersonalLabel.Unlock),"Personal-only UI has complete ten language catalogs and fallback");

Check(PersonalPreviewPolicy.Format("PHOTO.JPG").Kind==PersonalPreviewKind.Image&&PersonalPreviewPolicy.Format("clip.MP4").Kind==PersonalPreviewKind.Video&&PersonalPreviewPolicy.Format("track.flac").Kind==PersonalPreviewKind.Audio,"Personal preview recognizes local media case-insensitively");
Check(new[]{"list.m3u","link.url","page.html","drawing.svg","clip.mp4.exe","shortcut.lnk","file"}.All(x=>PersonalPreviewPolicy.Format(x).Kind==PersonalPreviewKind.None),"Personal preview excludes playlists shortcuts and nonmedia");
Check(PersonalPreviewPolicy.TryDimensions(4000,3000,out uint w,out uint h)&&w==960&&h==720,"Personal landscape preview preserves ratio within edge limit");
Check(PersonalPreviewPolicy.TryDimensions(1200,2400,out w,out h)&&w==480&&h==960,"Personal portrait preview preserves ratio within edge limit");
Check(!PersonalPreviewPolicy.TryDimensions(0,100,out _,out _)&&!PersonalPreviewPolicy.TryDimensions(uint.MaxValue,uint.MaxValue,out _,out _)&&!PersonalPreviewPolicy.TryDimensions(9000,9000,out _,out _),"Personal rejects invalid and oversized image dimensions without overflow");
Check(PersonalPreviewPolicy.TryDimensions(24,16,out w,out h)&&w==24&&h==16&&PersonalPreviewPolicy.TryDimensions(100000,1,out w,out h)&&w==960&&h==1,"Personal preview never enlarges and avoids zero scaled dimensions");
Check(PersonalPreviewPolicy.ImageBytesAllowed(PersonalPreviewPolicy.MaxImageBytes)&&!PersonalPreviewPolicy.ImageBytesAllowed(PersonalPreviewPolicy.MaxImageBytes+1)&&!PersonalPreviewPolicy.ImageBytesAllowed(0),"Personal image file size bounded");
Check(PersonalPreviewPolicy.ThumbnailTime(TimeSpan.FromMilliseconds(400))==TimeSpan.FromMilliseconds(100)&&PersonalPreviewPolicy.ThumbnailTime(TimeSpan.FromMinutes(1))==TimeSpan.FromSeconds(2)&&PersonalPreviewPolicy.ThumbnailTime(TimeSpan.Zero)==TimeSpan.Zero,"Personal video thumbnail offset bounded by clip duration");

Check(PersonalBackupArchive.TryEntry("Bilder/foto.jpg",false,out var cat,out var filename)&&cat==PersonalCategory.Images&&filename=="foto.jpg"&&PersonalBackupArchive.TryEntry("Videos/",true,out cat,out _)&&cat==PersonalCategory.Videos,"NFC category paths follow Android format");
Check(new[]{"../Dateien/x.txt","Dateien/../x.txt","Dateien/sub/x.txt","C:/Dateien/x.txt","/Videos/x.mp4","Videos\\x.mp4","Files/x.txt","Dateien/NUL.txt","Dateien/x.personal-part"}.All(x=>!PersonalBackupArchive.TryEntry(x,false,out _,out _)),"NFC rejects nested unsafe and unknown paths");
Check(!PersonalBackupArchive.ValidPassword("short",true)&&PersonalBackupArchive.ValidPassword("fixture pass12",true)&&PersonalBackupArchive.ValidPassword("old",false),"new NFC backups need 12 characters while existing passwords may differ");
Check(PersonalSkinCatalog.Names.Count==Nebula.Windows.RadioSkinCatalog.Names.Count+1&&PersonalSkinCatalog.Names.Contains(PersonalSkinCatalog.Djane)&&
    !Nebula.Windows.RadioSkinCatalog.Names.Contains(PersonalSkinCatalog.Djane)&&Nebula.Windows.RadioSkinCatalog.Normalize(PersonalSkinCatalog.Djane)=="DAB SPACE","DJane appears only in Personal catalog");
Check(PersonalSkinCatalog.Normalize(PersonalSkinCatalog.Djane)==PersonalSkinCatalog.Djane&&PersonalSkinCatalog.UsesSpectrum(PersonalSkinCatalog.Djane)&&!PersonalSkinCatalog.UsesSpectrum("NEBULA VIKING"),"DJane uses measured FFT but silent Viking does not");
Check(PersonalSkinCatalog.Band(new[]{float.NaN,-1f,2f,.5f},0)==0&&PersonalSkinCatalog.Band(new[]{float.NaN,-1f,2f,.5f},1)==0&&
    PersonalSkinCatalog.Band(new[]{float.NaN,-1f,2f,.5f},2)==1&&PersonalSkinCatalog.Band(ReadOnlySpan<float>.Empty,4)==0,"DJane invalid samples bounded and missing PCM remains zero");
Check(Math.Abs(PersonalSkinCatalog.Mean(new[]{1f,.5f},0,6)-.25f)<.001f&&PersonalSkinCatalog.Mean(ReadOnlySpan<float>.Empty,16,8)==0,"DJane lighting derives only from actual bounded samples");
var playlistText="#EXTM3U\r\n#EXTINF:-1 tvg-name=\"News, World\",World News\r\nhttps://unit.invalid/stream.m3u8\r\n#EXTINF:0,Music\nhttp://unit.invalid/radio?key=fixture\n";
var parsedPrivate=PersonalPlaylistStore.Parse(playlistText,null,"Test",default);
Check(parsedPrivate.Count==2&&parsedPrivate[0].Name=="World News"&&parsedPrivate[1].Url.Contains("key=fixture"),"Personal M3U parses quoted metadata and retains authorized URI");
var relativePrivate=PersonalPlaylistStore.Parse("#EXTM3U\n#EXTINF:0,Relative\nstreams/abc.m3u8",new Uri("https://unit.invalid/lists/channels.m3u"),"Test",default);
Check(relativePrivate.Count==1&&relativePrivate[0].Url=="https://unit.invalid/lists/streams/abc.m3u8","Personal M3U resolves remote relative stream against selected source");
var hlsText="#EXTM3U\n#EXT-X-TARGETDURATION:6\n#EXTINF:6,\nsegment.ts";
var hlsPrivate=PersonalPlaylistStore.Parse(hlsText,new Uri("https://unit.invalid/main.m3u8"),"HLS",default);
Check(hlsPrivate.Count==1&&hlsPrivate[0].Url=="https://unit.invalid/main.m3u8","Personal HLS is one source, not a list of segments");
try{PersonalPlaylistStore.Parse(hlsText,null,"Local",default);throw new Exception("local manifest accepted");}
catch(InvalidDataException){Check(true,"Personal local HLS manifest without web base refused");}
Check(new[]{"file:///C:/test.mp4","javascript:alert(1)","ftp://unit.invalid/x","https://user:pass@unit.invalid/stream"}.All(x=>!PersonalPlaylistStore.WebUri(x,out _)),"Personal M3U only allows HTTP(S) without embedded userinfo");
try{PersonalPlaylistStore.Parse("#EXTM3U\nfile:///C:/secret.mp4",null,"Test",default);throw new Exception("file scheme accepted");}
catch(InvalidDataException){Check(true,"Personal M3U refuses filesystem paths");}
try{PersonalPlaylistStore.Parse("#EXTM3U\n"+new string('x',PersonalPlaylistStore.MaxLine+1),null,"Test",default);throw new Exception("oversize line accepted");}
catch(InvalidDataException){Check(true,"Personal playlist line limit");}
try{PersonalPlaylistStore.Parse(playlistText,null,"Test",new CancellationToken(true));throw new Exception("canceled parser accepted");}
catch(OperationCanceledException){Check(true,"Personal playlist parsing cancels");}
var audioGate=new PersonalAudioGate();
Check(!audioGate.Allowed&&audioGate.Volume(1)==0,"Personal playback starts muted");
audioGate.Begin();
Check(audioGate.Step==1&&!audioGate.Confirm(true)&&audioGate.Step==2&&audioGate.Volume(1)==0&&!audioGate.Confirm(true)&&audioGate.Step==3&&audioGate.Volume(1)==0,"Personal sound stays muted until three confirmations");
Check(audioGate.Confirm(true)&&audioGate.Allowed&&audioGate.Volume(.35)==.35f,"Personal third confirmation allows only selected player volume");
Check(audioGate.Volume(-5)==0&&audioGate.Volume(5)==1&&audioGate.Volume(double.NaN)==0,"Personal sound level bounded");
audioGate.Mute();Check(!audioGate.Allowed&&audioGate.Volume(1)==0&&!audioGate.Confirm(true),"Personal mute resets authorization");
audioGate.Begin();audioGate.Confirm(true);audioGate.Confirm(false);
Check(audioGate.Step==0&&!audioGate.Allowed&&audioGate.Volume(1)==0,"Personal canceled audio confirmation remains silent");
Check(Enum.GetValues<PersonalWebProvider>().All(p=>PersonalWebPolicy.Allowed(p,PersonalWebPolicy.Home(p))),"Personal website shortcuts use original HTTPS provider hosts");
Check(PersonalWebPolicy.Allowed(PersonalWebProvider.CB,"about:blank")&&PersonalWebPolicy.Allowed(PersonalWebProvider.CB,"https://www.chaturbate.com/"),"Personal web allows blank and selected provider host");
Check(!PersonalWebPolicy.Allowed(PersonalWebProvider.CB,PersonalWebPolicy.Home(PersonalWebProvider.SC))&&
      !PersonalWebPolicy.Allowed(PersonalWebProvider.CB,"https://chaturbate.com.evil.invalid/"),"Personal web rejects cross-provider and lookalike domains");
Check(new[]{"http://chaturbate.com/","file:///C:/test","javascript:alert(1)","https://user@chaturbate.com/","https://chaturbate.com:444/"}.All(x=>!PersonalWebPolicy.Allowed(PersonalWebProvider.CB,x)),"Personal web blocks unsafe navigation schemes and credentials");
Check(PersonalCbDirectory.GenderCodes.SequenceEqual(new[]{"","f","m","c","t"})&&!PersonalCbDirectory.ValidGender("other")&&
    PersonalCbDirectory.ValidUser("room_123")&&!PersonalCbDirectory.ValidUser("../room")&&!PersonalCbDirectory.ValidTag("line\nbreak"),"CB public filter and identifier validation");
var cbTags=PersonalCbDirectory.ParseTags("""{"hashtags":[{"hashtag":"#music","room_count":4},{"hashtag":"music","room_count":9},{"hashtag":"test","room_count":"bad"},{"hashtag":""}]}""");
Check(cbTags.Count==2&&cbTags[0].Name=="music"&&cbTags[0].Count==4&&cbTags[1].Count==0,"CB public tag parser bounds and deduplicates results");
var cbRooms=PersonalCbDirectory.ParseRooms("""{"rooms":[{"username":"fixture_1","num_users":42,"room_status":"public","subject":"<b>Example</b>"},{"username":"fixture_1","num_users":9},{"username":"fixture_2","room_status":"private","num_users":7},{"username":"../bad"},{"username":"fixture_3","num_users":"bad"}]}""");
Check(cbRooms.Count==2&&cbRooms[0].Username=="fixture_1"&&cbRooms[0].Viewers==42&&cbRooms[0].Subject=="Example"&&cbRooms[1].Username=="fixture_3","CB directory lists public entries and sanitized text only");
var cbMany=System.Text.Json.JsonSerializer.Serialize(new{rooms=Enumerable.Range(0,200).Select(i=>new{username="fixture_"+i,num_users=i})});
Check(PersonalCbDirectory.ParseRooms(cbMany).Count==PersonalCbDirectory.MaxRooms,"CB directory bounds large room responses");
var cbStream=PersonalCbDirectory.ParsePublicStream("""{"room_status":"public","url":"https://unit.invalid/stream.m3u8?sig=fixture","cmaf_edge":true}""");
Check(cbStream.AbsoluteUri=="https://unit.invalid/stream.m3u8?sig=fixture","CB authorized public URI returned without rewriting signed parameters");
foreach(string status in new[]{"private","hidden","away","offline",""})
{
    try{PersonalCbDirectory.ParsePublicStream(System.Text.Json.JsonSerializer.Serialize(new{room_status=status,url="https://unit.invalid/stream.m3u8"}));throw new Exception("nonpublic stream accepted");}
    catch(InvalidDataException){}
}
Check(true,"CB private restricted or missing public status refused");
bool cbUnsafeRejected=false;try{PersonalCbDirectory.ParsePublicStream("""{"room_status":"public","url":"file:///C:/test.mp4"}""");}
catch(InvalidDataException){cbUnsafeRejected=true;}
Check(cbUnsafeRejected,"CB rejects non-HTTPS resolved stream");
var temporary=Directory.CreateTempSubdirectory("nebula-personal-fixture-");
try
{
    string standardSkin=Path.Combine(temporary.FullName,"radio-skin.txt");
    Nebula.Windows.RadioSkinCatalog.Save(standardSkin,"NEBULA VIKING");
    Check(PersonalSkinCatalog.Read(standardSkin)=="NEBULA VIKING","Personal first use inherits public skin preference");
    PersonalSkinCatalog.Save(standardSkin,PersonalSkinCatalog.Djane);
    Check(PersonalSkinCatalog.Read(standardSkin)==PersonalSkinCatalog.Djane&&Nebula.Windows.RadioSkinCatalog.Read(standardSkin)=="NEBULA VIKING","DJane preference separated from normal edition");
    var root=Path.Combine(temporary.FullName,"Personal");
    var access=new PersonalAccessStore(root);
    Check(access.State()==PersonalCredentialState.New,"new Personal root does not imply unlocked");
    Check(!PersonalAccessStore.ValidNewPassword("12345")&&PersonalAccessStore.ValidNewPassword("123456")&&
        !PersonalAccessStore.ValidNewPassword("sevenxx")&&PersonalAccessStore.ValidNewPassword("fixture pass"),"Personal accepts six digit PIN or eight character password");
    var session=new PersonalSession(access);
    var store=new PersonalFileStore(root,session);
    try{store.List(PersonalCategory.Images);throw new Exception("locked list exposed");}
    catch(InvalidOperationException){Check(true,"locked Personal list refused");}
    Check(session.SetupOrUnlock("123456",create:true)&&session.IsUnlocked&&access.State()==PersonalCredentialState.Configured,"first explicit setup creates gate and unlocks");
    var gatePath=Path.Combine(root,"access.json");string gate=File.ReadAllText(gatePath);
    Check(!gate.Contains("123456",StringComparison.Ordinal)&&gate.Contains("Salt")&&gate.Contains("Hash"),"credential stored as salted verifier not plaintext");
    Check(!access.TryCreate("654321")&&File.ReadAllText(gatePath)==gate,"existing credential cannot be silently replaced");
    session.Lock();
    Check(!session.IsUnlocked&&!access.Verify("654321")&&access.Verify("123456"),"wrong PIN rejected and lock clears UI access");
    var now=DateTimeOffset.UtcNow;
    Check(!session.SetupOrUnlock("654321",now:now)&&!session.SetupOrUnlock("654321",now:now)&&
        !session.SetupOrUnlock("654321",now:now)&&!session.SetupOrUnlock("123456",now:now.AddSeconds(1))&&
        session.SetupOrUnlock("123456",now:now.AddSeconds(16)),"failed attempts have short in-memory retry delay");
    Check(PersonalFileStore.SafeName("Urlaub ä.jpg")&&!PersonalFileStore.SafeName("../secret.txt")&&
        !PersonalFileStore.SafeName("a/b")&&!PersonalFileStore.SafeName("a\\b")&&!PersonalFileStore.SafeName("NUL.txt")&&
        !PersonalFileStore.SafeName("COM¹.bin")&&!PersonalFileStore.SafeName("x.")&&!PersonalFileStore.SafeName("x:ads"),"Personal filename validation rejects escape and Windows special names");
    var original=Path.Combine(temporary.FullName,"clip.mp4");
    byte[] data=new byte[512*1024+31];new Random(7).NextBytes(data);
    File.WriteAllBytes(original,data);
    var item=await store.ImportAsync(PersonalCategory.Videos,original,default);
    Check(item.Name=="clip.mp4"&&item.Bytes==data.Length&&File.Exists(original)&&File.ReadAllBytes(store.OpenInternal(item)).SequenceEqual(data),"Personal stores individual file without rewriting or deleting source");
    Check(store.List(PersonalCategory.Videos).Count==1&&store.List(PersonalCategory.Images).Count==0,"Personal category list confined to its own folder");
    if(OperatingSystem.IsWindows())
        Check((File.GetAttributes(root)&FileAttributes.Hidden)!=0&&(File.GetAttributes(root)&FileAttributes.NotContentIndexed)!=0,"Personal root hidden and not content indexed");
    else Check(true,"Windows hidden attribute check not applicable on other OS");
    try{await store.ImportAsync(PersonalCategory.Videos,original,default);throw new Exception("duplicate import accepted");}
    catch(IOException){Check(File.ReadAllBytes(store.OpenInternal(item)).SequenceEqual(data),"duplicate import preserves existing and source");}
    var copy=await store.ImportCopyAsync(PersonalCategory.Videos,original,default);
    Check(copy.Name=="clip (1).mp4"&&store.List(PersonalCategory.Videos).Count==2&&File.ReadAllBytes(store.OpenInternal(copy)).SequenceEqual(data)&&File.Exists(original),"Personal copy import gives duplicate a unique name");
    store.DeleteConfirmed(copy);
    Check(PersonalFileStore.NextCopyName("example.txt",n=>n=="example.txt"||n=="example (1).txt")=="example (2).txt","Personal copy suffix never overwrites existing copies");
    string longName=new string('x',196)+".mp4";
    string longCopy=PersonalFileStore.NextCopyName(longName,n=>n==longName);
    Check(longCopy.Length<=200&&longCopy.EndsWith(" (1).mp4")&&PersonalFileStore.SafeName(longCopy),"Personal copy suffix respects filename limit");
    var cancelInput=Path.Combine(temporary.FullName,"cancel.mp4");File.WriteAllBytes(cancelInput,data);
    try{await store.ImportAsync(PersonalCategory.Videos,cancelInput,new CancellationToken(true));throw new Exception("canceled import accepted");}
    catch(OperationCanceledException){Check(File.Exists(cancelInput)&&store.List(PersonalCategory.Videos).Count==1&&
        !Directory.EnumerateFiles(root,"*.personal-part",SearchOption.AllDirectories).Any(),"canceled import preserves source and removes partial file");}
    var renamed=store.Rename(item,"renamed.mp4");
    Check(renamed.Name=="renamed.mp4"&&store.List(PersonalCategory.Videos).Single().Name==renamed.Name&&
        File.ReadAllBytes(store.OpenInternal(renamed)).SequenceEqual(data),"Personal rename keeps content");
    var exportPath=Path.Combine(temporary.FullName,"export.mp4");
    await store.ExportAsync(renamed,exportPath,default);
    Check(File.ReadAllBytes(exportPath).SequenceEqual(data)&&store.List(PersonalCategory.Videos).Count==1,"explicit export copies without moving private file");
    try{await store.ExportAsync(renamed,exportPath,default);throw new Exception("duplicate export accepted");}
    catch(IOException){Check(File.ReadAllBytes(exportPath).SequenceEqual(data),"export never overwrites existing file");}
    var emptySource=Path.Combine(temporary.FullName,"empty.txt");File.WriteAllBytes(emptySource,[]);
    var emptyItem=await store.ImportAsync(PersonalCategory.Files,emptySource,default);
    var emptyExport=Path.Combine(temporary.FullName,"empty-export.txt");
    await store.ExportAsync(emptyItem,emptyExport,default);
    Check(File.Exists(emptyExport)&&new FileInfo(emptyExport).Length==0&&File.Exists(emptySource),"verified Personal export also works for empty file");
    store.DeleteConfirmed(emptyItem);
    var canceledExport=Path.Combine(temporary.FullName,"cancel-export.mp4");
    try{await store.ExportAsync(renamed,canceledExport,new CancellationToken(true));throw new Exception("canceled export accepted");}
    catch(OperationCanceledException){Check(!File.Exists(canceledExport)&&File.Exists(store.OpenInternal(renamed))&&!Directory.EnumerateFiles(temporary.FullName,"*.personal-part",SearchOption.AllDirectories).Any(),"canceled verified export preserves source and removes partial file");}
    var backup=new PersonalBackupArchive(store,session);
    const string backupPassword="fixture pass12";
    string backupName="fixture.NFC",backupPath=Path.Combine(temporary.FullName,backupName);
    Check(backup.Create(temporary.FullName,backupName,backupPassword,default)==1&&File.Exists(backupPath)&&File.Exists(store.OpenInternal(renamed)),"NFC encrypted backup writes verified separate archive and leaves source alone");
    using(var raw=new FileStream(backupPath,FileMode.Open,FileAccess.Read))
    using(var zip=new ZipFile(raw,true))
    {
        var entries=zip.Cast<ZipEntry>().ToArray();
        Check(entries.Count(e=>e.IsDirectory)==3&&entries.Single(e=>e.IsFile).Name=="Videos/renamed.mp4"&&entries.Single(e=>e.IsFile).AESKeySize==256,"NFC uses Android German paths and AES-256 files");
    }
    try{backup.Create(temporary.FullName,backupName,backupPassword,default);throw new Exception("backup overwritten");}
    catch(IOException){Check(File.Exists(backupPath)&&store.List(PersonalCategory.Videos).Count==1,"NFC never overwrites existing backup");}
    bool refused=false;
    try{using var wrong=backup.OpenValidated(backupPath,"wrong password",default);}
    catch(Exception){refused=true;}
    Check(refused&&store.List(PersonalCategory.Videos).Count==1,"NFC rejects wrong password before restoring any file");
    using(var plan=backup.OpenValidated(backupPath,backupPassword,default))
    {
        Check(plan.Count==1&&plan.Bytes==data.Length&&store.List(PersonalCategory.Videos).Count==1,"NFC validation previews file count without importing");
        var restored=plan.Restore(default);
        var duplicate=store.List(PersonalCategory.Videos).Single(x=>x.Name=="renamed (1).mp4");
        Check(restored.Done==1&&restored.Failed==0&&File.ReadAllBytes(store.OpenInternal(duplicate)).SequenceEqual(data)&&File.ReadAllBytes(store.OpenInternal(renamed)).SequenceEqual(data),"NFC additive restore verifies content and never replaces an existing name");
        store.DeleteConfirmed(duplicate);
    }
    using(var plan=backup.OpenValidated(backupPath,backupPassword,default))
    {
        var canceled=plan.Restore(new CancellationToken(true));
        Check(canceled.Canceled&&canceled.Done==0&&store.List(PersonalCategory.Videos).Count==1,"NFC canceled restore adds no file");
    }
    var corruptPath=Path.Combine(temporary.FullName,"corrupt.NFC");
    File.Copy(backupPath,corruptPath);
    long corruptOffset;
    using(var raw=new FileStream(corruptPath,FileMode.Open,FileAccess.Read))
    using(var zip=new ZipFile(raw,true))
    {
        var entry=zip.Cast<ZipEntry>().Single(e=>e.IsFile);
        var header=Nebula.Windows.CommanderZip.ReadAt(raw,entry.Offset,30);
        corruptOffset=entry.Offset+30+Nebula.Windows.CommanderZip.U16(header,26)+Nebula.Windows.CommanderZip.U16(header,28)+18;
    }
    using(var file=new FileStream(corruptPath,FileMode.Open,FileAccess.ReadWrite))
    {file.Position=corruptOffset;int value=file.ReadByte();file.Position=corruptOffset;file.WriteByte((byte)(value^1));}
    refused=false;
    try{using var corrupt=backup.OpenValidated(corruptPath,backupPassword,default);}
    catch(Exception){refused=true;}
    Check(refused&&store.List(PersonalCategory.Videos).Count==1,"NFC tampered encrypted bytes rejected before restoring");
    string plainPath=Path.Combine(temporary.FullName,"plain.zip");
    using(var file=File.Create(plainPath))
    using(var zip=new ZipOutputStream(file))
    {zip.PutNextEntry(new ZipEntry("Dateien/test.txt"){Size=1,ExternalFileAttributes=0x80});zip.WriteByte(125);zip.CloseEntry();}
    refused=false;
    try{using var plain=backup.OpenValidated(plainPath,backupPassword,default);}
    catch(Exception){refused=true;}
    Check(refused&&store.List(PersonalCategory.Files).Count==0,"NFC restore rejects unencrypted ZIP content");
    try{backup.Create(temporary.FullName,"canceled.NFC",backupPassword,new CancellationToken(true));throw new Exception("cancel accepted");}
    catch(OperationCanceledException){Check(!File.Exists(Path.Combine(temporary.FullName,"canceled.NFC"))&&!Directory.EnumerateFiles(temporary.FullName,"*.nfc-part").Any(),"NFC canceled backup publishes no partial archive");}
    using(var plan=backup.OpenValidated(backupPath,backupPassword,default))
    {
        session.Lock();
        Check(plan.Restore(default).Canceled&&session.SetupOrUnlock("123456"),"NFC restore lease invalidated by lock");
    }
    string webSession=PersonalWebWorkspace.Create(root),otherWebSession=PersonalWebWorkspace.Create(root);
    Check(webSession!=otherWebSession&&PersonalWebWorkspace.IsOwned(root,webSession)&&Directory.Exists(webSession),"Personal web creates distinct app-owned session directories");
    File.WriteAllText(Path.Combine(webSession,"fixture.txt"),"synthetic");
    File.WriteAllText(Path.Combine(otherWebSession,"fixture.txt"),"keep");
    Check(!PersonalWebWorkspace.Cleanup(root,temporary.FullName)&&Directory.Exists(temporary.FullName),"Personal web cleanup refuses unrelated directories");
    Check(PersonalWebWorkspace.Cleanup(root,webSession)&&!Directory.Exists(webSession)&&File.Exists(Path.Combine(otherWebSession,"fixture.txt")),"Personal web cleanup removes only its disposable profile");
    PersonalWebWorkspace.Cleanup(root,otherWebSession);
    var playlists=new PersonalPlaylistStore(root,session);
    string fixturePlaylist=Path.Combine(temporary.FullName,"fixture.m3u");
    File.WriteAllText(fixturePlaylist,playlistText);
    var privateList=await playlists.ImportFileAsync(fixturePlaylist,"Test channels",default);
    Check(playlists.List(default).Single().Name=="Test channels"&&File.Exists(fixturePlaylist)&&
        !Directory.EnumerateFiles(Path.Combine(root,"files"),"*.playlist.json",SearchOption.AllDirectories).Any(),"Personal M3U stored separately from media and preserves import source");
    var streams=await playlists.ReadAsync(privateList,default);
    Check(streams.Count==2&&streams[0].Name=="World News","Personal M3U reopens stored channel list");
    try{await playlists.ImportFileAsync(fixturePlaylist,"Test channels",default);throw new Exception("overwrite accepted");}
    catch(IOException){Check(playlists.List(default).Count==1,"Personal playlist duplicate never overwrites");}
    playlists.Rename(privateList,"Renamed channels",default);
    var renamedList=playlists.List(default).Single();
    Check(renamedList.Name=="Renamed channels"&&(await playlists.ReadAsync(renamedList,default)).SequenceEqual(streams),"Personal M3U rename preserves channels");
    session.Lock();
    try{await playlists.ReadAsync(renamedList,default);throw new Exception("locked playlist accessible");}
    catch(InvalidOperationException){Check(true,"Personal M3U cannot be read after lock");}
    Check(session.SetupOrUnlock("123456"),"Personal M3U session can unlock normally");
    playlists.DeleteConfirmed(renamedList,default);
    Check(playlists.List(default).Count==0&&File.Exists(fixturePlaylist),"Personal M3U deletion removes only selected list");
    var playlistWithoutGate=Path.Combine(temporary.FullName,"PlaylistWithoutGate","playlists");
    Directory.CreateDirectory(playlistWithoutGate);File.WriteAllText(Path.Combine(playlistWithoutGate,"saved.playlist.json"),"fixture");
    Check(!new PersonalAccessStore(Path.GetDirectoryName(playlistWithoutGate)!).TryCreate("123456"),"Missing gate cannot reset existing private M3U data");
    long lease=session.Lease();
    session.Lock();
    Check(!session.Current(lease),"lock invalidates prior operation lease");
    try{store.DeleteConfirmed(renamed);throw new Exception("locked delete accepted");}
    catch(InvalidOperationException){Check(File.Exists(exportPath),"locked deletion refused");}
    Check(session.SetupOrUnlock("123456"),"existing credential can unlock again");
    store.DeleteConfirmed(renamed);
    Check(store.List(PersonalCategory.Videos).Count==0&&File.Exists(original)&&File.Exists(exportPath),"confirmed deletion only removes selected Personal file");
    session.Lock();
    File.WriteAllText(gatePath,"invalid");
    Check(access.State()==PersonalCredentialState.Unavailable&&!access.Verify("123456")&&!access.TryCreate("654321")&&File.ReadAllText(gatePath)=="invalid","corrupt gate fails closed without replacement");
    var missingGateRoot=Path.Combine(temporary.FullName,"Existing");
    Directory.CreateDirectory(Path.Combine(missingGateRoot,"files"));
    File.WriteAllText(Path.Combine(missingGateRoot,"files","existing.txt"),"fixture");
    var missingGate=new PersonalAccessStore(missingGateRoot);
    Check(!missingGate.TryCreate("123456")&&File.Exists(Path.Combine(missingGateRoot,"files","existing.txt")),"missing gate cannot silently unlock an existing private folder");
}
finally{Directory.Delete(temporary.FullName,true);}
