using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;

namespace Nebula.Windows;

// Intentionally separate native Windows format, not a byte-compatible Android backup.
// Only the five explicitly named public configuration stores are included.
internal sealed record PublicRadioFavorite(
    string Name,string Url,string Country="",string Bitrate="",string StationUuid="",
    string Language="",string Tags="",string Favicon="");
internal sealed record PublicBackupData(PlaylistLibrary Playlists,List<string> GuideOrder,
    Dictionary<string,string> TvLogos,List<PublicRadioFavorite> RadioFavorites,List<Bookmark> BrowserFavorites);
internal sealed record PublicBackupEnvelope(string Format,int Version,DateTimeOffset CreatedAt,PublicBackupData Data);
internal enum PublicRestoreResult { None,Applied,FailedRolledBack,PendingFailed,Deferred,RecoveryRequired }
internal sealed record PublicRestoreJournal(int Version,PublicBackupData Replacement,PublicBackupData? Previous,bool Rollback);

internal static class PublicBackupStore
{
    internal const int MaxBytes=20*1024*1024;
    private const int MaxJournalBytes=2*MaxBytes+65536;
    internal const string Format="NEBULA_WINDOWS_PUBLIC_BACKUP";
    internal const string PendingFile="public-restore-pending.json";
    internal const string PreviousFile="public-backup-before-restore.json";
    private const string PlaylistFile="playlists.json",GuideFile="guide-order.json",LogoFile="tv-logos.json",
        RadioFile="radio-favorites.json",BrowserFile="browser-favorites.json";
    private static readonly JsonSerializerOptions Options=new()
    {
        PropertyNameCaseInsensitive=true,MaxDepth=32,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
    };

    internal static PublicBackupData Empty()=>new(new([],null),[],new(),[],[]);
    private static bool Text(string? value,int max,bool required=false)=>
        value!=null&&value.Length<=max&&!value.Any(char.IsControl)&&(!required||!string.IsNullOrWhiteSpace(value));
    private static bool Url(string? value,bool rtsp=false)=>
        Text(value,4096,true)&&Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Host.Length>0&&
        uri.UserInfo.Length==0&&(uri.Scheme is "http" or "https"||rtsp&&uri.Scheme=="rtsp");
    private static void Require(bool valid)
    {
        if(!valid)throw new InvalidDataException("Invalid public backup data.");
    }

    internal static void Validate(PublicBackupData? data)
    {
        Require(data!=null&&data.Playlists!=null&&data.Playlists.Lists!=null&&data.GuideOrder!=null&&
            data.TvLogos!=null&&data.RadioFavorites!=null&&data.BrowserFavorites!=null);
        var d=data!;
        Require(d.Playlists.Lists.Count<=500&&d.GuideOrder.Count<=10000&&d.TvLogos.Count<=10000&&
            d.RadioFavorites.Count<=10000&&d.BrowserFavorites.Count<=BrowserLibrary.Limit);
        var ids=new HashSet<Guid>();
        int channels=0;
        foreach(var list in d.Playlists.Lists)
        {
            Require(list!=null&&list.Id!=Guid.Empty&&ids.Add(list.Id)&&Text(list.Name,1000,true)&&list.Channels!=null);
            Require(list!.Channels.Count<=100000-channels);channels+=list.Channels.Count;
            foreach(var channel in list.Channels)
            {
                Require(channel!=null&&Text(channel.Name,1000,true)&&Text(channel.Group,1000)&&Text(channel.Id,1000)&&
                    Text(channel.Logo,4096)&&Text(channel.Type,100)&&Text(channel.Language,100)&&
                    channel.Sources is {Length:>0 and <=32});
                foreach(var source in channel!.Sources)
                    Require(source!=null&&Url(source.Url,true)&&Text(source.Provider,1000));
            }
        }
        Require(d.Playlists.ActiveId==null||ids.Contains(d.Playlists.ActiveId.Value));
        Require(d.GuideOrder.All(value=>Text(value,1000,true))&&
            d.GuideOrder.Distinct(StringComparer.OrdinalIgnoreCase).Count()==d.GuideOrder.Count);
        foreach(var pair in d.TvLogos)
            Require(Text(pair.Key,1000,true)&&(pair.Key.StartsWith("id:",StringComparison.Ordinal)||
                pair.Key.StartsWith("name:",StringComparison.Ordinal))&&TvLogos.Canonical(pair.Value)!=null);
        foreach(var station in d.RadioFavorites)
            Require(station!=null&&Text(station.Name,1000,true)&&Url(station.Url)&&Text(station.Country,200)&&
                Text(station.Bitrate,200)&&Text(station.StationUuid,200)&&Text(station.Language,1000)&&
                Text(station.Tags,4000)&&Text(station.Favicon,4096));
        Require(d.RadioFavorites.Select(r=>r.Url).Distinct(StringComparer.OrdinalIgnoreCase).Count()==d.RadioFavorites.Count);
        foreach(var bookmark in d.BrowserFavorites)
            Require(bookmark!=null&&Text(bookmark.Title,4000,true)&&Url(bookmark.Address));
        Require(d.BrowserFavorites.Select(r=>r.Address).Distinct(StringComparer.Ordinal).Count()==d.BrowserFavorites.Count);
    }

