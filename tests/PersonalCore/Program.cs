using Nebula.Windows.Personal;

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

var temporary=Directory.CreateTempSubdirectory("nebula-personal-fixture-");
try
{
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
