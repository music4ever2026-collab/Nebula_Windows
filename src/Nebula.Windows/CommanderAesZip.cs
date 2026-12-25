using ICSharpCode.SharpZipLib.Zip;
using System.Security.Cryptography;

namespace Nebula.Windows;

public static class CommanderAesZip
{
    private sealed record Item(ZipEntry Entry,string Path,bool Folder,CommanderZip.AesInfo? Aes);
    private sealed record Plan(List<Item> Items,List<string> Folders,long Bytes);
    private static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    private static void CheckPassword(string password)
    {
        if(string.IsNullOrEmpty(password)||password.Length>256)throw new InvalidDataException("A ZIP password is required (maximum 256 characters).");
    }
    private static Plan Inspect(ZipFile zip,CommanderZip.CentralInfo central,CancellationToken cancel)
    {
        if(zip.Count!=central.Entries.Count||zip.Count>CommanderZip.MaxEntries)throw new InvalidDataException("ZIP entry count mismatch.");
        var paths=new Dictionary<string,CommanderZip.PathKind>(Names);
        var items=new List<Item>();long total=0;int index=0,encryptedFiles=0;
        foreach(ZipEntry entry in zip)
        {
            cancel.ThrowIfCancellationRequested();
            var aes=central.Entries[index++];
            bool folder=entry.Name.EndsWith('/')||entry.Name.EndsWith('\\');
            uint attributes=unchecked((uint)entry.ExternalFileAttributes),unixType=(attributes>>16)&0xf000;
            if(entry.ExternalFileAttributes==-1||(attributes&0x400)!=0||(attributes&8)!=0||unixType is not (0 or 0x4000 or 0x8000)||
                (unixType==0x4000&&!folder)||(unixType==0x8000&&folder)||((attributes&0x10)!=0&&!folder))
                throw new InvalidDataException("Link or special ZIP entry: "+entry.Name);
            if(folder!=entry.IsDirectory||(!folder&&!entry.IsFile))throw new InvalidDataException("Conflicting ZIP entry type.");
            if((aes==null&&entry.IsCrypted)||(aes!=null&&(!entry.IsCrypted||entry.AESKeySize!=aes.Strength*64+64||
                (int)entry.CompressionMethod!=aes.Method))||entry.CompressionMethod is not (CompressionMethod.Stored or CompressionMethod.Deflated))
                throw new InvalidDataException("Unsupported ZIP encryption or compression.");
            if(aes!=null&&!folder)encryptedFiles++;
            string path=CommanderZip.SafeArchivePath(entry.Name,folder);
            if(entry.Size<0||entry.CompressedSize<0||entry.Size>CommanderZip.MaxExpanded-total||entry.CompressedSize>CommanderZip.MaxArchive||
                (folder&&entry.Size!=0)||(entry.Size>64L*1024*1024&&entry.Size/1000>Math.Max(1L,entry.CompressedSize)))
                throw new InvalidDataException("ZIP expansion limit: "+path);
            if(aes?.Version==1&&(entry.Crc<0||entry.Crc>uint.MaxValue))throw new InvalidDataException("Missing AE-1 CRC.");
            total+=entry.Size;
            for(int slash=path.IndexOf('/');slash>=0;slash=path.IndexOf('/',slash+1))
                CommanderZip.AddPath(paths,path[..slash],true,false);
            CommanderZip.AddPath(paths,path,folder,true);
            items.Add(new(entry,path,folder,aes));
        }
        if(encryptedFiles==0)throw new InvalidDataException("No encrypted file in this ZIP. Leave the password blank for an ordinary ZIP.");
        return new(items,paths.Values.Where(v=>v.Folder).Select(v=>v.Path).OrderBy(s=>s.Count(c=>c=='/')).ThenBy(s=>s,StringComparer.Ordinal).ToList(),total);
    }
    // WinZip AES authenticates compressed/encrypted bytes, not file names/metadata.
    // Verify the raw HMAC before decompression regardless of inflater read-ahead.
    // The pinned library alone handles encryption and decryption.
    private static void VerifyMac(Stream raw,Item item,long centralStart,string password,CancellationToken cancel)=>
        VerifyRawMac(raw,item.Entry,item.Aes,centralStart,password,cancel);