    // Reading never follows a reparse point at the fixed store filename.
    private static byte[] ReadBytes(string path,int limit)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsupported reparse point.");
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        if(file.Length>limit)throw new InvalidDataException("Public backup size limit.");
        using var target=new MemoryStream((int)file.Length);
        byte[] buffer=new byte[32768];
        while(true)
        {
            int read=file.Read(buffer,0,buffer.Length);
            if(read==0)break;
            if(target.Length+read>limit)throw new InvalidDataException("Public backup size limit.");
            target.Write(buffer,0,read);
        }
        return target.ToArray();
    }
    private static T Read<T>(byte[] bytes) where T:class=>
        JsonSerializer.Deserialize<T>(bytes,Options)??throw new InvalidDataException("Missing backup object.");
    private static byte[] Encode<T>(T value,int limit)
    {
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(value,Options);
        if(bytes.Length>limit)throw new InvalidDataException("Public backup size limit.");
        return bytes;
    }
    private static void AtomicWrite(string path,byte[] bytes,bool overwrite=true)
    {
        var parent=Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(parent);
        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Unsupported reparse point.");
        string tmp=Path.Combine(parent,".nebula-backup-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {file.Write(bytes);file.Flush(true);}
            File.Move(tmp,path,overwrite);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }

    internal static PublicBackupData Capture(string root)
    {
        int remaining=MaxBytes;
        T ReadStore<T>(string file,T fallback) where T:class
        {
            string path=Path.Combine(root,file);
            if(!File.Exists(path))return fallback;
            var bytes=ReadBytes(path,remaining);
            remaining-=bytes.Length;
            return Read<T>(bytes);
        }
        var data=new PublicBackupData(
            ReadStore(PlaylistFile,new PlaylistLibrary([],null)),ReadStore(GuideFile,new List<string>()),
            ReadStore(LogoFile,new Dictionary<string,string>()),ReadStore(RadioFile,new List<PublicRadioFavorite>()),
            ReadStore(BrowserFile,new List<Bookmark>()));
        Validate(data);
        _=Encode(new PublicBackupEnvelope(Format,1,DateTimeOffset.UtcNow,data),MaxBytes);
        return data;
    }
    internal static PublicBackupEnvelope Open(string file)
    {
        var value=Read<PublicBackupEnvelope>(ReadBytes(file,MaxBytes));
        Require(value.Format==Format&&value.Version==1);
        Validate(value.Data);return value;
    }
    internal static void Export(string root,string destination)
    {
        string relative=Path.GetRelativePath(Path.GetFullPath(root),Path.GetFullPath(destination));
        if(relative=="."||!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal))
            throw new InvalidDataException("Choose a destination outside the application store.");
        var backup=new PublicBackupEnvelope(Format,1,DateTimeOffset.UtcNow,Capture(root));
        AtomicWrite(destination,Encode(backup,MaxBytes));
    }

    internal static bool HasPending(string root)=>File.Exists(Path.Combine(root,PendingFile));
    // Cross-process gate for queue/cancel. Startup restore itself holds the exclusive app-use lock.
    private static T WithJournalGate<T>(string root,Func<T> operation)
    {
        string name="Local\\NEBULA_PublicJournal_"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(root).ToUpperInvariant())))[..24];
        using var gate=new Mutex(false,name);
        bool acquired=false;
        try
        {
            try{acquired=gate.WaitOne(TimeSpan.FromSeconds(10));}
            catch(AbandonedMutexException){acquired=true;}
            if(!acquired)throw new IOException("Backup journal gate unavailable.");
            return operation();
        }
        finally{if(acquired)gate.ReleaseMutex();}
    }
    internal static void Queue(string root,PublicBackupEnvelope backup)
    {
        WithJournalGate(root,()=>{QueueCore(root,backup);return true;});
    }
    private static void QueueCore(string root,PublicBackupEnvelope backup)
    {
        Require(backup.Format==Format&&backup.Version==1);
        Validate(backup.Data);
        _=Encode(backup,MaxBytes);
        var path=Path.Combine(root,PendingFile);
        if(File.Exists(path))throw new InvalidOperationException("A restore is already pending.");
        AtomicWrite(path,Encode(new PublicRestoreJournal(1,backup.Data,null,false),MaxJournalBytes),overwrite:false);
    }
    internal static bool CanCancelPending(string root)
    {
        try
        {
            var journal=Read<PublicRestoreJournal>(ReadBytes(Path.Combine(root,PendingFile),MaxJournalBytes));
            if(journal.Version!=1||journal.Previous!=null||journal.Rollback)return false;
            Validate(journal.Replacement);return true;
        }
        catch(Exception){return false;}
    }
    internal static bool CancelPending(string root)=>WithJournalGate(root,()=>
    {
        if(!CanCancelPending(root))return false;
        File.Delete(Path.Combine(root,PendingFile));return true;
    });
    private static void Apply(string root,PublicBackupData data)
    {
        Validate(data);
        // Pre-serialize every output before the first replacement.
        var outputs=new (string,byte[])[]
        {
            (PlaylistFile,Encode(data.Playlists,MaxBytes)),(GuideFile,Encode(data.GuideOrder,MaxBytes)),
            (LogoFile,Encode(data.TvLogos,MaxBytes)),(RadioFile,Encode(data.RadioFavorites,MaxBytes)),
            (BrowserFile,Encode(data.BrowserFavorites,MaxBytes))
        };
        foreach(var (name,bytes) in outputs)AtomicWrite(Path.Combine(root,name),bytes);
    }

    // Call before loading any module preferences at the next app start.
    // The durable journal is recorded before the first store change. A restart
    // resumes the same operation; an ordinary write failure attempts rollback.
    internal static PublicRestoreResult ApplyPending(string root)
    {
        string path=Path.Combine(root,PendingFile);
        if(!File.Exists(path))return PublicRestoreResult.None;
        PublicRestoreJournal? journal=null;
        try
        {
            journal=Read<PublicRestoreJournal>(ReadBytes(path,MaxJournalBytes));
            Require(journal.Version==1);
            Validate(journal.Replacement);
            if(journal.Previous==null)
            {
                Require(!journal.Rollback);
                journal=journal with {Previous=Capture(root)};
                AtomicWrite(path,Encode(journal,MaxJournalBytes));
            }
            Validate(journal.Previous);
            AtomicWrite(Path.Combine(root,PreviousFile),Encode(new PublicBackupEnvelope(Format,1,DateTimeOffset.UtcNow,journal.Previous!),MaxBytes));
        }
        catch(Exception){return journal?.Previous!=null?PublicRestoreResult.RecoveryRequired:PublicRestoreResult.PendingFailed;}
        try
        {
            Apply(root,journal!.Rollback?journal.Previous!:journal.Replacement);
            File.Delete(path);
            return journal.Rollback?PublicRestoreResult.FailedRolledBack:PublicRestoreResult.Applied;
        }
        catch(Exception)
        {
            try
            {
                AtomicWrite(path,Encode(journal with {Rollback=true},MaxJournalBytes));
                Apply(root,journal.Previous!);
                File.Delete(path);
                return PublicRestoreResult.FailedRolledBack;
            }
            catch(Exception){return PublicRestoreResult.RecoveryRequired;}
        }
    }
}
