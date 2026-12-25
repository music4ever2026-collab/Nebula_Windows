using System.Buffers.Binary;
using System.IO.Compression;

namespace Nebula.Windows;

public sealed class CommanderArchiveException(string message,string? temporary,Exception inner):IOException(message,inner)
{
    public string? Temporary {get;}=temporary;
}
public static class CommanderZip
{
    public const long MaxExpanded=8L*1024*1024*1024,MaxArchive=MaxExpanded+128L*1024*1024;
    public const int MaxEntries=20000,MaxDepth=64;
    private const long MaxDirectory=64L*1024*1024,Reserve=128L*1024*1024;
    private static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    private sealed record ArchiveItem(ZipArchiveEntry Entry,string Path,bool Folder);
    internal sealed record PathKind(string Path,bool Folder,bool Explicit);
    private sealed record ArchivePlan(List<ArchiveItem> Entries,List<string> Folders,long Bytes);
    internal sealed record AesInfo(int Version,int Strength,int Method);
    internal sealed record CentralInfo(long Start,List<AesInfo?> Entries);
    internal static ushort U16(ReadOnlySpan<byte> b,int i)=>BinaryPrimitives.ReadUInt16LittleEndian(b[i..]);
    internal static uint U32(ReadOnlySpan<byte> b,int i)=>BinaryPrimitives.ReadUInt32LittleEndian(b[i..]);
    private static ulong U64(ReadOnlySpan<byte> b,int i)=>BinaryPrimitives.ReadUInt64LittleEndian(b[i..]);
    internal static byte[] ReadAt(Stream stream,long offset,int count)
    {
        if(offset<0||count<0||offset>stream.Length-count)throw new InvalidDataException("Invalid ZIP structure.");
        stream.Position=offset;
        var data=new byte[count];stream.ReadExactly(data);return data;
    }
    // Read a bounded end record and walk central headers before ZipArchive
    // allocates its entry table. Reject multidisk, encryption and unsupported methods.
    internal static int CheckCentralDirectory(Stream stream,CancellationToken cancel)
        =>ScanCentralDirectory(stream,cancel,false).Entries.Count;
    internal static AesInfo? FindAesExtra(byte[] extra)
    {
        AesInfo? info=null;int pos=0;
        while(pos<extra.Length)
        {
            if(pos>extra.Length-4)throw new InvalidDataException("Malformed ZIP extra field.");
            int tag=U16(extra,pos),length=U16(extra,pos+2);pos+=4;
            if(length>extra.Length-pos)throw new InvalidDataException("Truncated ZIP extra field.");
            if(tag==0x9901)
            {
                if(info!=null||length!=7||extra[pos+2]!=(byte)'A'||extra[pos+3]!=(byte)'E')
                    throw new InvalidDataException("Malformed AES ZIP extra field.");
                info=new(U16(extra,pos),extra[pos+4],U16(extra,pos+5));
                if(info.Version is not (1 or 2)||info.Strength is not (1 or 2 or 3)||info.Method is not (0 or 8))
                    throw new InvalidDataException("Unsupported AES ZIP parameters.");
            }
            pos+=length;
        }
        return info;
    }
    internal static CentralInfo ScanCentralDirectory(Stream stream,CancellationToken cancel,bool allowAes)
    {
        long length=stream.Length;
        if(length<22||length>MaxArchive)throw new InvalidDataException("ZIP archive size limit.");
        int tailSize=(int)Math.Min(length,65557);
        var tail=ReadAt(stream,length-tailSize,tailSize);
        int e=-1;
        for(int i=tail.Length-22;i>=0;i--)
            if(U32(tail,i)==0x06054b50&&i+22+U16(tail,i+20)==tail.Length){e=i;break;}
        if(e<0||U16(tail,e+4)!=0||U16(tail,e+6)!=0)throw new InvalidDataException("Invalid or multi-volume ZIP.");
        ulong count=U16(tail,e+10),countDisk=U16(tail,e+8),size=U32(tail,e+12),offset=U32(tail,e+16);
        long end=length-tailSize+e;
        bool zip64=count==65535||countDisk==65535||size==uint.MaxValue||offset==uint.MaxValue;
        // A ZIP64 locator, if present, must point to a complete single-disk record.
        var locator=end>=20?ReadAt(stream,end-20,20):Array.Empty<byte>();
        if(locator.Length==20&&U32(locator,0)==0x07064b50)
        {
            if(U32(locator,4)!=0||U32(locator,16)!=1)throw new InvalidDataException("Multi-volume ZIP64.");
            ulong loc=U64(locator,8);
            if(loc>(ulong)(end-20)||loc>long.MaxValue)throw new InvalidDataException("Invalid ZIP64 offset.");
            var record=ReadAt(stream,(long)loc,56);
            ulong ext=U64(record,4);
            if(U32(record,0)!=0x06064b50||ext<44||ext>(ulong)MaxDirectory||
                loc+12+ext!=(ulong)(end-20)||U32(record,16)!=0||U32(record,20)!=0)
                throw new InvalidDataException("Invalid ZIP64 directory.");
            ulong c=U64(record,32),cd=U64(record,24),s=U64(record,40),o=U64(record,48);
            if((count!=65535&&count!=c)||(countDisk!=65535&&countDisk!=cd)||(size!=uint.MaxValue&&size!=s)||(offset!=uint.MaxValue&&offset!=o))
                throw new InvalidDataException("Conflicting ZIP64 directory.");
            count=c;countDisk=cd;size=s;offset=o;end=(long)loc;zip64=false;
        }
        if(zip64||count!=countDisk||count>MaxEntries||size>(ulong)MaxDirectory||offset>(ulong)end||size>(ulong)end-offset||offset+size!=(ulong)end)
            throw new InvalidDataException("Invalid or oversized ZIP directory.");
        long pos=(long)offset;
        var entries=new List<AesInfo?>((int)count);
        for(int i=0;i<(int)count;i++)
        {
            cancel.ThrowIfCancellationRequested();
            if(pos>end-46)throw new InvalidDataException("Truncated ZIP directory.");
            var header=ReadAt(stream,pos,46);
            ushort flags=U16(header,8),method=U16(header,10),name=U16(header,28),extra=U16(header,30),comment=U16(header,32);
            if(U32(header,0)!=0x02014b50||name==0||name>4096||U16(header,34)!=0||
                (flags&(0x0020|0x0040|0x2000))!=0||(!allowAes&&(flags&1)!=0)||method is not (0 or 8 or 99))
                throw new InvalidDataException("Encrypted, unsupported or malformed ZIP entry.");
            long next=pos+46L+name+extra+comment;
            if(next>end)throw new InvalidDataException("Truncated ZIP directory.");
            AesInfo? info=null;
            if(method==99)
            {
                if(!allowAes||(flags&1)==0)throw new InvalidDataException("Password-protected ZIP requires AES mode.");
                info=FindAesExtra(ReadAt(stream,pos+46+name,extra))??throw new InvalidDataException("Missing AES ZIP extra field.");
                if(info.Version==2&&U32(header,16)!=0)throw new InvalidDataException("AE-2 ZIP must not store CRC.");
            }
            else if((flags&1)!=0)throw new InvalidDataException("Unsupported legacy ZIP encryption.");
            entries.Add(info);
            pos=next;
        }
        if(pos!=end)throw new InvalidDataException("ZIP entry count or directory size mismatch.");
        stream.Position=0;return new((long)offset,entries);
    }
    public static string SafeArchivePath(string raw,bool directory)
    {
        if(string.IsNullOrEmpty(raw)||raw.Length>4096)throw new InvalidDataException("Invalid ZIP path.");
        string name=raw.Replace('\\','/');
        if(directory&&name.EndsWith('/'))name=name[..^1];
        var parts=name.Split('/');
        if(parts.Length>MaxDepth||parts.Any(p=>!CommanderFileOperations.ValidName(p)))
            throw new InvalidDataException("Unsafe ZIP path: "+raw);
        return string.Join("/",parts);
    }
    internal static void AddPath(Dictionary<string,PathKind> paths,string path,bool folder,bool explicitEntry)
    {
        if(paths.TryGetValue(path,out var old))
        {
            if(!string.Equals(old.Path,path,StringComparison.Ordinal)||old.Folder!=folder||(old.Explicit&&explicitEntry))
                throw new InvalidDataException("Conflicting ZIP entry: "+path);
            if(explicitEntry)paths[path]=new(path,folder,true);
        }
        else
        {
            if(paths.Count>=MaxEntries)throw new InvalidDataException("Too many archive paths.");
            paths.Add(path,new(path,folder,explicitEntry));
        }
    }
    private static ArchivePlan Inspect(ZipArchive archive,int expectedCount,CancellationToken cancel)
    {
        if(archive.Entries.Count!=expectedCount||expectedCount>MaxEntries)throw new InvalidDataException("ZIP entry count mismatch.");
        var paths=new Dictionary<string,PathKind>(Names);
        var entries=new List<ArchiveItem>();long total=0;
        foreach(var e in archive.Entries)
        {
            cancel.ThrowIfCancellationRequested();
            uint attributes=unchecked((uint)e.ExternalAttributes);
            uint unixType=(attributes>>16)&0xf000;
            bool folder=e.FullName.EndsWith('/')||e.FullName.EndsWith('\\');
            if((attributes&0x400)!=0||(attributes&0x08)!=0||unixType is not (0 or 0x4000 or 0x8000)||
                (unixType==0x4000&&!folder)||(unixType==0x8000&&folder)||((attributes&0x10)!=0&&!folder))
                throw new InvalidDataException("Link, special or conflicting ZIP entry: "+e.FullName);
            string path=SafeArchivePath(e.FullName,folder);
            if(e.Length<0||e.CompressedLength<0||e.Length>MaxExpanded-total||e.CompressedLength>MaxArchive||
                (folder&&e.Length!=0)||(e.Length>64L*1024*1024&&e.Length/1000>Math.Max(1L,e.CompressedLength)))
                throw new InvalidDataException("ZIP expansion limit: "+path);
            total+=e.Length;
            int slash=path.IndexOf('/');
            while(slash>=0){AddPath(paths,path[..slash],true,false);slash=path.IndexOf('/',slash+1);}
            AddPath(paths,path,folder,true);entries.Add(new(e,path,folder));
        }
        return new(entries,paths.Values.Where(v=>v.Folder).Select(v=>v.Path).OrderBy(s=>s.Count(c=>c=='/')).ThenBy(s=>s,StringComparer.Ordinal).ToList(),total);
    }
    internal static string StagePath(string stage,string normalized)
    {
        string target=Path.GetFullPath(Path.Combine(stage,normalized.Replace('/',Path.DirectorySeparatorChar)));
        if(!target.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Archive path escapes output.");
        return target;
    }
    internal static void CheckSpace(string folder,long bytes)
    {
        var drive=new DriveInfo(Path.GetPathRoot(folder)!);
        if(bytes<0||bytes>MaxExpanded||drive.AvailableFreeSpace<bytes+Reserve)
            throw new IOException("Insufficient disk space or archive size limit.");
    }
    private static uint[] BuildCrcTable()
    {
        var table=new uint[256];
        for(uint i=0;i<256;i++)
        {
            uint crc=i;
            for(int bit=0;bit<8;bit++)crc=(crc&1)!=0?0xedb88320u^(crc>>1):crc>>1;
            table[i]=crc;
        }
        return table;
    }
    private static readonly uint[] CrcTable=BuildCrcTable();
    internal static uint Transfer(Stream input,Stream output,long expected,CancellationToken cancel)
    {
        long written=0;uint crc=uint.MaxValue;
        var buffer=new byte[128*1024];
        int n;
        while((n=input.Read(buffer,0,buffer.Length))>0)
        {
            cancel.ThrowIfCancellationRequested();
            if(n>expected-written)throw new InvalidDataException("ZIP entry exceeds declared size.");
            for(int i=0;i<n;i++)crc=CrcTable[(crc^buffer[i])&255]^(crc>>8);
            output.Write(buffer,0,n);written+=n;
        }
        cancel.ThrowIfCancellationRequested();
        if(written!=expected)throw new InvalidDataException("ZIP entry length mismatch.");
        return ~crc;
    }
    private static void ReadEntry(ArchiveItem item,Stream target,CancellationToken cancel)
    {
        using var input=item.Entry.Open();
        uint crc=Transfer(input,target,item.Entry.Length,cancel);
        if(crc!=item.Entry.Crc32)throw new InvalidDataException("ZIP CRC mismatch: "+item.Path);
    }
    internal static void Cleanup(List<(string Path,bool Folder)> owned)
    {
        foreach(var item in owned.AsEnumerable().Reverse())
        {
            try
            {
                if(!File.Exists(item.Path)&&!Directory.Exists(item.Path))continue;
                CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(item.Path)!);
                if((File.GetAttributes(item.Path)&FileAttributes.ReparsePoint)!=0)continue;
                if(item.Folder)Directory.Delete(item.Path,false);else File.Delete(item.Path);
            }
            catch(Exception){}
        }
    }
    public static int Extract(string source,CommanderEntry entry,string destination,string name,CancellationToken cancel,Action<int,int>? progress=null)
    {
        cancel.ThrowIfCancellationRequested();
        string file=CommanderFileOperations.ArchiveFile(source,entry);
        if(!string.Equals(Path.GetExtension(file),".zip",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Only unencrypted ZIP is supported in this package.");
        destination=CommanderFileOperations.SafeDirectory(destination);
        CommanderFileOperations.CanonicalDirectory(destination);
        CommanderFileOperations.RequireAbsent(destination,name,cancel);
        using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        int count=CheckCentralDirectory(input,cancel);
        using var zip=new ZipArchive(input,ZipArchiveMode.Read,false);
        var plan=Inspect(zip,count,cancel);
        CheckSpace(destination,plan.Bytes);
        string stage=Path.Combine(destination,".nebula-unzip-"+Guid.NewGuid().ToString("N"));
        var owned=new List<(string Path,bool Folder)>();
        try
        {
            cancel.ThrowIfCancellationRequested();
            CommanderFileOperations.ExclusiveDirectory(stage);owned.Add((stage,true));
            foreach(string folder in plan.Folders)
            {
                cancel.ThrowIfCancellationRequested();
                string path=StagePath(stage,folder);
                CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(path)!);
                CommanderFileOperations.ExclusiveDirectory(path);owned.Add((path,true));
            }
            int done=0;
            foreach(var item in plan.Entries)
            {
                cancel.ThrowIfCancellationRequested();
                if(!item.Folder)
                {
                    string path=StagePath(stage,item.Path);
                    CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(path)!);
                    using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {owned.Add((path,false));ReadEntry(item,output,cancel);}
                }
                else ReadEntry(item,Stream.Null,cancel);
                progress?.Invoke(++done,plan.Entries.Count);
            }
            cancel.ThrowIfCancellationRequested();
            CommanderFileOperations.RequireAbsent(destination,name,cancel);
            CommanderFileOperations.SafeDirectory(stage);
            Directory.Move(stage,Path.Combine(destination,name));
            return plan.Entries.Count;
        }
        catch(Exception ex)
        {
            Cleanup(owned);
            throw new CommanderArchiveException(ex.Message,owned.Count>0&&Directory.Exists(stage)?stage:null,ex);
        }
    }
    public static int Create(CommanderArchiveSources selections,string destination,string name,int level,CancellationToken cancel,Action<int,int>? progress=null)
    {
        if(level<0||level>9)throw new ArgumentOutOfRangeException(nameof(level));
        if(!CommanderFileOperations.ValidName(name))throw new IOException("Invalid archive name.");
        if(!name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))name+=".zip";
        destination=CommanderFileOperations.SafeDirectory(destination);
        CommanderFileOperations.ValidateArchiveSources(selections,destination,cancel);
        CommanderFileOperations.RequireAbsent(destination,name,cancel);
        var nodes=selections.Roots.SelectMany(r=>r.Nodes).ToList();
        if(nodes.Count==0||nodes.Count>MaxEntries)throw new IOException("Archive entry limit.");
        long total=0;foreach(var n in nodes){if(n.Bytes<0||n.Bytes>MaxExpanded-total)throw new IOException("Archive size limit.");total+=n.Bytes;}
        CheckSpace(destination,total);
        string stage=Path.Combine(destination,".nebula-zip-"+Guid.NewGuid().ToString("N")+".tmp");
        bool owned=false;
        var crcByPath=new Dictionary<string,uint>(Names);
        CompressionLevel compression=level==0?CompressionLevel.NoCompression:level<=3?CompressionLevel.Fastest:level<=7?CompressionLevel.Optimal:CompressionLevel.SmallestSize;
        try
        {
            using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
            {
                owned=true;
                using var zip=new ZipArchive(output,ZipArchiveMode.Create,true);
                int done=0;
                foreach(var n in nodes)
                {
                    cancel.ThrowIfCancellationRequested();
                    string entryName=SafeArchivePath(n.Relative,n.Folder)+(n.Folder?"/":"");
                    var e=zip.CreateEntry(entryName,n.Folder?CompressionLevel.NoCompression:compression);
                    e.ExternalAttributes=n.Folder?0x10:0x80;
                    if(n.ModifiedUtc.Year>=1980&&n.ModifiedUtc.Year<=2107)e.LastWriteTime=new DateTimeOffset(n.ModifiedUtc);
                    uint crc=0;
                    if(!n.Folder)
                    {
                        string source=Path.Combine(selections.Source,n.Relative);
                        CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(source)!);
                        if((File.GetAttributes(source)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)
                            throw new IOException("Source link or directory: "+source);
                        using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
                        using var data=e.Open();
                        crc=Transfer(input,data,n.Bytes,cancel);
                    }
                    crcByPath.Add(entryName,crc);
                    progress?.Invoke(++done,nodes.Count);
                }
            }
            CommanderFileOperations.ValidateArchiveSources(selections,destination,cancel);
            using(var input=new FileStream(stage,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                int count=CheckCentralDirectory(input,cancel);
                using var zip=new ZipArchive(input,ZipArchiveMode.Read,false);
                var plan=Inspect(zip,count,cancel);
                if(count!=nodes.Count||plan.Bytes!=total)throw new InvalidDataException("ZIP verification failed.");
                foreach(var item in plan.Entries)
                {
                    if(!crcByPath.TryGetValue(item.Entry.FullName,out uint crc)||crc!=item.Entry.Crc32)
                        throw new InvalidDataException("ZIP verification mismatch.");
                    ReadEntry(item,Stream.Null,cancel);
                }
            }
            cancel.ThrowIfCancellationRequested();
            CommanderFileOperations.RequireAbsent(destination,name,cancel);
            File.Move(stage,Path.Combine(destination,name),false);owned=false;
            return nodes.Count;
        }
        catch(Exception ex)
        {
            if(owned)Cleanup([(stage,false)]);
            throw new CommanderArchiveException(ex.Message,owned&&File.Exists(stage)?stage:null,ex);
        }
    }
}
