using ICSharpCode.SharpZipLib.Zip;
using System.Security.Cryptography;

namespace Nebula.Windows.Personal;

// Explicit .NFC backup uses the Android category names and WinZip AES-256
// format. File contents encrypted, ZIP directory names visible. Daily
// browsing and import are NOT container operations.
internal sealed class PersonalBackupArchive
{
    internal sealed record RestoreResult(int Done,int Failed,bool Canceled=false);
    internal sealed record CheckedEntry(ZipEntry Entry,PersonalCategory Category,string Name,byte[] Hash);
    private readonly PersonalFileStore _store;
    private readonly PersonalSession _session;

    internal PersonalBackupArchive(PersonalFileStore store,PersonalSession session){_store=store;_session=session;}
    internal static string CategoryName(PersonalCategory category)=>category switch
    {
        PersonalCategory.Images=>"Bilder",PersonalCategory.Videos=>"Videos",PersonalCategory.Files=>"Dateien",
        _=>throw new ArgumentOutOfRangeException(nameof(category))
    };

    internal static bool TryEntry(string name,bool directory,out PersonalCategory category,out string file)
    {
        category=default;file="";
        if(string.IsNullOrEmpty(name)||name.Contains('\\')||name.StartsWith('/')||name.Contains(':'))return false;
        string path=directory&&name.EndsWith('/')?name[..^1]:name;
        var parts=path.Split('/');
        if(parts.Length!=(directory?1:2))return false;
        switch(parts[0])
        {
            case "Bilder":category=PersonalCategory.Images;break;
            case "Videos":category=PersonalCategory.Videos;break;
            case "Dateien":category=PersonalCategory.Files;break;
            default:return false;
        }
        if(directory)return name.EndsWith('/');
        file=parts[1];
        return PersonalFileStore.SafeName(file)&&CommanderFileOperations.ValidName(file)&&
            !file.EndsWith(".personal-part",StringComparison.OrdinalIgnoreCase);
    }

    internal static bool ValidPassword(string password,bool creating)=>password.Length<=(256)&&
        password.Length>=(creating?12:1);

    internal static byte[] CopyHash(Stream input,Stream output,long length,Func<bool> current,CancellationToken cancel)
    {
        if(length<0||length>CommanderZip.MaxExpanded)throw new InvalidDataException("Backup length limit.");
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer=new byte[128*1024];long read=0;
        try
        {
            while(true)
            {
                cancel.ThrowIfCancellationRequested();if(!current())throw new OperationCanceledException();
                int n=input.Read(buffer,0,buffer.Length);
                if(n==0)break;
                if(n>length-read)throw new InvalidDataException("Backup entry exceeds size.");
                hash.AppendData(buffer,0,n);output.Write(buffer,0,n);read+=n;
            }
            cancel.ThrowIfCancellationRequested();if(!current())throw new OperationCanceledException();
            if(read!=length)throw new InvalidDataException("Backup entry length mismatch.");
            return hash.GetHashAndReset();
        }
        finally{CryptographicOperations.ZeroMemory(buffer);}
    }

    private static void CheckEntry(ZipEntry entry,CommanderZip.AesInfo? aes,long remaining)
    {
        uint attributes=unchecked((uint)entry.ExternalFileAttributes),unixType=(attributes>>16)&0xf000;
        if(entry.ExternalFileAttributes==-1||(attributes&0x400)!=0||(attributes&8)!=0||
            unixType is not (0 or 0x4000 or 0x8000)||(unixType==0x4000&&!entry.IsDirectory)||
            (unixType==0x8000&&entry.IsDirectory)||((attributes&0x10)!=0&&!entry.IsDirectory))
            throw new InvalidDataException("Backup link or special file.");
        if(entry.Size<0||entry.Size>remaining||entry.CompressedSize<0||entry.CompressedSize>CommanderZip.MaxArchive||
            entry.CompressionMethod is not (CompressionMethod.Stored or CompressionMethod.Deflated)||
            (entry.IsDirectory&&(entry.Size!=0||entry.IsCrypted||aes!=null))||
            (!entry.IsDirectory&&(!entry.IsFile||!entry.IsCrypted||aes?.Strength!=3||entry.AESKeySize!=256||(int)entry.CompressionMethod!=aes.Method))||
            (entry.Size>64L*1024*1024&&entry.Size/1000>Math.Max(1L,entry.CompressedSize)))
            throw new InvalidDataException("Unsupported or unsafe NFC entry.");
    }

