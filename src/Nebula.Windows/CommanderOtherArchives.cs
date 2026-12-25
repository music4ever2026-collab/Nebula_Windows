using SharpCompress.Archives;
using SharpCompress.Archives.Rar;
using SharpCompress.Archives.SevenZip;
using SharpCompress.Common;
using SharpCompress.Common.Rar;
using SharpCompress.Common.SevenZip;
using SharpCompress.Compressors.LZMA;
using SharpCompress.Readers;
using SharpCompress.Writers.SevenZip;

namespace Nebula.Windows;

public static class CommanderOtherArchives
{
    private sealed record Item(IArchiveEntry Entry,string Path,bool Folder);
    private sealed record Plan(List<Item> Items,List<string> Folders,long Bytes);
    private static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    static CommanderOtherArchives()
    {
        // Process-wide limits; Commander serializes archive operations.
        DictionarySizeLimits.Rar4=4L<<20;
        DictionarySizeLimits.Rar5=64L<<20;
        DictionarySizeLimits.Lzma=DictionarySizeLimits.Lzma2=DictionarySizeLimits.Ppmd=64L<<20;
    }
    private static bool IsSeven(string file)=>string.Equals(Path.GetExtension(file),".7z",StringComparison.OrdinalIgnoreCase);
    public static bool IsSupported(string name)=>IsSeven(name)||string.Equals(Path.GetExtension(name),".rar",StringComparison.OrdinalIgnoreCase);
    private static IArchive Open(Stream raw,bool seven,string password,CancellationToken cancel,out int? count)
    {
        cancel.ThrowIfCancellationRequested();
        if(raw.Length<7||raw.Length>CommanderZip.MaxArchive)throw new InvalidDataException("Archive size limit.");
        if(seven)count=CommanderSevenZipGuard.Check(raw,cancel);
        else
        {
            count=null;
            var magic=CommanderZip.ReadAt(raw,0,(int)Math.Min(8,raw.Length));
            byte[] rar4=[0x52,0x61,0x72,0x21,0x1a,0x07,0],rar5=[0x52,0x61,0x72,0x21,0x1a,0x07,1,0];
            if(!magic.AsSpan().StartsWith(rar4)&&!magic.AsSpan().StartsWith(rar5))
                throw new InvalidDataException("Expected single RAR volume, no self-extracting archive.");
            if(password.Length!=0)throw new InvalidDataException("Encrypted RAR is not supported in this package.");
            raw.Position=0;
        }
        var options=new ReaderOptions{LeaveStreamOpen=true,LookForHeader=false,DisableCheckIncomplete=false,
            Password=seven&&password.Length!=0?password:null,BufferSize=128*1024};
        return seven?SevenZipArchive.OpenArchive(raw,options):RarArchive.OpenArchive(raw,options);
    }
    private static void EntryType(IEntry entry)
    {
        if(entry.LinkTarget!=null||entry is RarEntry{IsRedir:true}||entry is SevenZipArchiveEntry{IsAnti:true})
            throw new InvalidDataException("Link, redirection or anti-item: "+entry.Key);
        uint attrs=unchecked((uint)(entry.Attrib??0));
        uint upper=(attrs>>16)&0xf000,lower=attrs&0xf000;
        if((attrs&0x400)!=0||upper is not (0 or 0x4000 or 0x8000)||lower is 0xa000 or 0x6000 or 0x2000 or 0x1000 or 0xc000||
           (upper==0x4000&&!entry.IsDirectory)||(upper==0x8000&&entry.IsDirectory))
            throw new InvalidDataException("Special archive entry: "+entry.Key);
        if(entry is SevenZipEntry seven&&seven.ExtendedAttrib is int ext)
        {
            uint type=unchecked((uint)ext)&0xf000;
            if(type is not (0 or 0x4000 or 0x8000))throw new InvalidDataException("Special 7z extended attribute.");
        }
    }
    private static Plan Inspect(IArchive archive,bool seven,int? expected,long archiveBytes,string password,CancellationToken cancel)
    {
        var paths=new Dictionary<string,CommanderZip.PathKind>(Names);
        var items=new List<Item>();long total=0;bool encrypted=false;
        foreach(var entry in archive.Entries)
        {
            cancel.ThrowIfCancellationRequested();
            if(items.Count>=CommanderZip.MaxEntries)throw new InvalidDataException("Archive entry limit.");
            EntryType(entry);
            if(!entry.IsComplete||entry.IsSplitAfter||(!seven&&(entry.VolumeIndexFirst!=0||entry.VolumeIndexLast!=0)))
                throw new InvalidDataException("Split or incomplete archive.");
            bool folder=entry.IsDirectory;
            string path=CommanderZip.SafeArchivePath(entry.Key??"",folder);
            long bytes=entry.Size;
            if(bytes<0||bytes>CommanderZip.MaxExpanded-total||(folder&&bytes!=0))throw new InvalidDataException("Archive output size limit.");
            if(entry.IsEncrypted)
            {
                encrypted=true;
                if(!seven||string.IsNullOrEmpty(password))throw new InvalidDataException("Unsupported encryption or missing 7z password.");
                if(!folder&&bytes>0&&entry.Crc==0)throw new InvalidDataException("Encrypted file lacks verifiable CRC.");
            }
            total+=bytes;
            for(int slash=path.IndexOf('/');slash>=0;slash=path.IndexOf('/',slash+1))
                CommanderZip.AddPath(paths,path[..slash],true,false);
            CommanderZip.AddPath(paths,path,folder,true);
            items.Add(new(entry,path,folder));
        }
        if(expected.HasValue&&expected.Value!=items.Count||archive.Volumes.Count()!=1||
           (total>64L*1024*1024&&total/1000>Math.Max(1L,archiveBytes)))
            throw new InvalidDataException("Archive count, volume or expansion limit.");
        if(password.Length>0&&!encrypted)throw new InvalidDataException("This archive has no encrypted file. Leave password blank.");
        return new(items,paths.Values.Where(v=>v.Folder).Select(v=>v.Path).OrderBy(s=>s.Count(ch=>ch=='/')).ThenBy(s=>s,StringComparer.Ordinal).ToList(),total);
    }
    private static void Match(IEntry actual,Item item)
    {
        EntryType(actual);
        if(actual.IsDirectory!=item.Folder||actual.Size!=item.Entry.Size||actual.IsEncrypted!=item.Entry.IsEncrypted||
           !string.Equals(CommanderZip.SafeArchivePath(actual.Key??"",actual.IsDirectory),item.Path,StringComparison.Ordinal))
            throw new InvalidDataException("Archive entry changed between inspection and extraction.");
    }
    // Read each entry once in sequential order for solid RAR / 7z. A failed
    // entry must cancel the reader before disposal (otherwise it may drain it).
    private static void ReadAll(IArchive archive,Plan plan,bool seven,string? stage,List<(string Path,bool Folder)> owned,
        CancellationToken cancel,Action<int,int>? progress,Dictionary<string,uint>? expectedCrc=null)
    {
        int done=0;
        void Read(Item item,Stream input)
        {
            cancel.ThrowIfCancellationRequested();
            uint crc;
            if(stage!=null&&!item.Folder)
            {
                string path=CommanderZip.StagePath(stage,item.Path);
                CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(path)!);
                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {owned.Add((path,false));crc=CommanderZip.Transfer(input,output,item.Entry.Size,cancel);}
            }
            else crc=CommanderZip.Transfer(input,Stream.Null,item.Entry.Size,cancel);
            // RAR uses CRC/BLAKE2 verification in its unencrypted decoder.
            // 7z Crc is zero when unavailable; encrypted nonempty entries must have CRC.
            if(seven&&!item.Folder&&item.Entry.Crc!=0&&crc!=unchecked((uint)item.Entry.Crc))
                throw new InvalidDataException("7z entry CRC mismatch.");
            if(expectedCrc!=null&&(!expectedCrc.TryGetValue(item.Path,out uint expected)||expected!=crc))
                throw new InvalidDataException("7z readback mismatch.");
            done++;
            progress?.Invoke(done,plan.Items.Count);
        }
        if(seven||archive.IsSolid)
        {
            var pending=plan.Items.ToDictionary(i=>i.Path,Names);
            using var reader=archive.ExtractAllEntries();
            try
            {
                while(reader.MoveToNextEntry())
                {
                    cancel.ThrowIfCancellationRequested();
                    var actual=reader.Entry;
                    string path=CommanderZip.SafeArchivePath(actual.Key??"",actual.IsDirectory);
                    if(!pending.Remove(path,out var item))throw new InvalidDataException("Unexpected archive entry.");
                    Match(actual,item);
                    if(item.Folder){Read(item,Stream.Null);continue;}
                    using var data=reader.OpenEntryStream();
                    try{Read(item,data);}
                    catch{reader.Cancel();throw;}
                }
                if(pending.Count!=0)throw new InvalidDataException("Incomplete archive.");
            }
            catch{reader.Cancel();throw;}
        }
        else
        {
            foreach(var item in plan.Items)
            {
                cancel.ThrowIfCancellationRequested();
                if(item.Folder){Read(item,Stream.Null);continue;}
                using var input=item.Entry.OpenEntryStream();
                Read(item,input);
            }
        }
        if(done!=plan.Items.Count)throw new InvalidDataException("Archive entry count changed.");
    }
    public static int Extract(string source,CommanderEntry entry,string destination,string name,string password,CancellationToken cancel,Action<int,int>? progress=null)
    {
        if(password.Length>256)throw new InvalidDataException("Archive password too long.");
        string file=CommanderFileOperations.ArchiveFile(source,entry);
        if(!IsSupported(file))throw new InvalidDataException("Unsupported archive.");
        bool seven=IsSeven(file);
        destination=CommanderFileOperations.SafeDirectory(destination);
        CommanderFileOperations.CanonicalDirectory(destination);
        CommanderFileOperations.RequireAbsent(destination,name,cancel);
        using var raw=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        using var archive=Open(raw,seven,password,cancel,out int? count);
        var plan=Inspect(archive,seven,count,raw.Length,password,cancel);
        CommanderZip.CheckSpace(destination,plan.Bytes);
        string stage=Path.Combine(destination,".nebula-extract-"+Guid.NewGuid().ToString("N"));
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
            ReadAll(archive,plan,seven,stage,owned,cancel,progress);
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
        finally{archive.ReaderOptions.Password=null;}
    }
    private sealed class BoundedInput(Stream source,long expected,CancellationToken cancel):Stream
    {
        private long position;
        public override bool CanRead=>true;
        public override bool CanSeek=>false;
        public override bool CanWrite=>false;
        public override long Length=>expected;
        public override long Position{get=>position;set=>throw new NotSupportedException();}
        public override int Read(byte[] buffer,int offset,int count)
        {
            cancel.ThrowIfCancellationRequested();if(count==0)return 0;int read=source.Read(buffer,offset,count);
            if(read>expected-position||read==0&&position!=expected)throw new IOException("Archive source length changed.");
            position+=read;return read;
        }
        public override void Flush(){}
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    }
    public static int CreateSevenZip(CommanderArchiveSources selections,string destination,string name,int level,CancellationToken cancel,Action<int,int>? progress=null)
    {
        if(level<1||level>9)throw new ArgumentOutOfRangeException(nameof(level));
        if(!CommanderFileOperations.ValidName(name))throw new IOException("Invalid archive name.");
        if(!name.EndsWith(".7z",StringComparison.OrdinalIgnoreCase))name+=".7z";
        destination=CommanderFileOperations.SafeDirectory(destination);
        CommanderFileOperations.ValidateArchiveSources(selections,destination,cancel);
        CommanderFileOperations.RequireAbsent(destination,name,cancel);
        var nodes=selections.Roots.SelectMany(r=>r.Nodes).ToList();
        if(nodes.Count==0||nodes.Count>CommanderZip.MaxEntries)throw new IOException("Archive entry limit.");
        long total=0;foreach(var n in nodes){if(n.Bytes<0||n.Bytes>CommanderZip.MaxExpanded-total)throw new IOException("Archive size limit.");total+=n.Bytes;}
        CommanderZip.CheckSpace(destination,total);
        string stage=Path.Combine(destination,".nebula-7z-"+Guid.NewGuid().ToString("N")+".tmp");
        bool owned=false;
        var crcByPath=new Dictionary<string,uint>(Names);
        int dictionary=level<=3?1<<20:level<=6?2<<20:4<<20;
        int fast=level<=3?16:level<=6?32:64;
        try
        {
            using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
            {
                owned=true;
                var options=new SevenZipWriterOptions(CompressionType.LZMA2){LeaveStreamOpen=true,CompressHeader=false,
                    BufferSize=128*1024,LzmaProperties=new LzmaEncoderProperties(false,dictionary,fast)};
                using var writer=new SevenZipWriter(output,options);
                int done=0;
                foreach(var n in nodes)
                {
                    cancel.ThrowIfCancellationRequested();
                    string entryName=CommanderZip.SafeArchivePath(n.Relative,n.Folder);
                    uint crc=0;
                    if(n.Folder)writer.WriteDirectory(entryName,n.ModifiedUtc);
                    else
                    {
                        string source=Path.Combine(selections.Source,n.Relative);
                        CommanderFileOperations.SafeDirectory(Path.GetDirectoryName(source)!);
                        if((File.GetAttributes(source)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)
                            throw new IOException("Source link or directory: "+source);
                        using var data=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
                        crc=CommanderZip.Transfer(data,Stream.Null,n.Bytes,cancel);
                        data.Position=0;
                        using var bounded=new BoundedInput(data,n.Bytes,cancel);
                        writer.Write(entryName,bounded,n.ModifiedUtc);
                        if(bounded.Position!=n.Bytes)throw new IOException("Incomplete archive source.");
                    }
                    crcByPath.Add(entryName,crc);done++;
                    progress?.Invoke(done,nodes.Count);
                }
            }
            CommanderFileOperations.ValidateArchiveSources(selections,destination,cancel);
            using(var raw=new FileStream(stage,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                using var verification=Open(raw,true,"",cancel,out int? count);
                var actual=Inspect(verification,true,count,raw.Length,"",cancel);
                if(actual.Items.Count!=nodes.Count||actual.Bytes!=total)throw new InvalidDataException("7z verification failed.");
                ReadAll(verification,actual,true,null,[],cancel,null,crcByPath);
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