    internal static void VerifyRawMac(Stream raw,ZipEntry entry,CommanderZip.AesInfo? aes,long centralStart,string password,CancellationToken cancel)
    {
        if(aes is not {} info)return;
        long offset=entry.Offset;
        if(offset<0||offset>centralStart-30)throw new InvalidDataException("Invalid AES local header offset.");
        var header=CommanderZip.ReadAt(raw,offset,30);
        ushort flags=CommanderZip.U16(header,6),method=CommanderZip.U16(header,8),name=CommanderZip.U16(header,26),extra=CommanderZip.U16(header,28);
        long start=offset+30L+name+extra;
        if(CommanderZip.U32(header,0)!=0x04034b50||method!=99||(flags&1)==0||(flags&(0x20|0x40|0x2000))!=0||
           start>centralStart||entry.CompressedSize>centralStart-start)
            throw new InvalidDataException("Conflicting AES ZIP local header.");
        var local=CommanderZip.FindAesExtra(CommanderZip.ReadAt(raw,offset+30L+name,extra));
        if(local!=info)throw new InvalidDataException("Conflicting AES parameters.");
        int saltBytes=4*info.Strength+4,keyBytes=saltBytes*2;
        long cipherBytes=entry.CompressedSize-saltBytes-2-10;
        if(cipherBytes<0)throw new InvalidDataException("Truncated AES ZIP data.");
        byte[] salt=CommanderZip.ReadAt(raw,start,saltBytes),verifier=CommanderZip.ReadAt(raw,start+saltBytes,2);
        byte[] material=Rfc2898DeriveBytes.Pbkdf2(password,salt,1000,HashAlgorithmName.SHA1,keyBytes*2+2);
        byte[] authKey=material.AsSpan(keyBytes,keyBytes).ToArray();
        try
        {
            if(!CryptographicOperations.FixedTimeEquals(material.AsSpan(keyBytes*2,2),verifier))
                throw new InvalidDataException("ZIP password or authentication incorrect.");
            using var mac=IncrementalHash.CreateHMAC(HashAlgorithmName.SHA1,authKey);
            raw.Position=start+saltBytes+2;
            var buffer=new byte[128*1024];
            long remaining=cipherBytes;
            while(remaining>0)
            {
                cancel.ThrowIfCancellationRequested();
                int count=(int)Math.Min(buffer.Length,remaining);
                raw.ReadExactly(buffer.AsSpan(0,count));mac.AppendData(buffer,0,count);remaining-=count;
            }
            byte[] calculated=mac.GetHashAndReset(),expected=CommanderZip.ReadAt(raw,start+saltBytes+2+cipherBytes,10);
            if(!CryptographicOperations.FixedTimeEquals(calculated.AsSpan(0,10),expected))
                throw new InvalidDataException("ZIP password or authentication incorrect.");
        }
        finally{CryptographicOperations.ZeroMemory(material);CryptographicOperations.ZeroMemory(authKey);}
    }
    private static uint ReadItem(ZipFile zip,Item item,Stream target,CancellationToken cancel)
    {
        using var entry=zip.GetInputStream(item.Entry);
        uint crc=CommanderZip.Transfer(entry,target,item.Entry.Size,cancel);
        if((item.Aes==null||item.Aes.Version==1)&&crc!=unchecked((uint)item.Entry.Crc))
            throw new InvalidDataException("ZIP CRC mismatch: "+item.Path);
        return crc;
    }
    public static int Extract(string source,CommanderEntry entry,string destination,string name,string password,CancellationToken cancel,Action<int,int>? progress=null)
    {
        CheckPassword(password);cancel.ThrowIfCancellationRequested();
        string file=CommanderFileOperations.ArchiveFile(source,entry);
        if(!string.Equals(Path.GetExtension(file),".zip",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Expected ZIP archive.");
        destination=CommanderFileOperations.SafeDirectory(destination);
        CommanderFileOperations.CanonicalDirectory(destination);
        CommanderFileOperations.RequireAbsent(destination,name,cancel);
        using var raw=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        var central=CommanderZip.ScanCentralDirectory(raw,cancel,true);
        using var zip=new ZipFile(raw,true){Password=password};
        var plan=Inspect(zip,central,cancel);
        CommanderZip.CheckSpace(destination,plan.Bytes);
        // Authenticate all encrypted entries before creating any output.
        foreach(var item in plan.Items)VerifyMac(raw,item,central.Start,password,cancel);
        string stage=Path.Combine(destination,".nebula-aes-unzip-"+Guid.NewGuid().ToString("N"));
        var owned=new List<(string Path,bool Folder)>();
        try
        {
            cancel.ThrowIfCancellationRequested();
            CommanderFileOperations.ExclusiveDirectory(stage);owned.Add((stage,true));
            foreach(string folder in plan.Folders)
            {
                cancel.ThrowIfCancellationRequested();
                string path=CommanderZip.StagePath(stage,folder);
                CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(path)!);
                CommanderFileOperations.ExclusiveDirectory(path);owned.Add((path,true));
            }
            int done=0;
            foreach(var item in plan.Items)
            {
                cancel.ThrowIfCancellationRequested();
                if(!item.Folder)
                {
                    string path=CommanderZip.StagePath(stage,item.Path);
                    CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(path)!);
                    using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {owned.Add((path,false));ReadItem(zip,item,output,cancel);}
                }
                else ReadItem(zip,item,Stream.Null,cancel);
                progress?.Invoke(++done,plan.Items.Count);
            }
            cancel.ThrowIfCancellationRequested();
            CommanderFileOperations.RequireAbsent(destination,name,cancel);
            CommanderFileOperations.SafeDirectory(stage);
            Directory.Move(stage,Path.Combine(destination,name));
            return plan.Items.Count;
        }
        catch(Exception ex)
        {
            CommanderZip.Cleanup(owned);
            throw new CommanderArchiveException(ex.Message,owned.Count>0&&Directory.Exists(stage)?stage:null,ex);
        }
        finally{zip.Password=null;}
    }
    public static int Create(CommanderArchiveSources selections,string destination,string name,int level,string password,CancellationToken cancel,Action<int,int>? progress=null)
    {
        CheckPassword(password);
        if(level<0||level>9)throw new ArgumentOutOfRangeException(nameof(level));
        if(!CommanderFileOperations.ValidName(name))throw new IOException("Invalid archive name.");
        if(!name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))name+=".zip";
        destination=CommanderFileOperations.SafeDirectory(destination);
        CommanderFileOperations.ValidateArchiveSources(selections,destination,cancel);
        CommanderFileOperations.RequireAbsent(destination,name,cancel);
        var nodes=selections.Roots.SelectMany(r=>r.Nodes).ToList();
        if(nodes.Count==0||nodes.Count>CommanderZip.MaxEntries||nodes.All(n=>n.Folder))throw new IOException("Select at least one file to encrypt.");
        long total=0;foreach(var n in nodes){if(n.Bytes<0||n.Bytes>CommanderZip.MaxExpanded-total)throw new IOException("Archive size limit.");total+=n.Bytes;}
        CommanderZip.CheckSpace(destination,total);
        string stage=Path.Combine(destination,".nebula-aes-zip-"+Guid.NewGuid().ToString("N")+".tmp");
        bool owned=false;
        var crcByPath=new Dictionary<string,uint>(Names);
        try
        {
            using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
            {
                owned=true;
                using var zip=new ZipOutputStream(output){IsStreamOwner=false,UseZip64=UseZip64.Dynamic};
                zip.SetLevel(level);
                int done=0;
                foreach(var n in nodes)
                {
                    cancel.ThrowIfCancellationRequested();
                    string entryName=CommanderZip.SafeArchivePath(n.Relative,n.Folder)+(n.Folder?"/":"");
                    var e=new ZipEntry(entryName){Size=n.Bytes,IsUnicodeText=true,ExternalFileAttributes=n.Folder?0x10:0x80,
                        CompressionMethod=n.Folder||level==0?CompressionMethod.Stored:CompressionMethod.Deflated};
                    if(n.ModifiedUtc.Year>=1980&&n.ModifiedUtc.Year<=2107)e.DateTime=n.ModifiedUtc;
                    zip.Password=n.Folder?null:password;
                    if(!n.Folder)e.AESKeySize=256;
                    zip.PutNextEntry(e);
                    uint crc=0;
                    if(!n.Folder)
                    {
                        string source=Path.Combine(selections.Source,n.Relative);
                        CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(source)!);
                        if((File.GetAttributes(source)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)
                            throw new IOException("Source link or directory: "+source);
                        using var data=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
                        crc=CommanderZip.Transfer(data,zip,n.Bytes,cancel);
                    }
                    zip.CloseEntry();crcByPath.Add(entryName,crc);
                    progress?.Invoke(++done,nodes.Count);
                }
                zip.Finish();zip.Password=null;
            }
            CommanderFileOperations.ValidateArchiveSources(selections,destination,cancel);
            using(var raw=new FileStream(stage,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                var central=CommanderZip.ScanCentralDirectory(raw,cancel,true);
                using var zip=new ZipFile(raw,true){Password=password};
                var plan=Inspect(zip,central,cancel);
                if(plan.Items.Count!=nodes.Count||plan.Bytes!=total)throw new InvalidDataException("Encrypted ZIP verification failed.");
                foreach(var item in plan.Items)
                {
                    if(!item.Folder&&item.Aes?.Strength!=3)throw new InvalidDataException("A file was not encrypted with AES-256.");
                    VerifyMac(raw,item,central.Start,password,cancel);
                    uint crc=ReadItem(zip,item,Stream.Null,cancel);
                    if(!crcByPath.TryGetValue(item.Entry.Name,out uint expected)||crc!=expected)
                        throw new InvalidDataException("Encrypted ZIP readback mismatch.");
                }
                zip.Password=null;
            }
            cancel.ThrowIfCancellationRequested();
            CommanderFileOperations.RequireAbsent(destination,name,cancel);
            File.Move(stage,Path.Combine(destination,name),false);owned=false;
            return nodes.Count;
        }
        catch(Exception ex)
        {
            if(owned)CommanderZip.Cleanup([(stage,false)]);
            throw new CommanderArchiveException(ex.Message,owned&&File.Exists(stage)?stage:null,ex);
        }
    }
}