    private static byte[] VerifyEntry(ZipFile zip,ZipEntry entry,CommanderZip.AesInfo? aes,Func<bool> current,CancellationToken cancel)
    {
        using var input=zip.GetInputStream(entry);
        using var digest=SHA256.Create();
        using var hashing=new CryptoStream(Stream.Null,digest,CryptoStreamMode.Write,true);
        uint crc=CommanderZip.Transfer(input,hashing,entry.Size,cancel);
        hashing.FlushFinalBlock();
        if((aes==null||aes.Version==1)&&crc!=unchecked((uint)entry.Crc))
            throw new InvalidDataException("Backup CRC mismatch.");
        if(!current())throw new OperationCanceledException();
        return digest.Hash!;
    }

    // Validate all paths, expanded sizes, and actual AES MAC + content before
    // the UI even offers the restore action. Keep the same read-only archive
    // handle open during confirmation to prevent swapping the archive.
    internal Validated OpenValidated(string path,string password,CancellationToken cancel)
    {
        if(!ValidPassword(password,false))throw new InvalidDataException("Missing backup password.");
        long lease=_session.Lease();
        string full=Path.GetFullPath(path);_store.ExternalBackupFolder(Path.GetDirectoryName(full)!);
        if((File.GetAttributes(full)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new InvalidDataException();
        var plan=ReadArchive(full,password,lease,cancel);
        try{_store.EnsureRestoreSpace(plan.Bytes);return plan;}
        catch{plan.Dispose();throw;}
    }

    private Validated ReadArchive(string full,string password,long lease,CancellationToken cancel)
    {
        FileStream? raw=null;ZipFile? zip=null;
        Func<bool> current=()=>_session.Current(lease);
        try
        {
            cancel.ThrowIfCancellationRequested();
            raw=new FileStream(full,FileMode.Open,FileAccess.Read,FileShare.Read);
            var central=CommanderZip.ScanCentralDirectory(raw,cancel,true);
            zip=new ZipFile(raw,true){Password=password};
            if(zip.Count!=central.Entries.Count||zip.Count>CommanderZip.MaxEntries)throw new InvalidDataException("Backup count limit.");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var items=new List<(ZipEntry Entry,CommanderZip.AesInfo? Aes,PersonalCategory Category,string Name)>();
            long bytes=0;int index=0;
            foreach(ZipEntry entry in zip)
            {
                cancel.ThrowIfCancellationRequested();if(!current())throw new OperationCanceledException();
                var aes=central.Entries[index++];
                CheckEntry(entry,aes,CommanderZip.MaxExpanded-bytes);
                if(!TryEntry(entry.Name,entry.IsDirectory,out var category,out var name)||!names.Add(entry.Name.TrimEnd('/')))
                    throw new InvalidDataException("Backup has unknown or duplicate paths.");
                bytes+=entry.Size;items.Add((entry,aes,category,name));
            }
            if(items.All(i=>i.Entry.IsDirectory||i.Name.Equals(".nomedia",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Backup contains no files.");
            var results=new List<CheckedEntry>();long restoreBytes=0;
            foreach(var item in items)
            {
                cancel.ThrowIfCancellationRequested();if(!current())throw new OperationCanceledException();
                CommanderAesZip.VerifyRawMac(raw,item.Entry,item.Aes,central.Start,password,cancel);
                var hash=VerifyEntry(zip,item.Entry,item.Aes,current,cancel);
                if(item.Entry.IsDirectory||item.Name.Equals(".nomedia",StringComparison.OrdinalIgnoreCase))continue;
                restoreBytes+=item.Entry.Size;
                results.Add(new(item.Entry,item.Category,item.Name,hash));
            }
            var validated=new Validated(this,raw,zip,results,restoreBytes,lease);
            raw=null;zip=null;return validated;
        }
        finally{if(zip!=null){zip.Password=null;zip.Close();}raw?.Dispose();}
    }

    internal sealed class Validated:IDisposable
    {
        private readonly PersonalBackupArchive _owner;
        private readonly FileStream _raw;
        private readonly ZipFile _zip;
        private readonly List<CheckedEntry> _entries;
        private readonly long _lease;
        private bool _disposed,_restored;
        internal Validated(PersonalBackupArchive owner,FileStream raw,ZipFile zip,List<CheckedEntry> entries,long bytes,long lease)
        {_owner=owner;_raw=raw;_zip=zip;_entries=entries;Bytes=bytes;_lease=lease;}
        internal int Count=>_entries.Count;
        internal long Bytes{get;}
        internal bool Matches(Dictionary<string,byte[]> expected)=>expected.Count==Count&&_entries.All(item=>
            expected.TryGetValue(item.Entry.Name,out var hash)&&CryptographicOperations.FixedTimeEquals(hash,item.Hash));
        internal RestoreResult Restore(CancellationToken cancel)
        {
            if(_disposed||_restored)throw new InvalidOperationException();
            _restored=true;int done=0;
            foreach(var item in _entries)
            {
                try
                {
                    cancel.ThrowIfCancellationRequested();
                    if(!_owner._session.Current(_lease))throw new OperationCanceledException();
                    using var input=_zip.GetInputStream(item.Entry);
                    _owner._store.RestoreVerifiedCopy(item.Category,item.Name,input,item.Entry.Size,item.Hash,_lease,cancel);
                    done++;
                }
                catch(OperationCanceledException){return new(done,0,true);}
                catch(Exception){return new(done,1);}
            }
            return new(done,0);
        }
        public void Dispose()
        {
            if(_disposed)return;_disposed=true;_zip.Password=null;
            try{_zip.Close();}finally{_raw.Dispose();}
            foreach(var item in _entries)CryptographicOperations.ZeroMemory(item.Hash);
        }
    }

    internal int Create(string folder,string name,string password,CancellationToken cancel)
    {
        if(!ValidPassword(password,true)||!CommanderFileOperations.ValidName(name)||!name.EndsWith(".NFC",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid backup password or filename.");
        long lease=_session.Lease();Func<bool> current=()=>_session.Current(lease);
        folder=_store.ExternalBackupFolder(folder);
        CommanderFileOperations.RequireAbsent(folder,name,cancel);
        var categories=Enum.GetValues<PersonalCategory>();
        var snapshot=categories.SelectMany(_store.List).Where(item=>!item.Name.Equals(".nomedia",StringComparison.OrdinalIgnoreCase)).ToArray();
        if(snapshot.Length==0||snapshot.Length+categories.Length>CommanderZip.MaxEntries)throw new InvalidDataException("Backup needs files.");
        long bytes=0;
        foreach(var item in snapshot)
        {
            if(!TryEntry(CategoryName(item.Category)+"/"+item.Name,false,out _,out _)||item.Name==".nomedia"||
                item.Bytes<0||item.Bytes>CommanderZip.MaxExpanded-bytes)throw new InvalidDataException("Backup scope limit.");
            bytes+=item.Bytes;
        }
        CommanderZip.CheckSpace(folder,bytes);
        string temp=Path.Combine(folder,"."+Guid.NewGuid().ToString("N")+".nfc-part");
        var expected=new Dictionary<string,byte[]>(StringComparer.Ordinal);
        bool owned=false;
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
            {
                owned=true;
                using(var zip=new ZipOutputStream(output){IsStreamOwner=false,UseZip64=UseZip64.Dynamic})
                {
                    zip.SetLevel(1);
                    foreach(var cat in categories)
                    {
                        cancel.ThrowIfCancellationRequested();if(!current())throw new OperationCanceledException();
                        zip.Password=null;
                        zip.PutNextEntry(new ZipEntry(CategoryName(cat)+"/"){Size=0,IsUnicodeText=true,ExternalFileAttributes=0x10,CompressionMethod=CompressionMethod.Stored});
                        zip.CloseEntry();
                    }
                    foreach(var item in snapshot)
                    {
                        cancel.ThrowIfCancellationRequested();if(!current())throw new OperationCanceledException();
                        string key=CategoryName(item.Category)+"/"+item.Name;
                        string path=_store.OpenInternal(item);
                        var entry=new ZipEntry(key){Size=item.Bytes,IsUnicodeText=true,ExternalFileAttributes=0x80,
                            CompressionMethod=CompressionMethod.Deflated,AESKeySize=256};
                        zip.Password=password;zip.PutNextEntry(entry);
                        using(var source=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                            expected.Add(key,CopyHash(source,zip,item.Bytes,current,cancel));
                        zip.CloseEntry();_store.OpenInternal(item);
                    }
                    zip.Finish();zip.Password=null;
                }
                output.Flush(true);
            }
            using(var verified=ReadArchive(temp,password,lease,cancel))
                if(!verified.Matches(expected))throw new InvalidDataException("Backup readback differs.");
            CommanderFileOperations.RequireAbsent(folder,name,cancel);
            _session.Commit(lease,()=>{cancel.ThrowIfCancellationRequested();File.Move(temp,Path.Combine(folder,name),false);owned=false;});
            return snapshot.Length;
        }
        finally
        {
            foreach(var hash in expected.Values)CryptographicOperations.ZeroMemory(hash);
            if(owned)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
