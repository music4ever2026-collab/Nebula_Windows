using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Nebula.Windows;

public sealed record CommanderCopyNode(string Relative,bool Folder,long Bytes,DateTime ModifiedUtc);
public sealed record CommanderCopyRoot(string Name,IReadOnlyList<CommanderCopyNode> Nodes);
public sealed record CommanderCopyPlan(string Source,string Destination,IReadOnlyList<CommanderCopyRoot> Roots);
public sealed record CommanderArchiveSources(string Source,string Identity,IReadOnlyList<CommanderCopyRoot> Roots);
public sealed record CommanderRemovalPlan(string Source,string Identity,IReadOnlyList<CommanderCopyRoot> Roots);
public sealed record CommanderRemovalOutcome(int Recycled,int Removed,int Remaining,string? Error)
{
    public bool Complete=>Error==null&&Recycled==Removed&&Remaining==0;
}
public sealed class CommanderCopyException(string message,int published,string? leftover,Exception inner):IOException(message,inner)
{
    public int Published {get;}=published;
    public string? Leftover {get;}=leftover;
}
public static class CommanderFileOperations
{
    private const int MaxNodes=20000,MaxDepth=64;
    private static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    private static readonly HashSet<string> Devices=new(new[]{"CON","PRN","AUX","NUL","CONIN$","CONOUT$","CLOCK$",
        "COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9",
        "COM¹","COM²","COM³","LPT¹","LPT²","LPT³"},Names);
    public static bool ValidName(string? name)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Length>255||name is "." or ".."||name.EndsWith('.')||name.EndsWith(' '))return false;
        if(name.Any(c=>c<32||"<>:\"/\\|?*".Contains(c)))return false;
        return !Devices.Contains(name.Split('.')[0].TrimEnd(' '));
    }
    private static string PathOnly(string path)
    {
        if(path.StartsWith(@"\\?\",StringComparison.Ordinal)||path.StartsWith(@"\\.\",StringComparison.Ordinal))
            throw new IOException("Device paths are not supported.");
        return CommanderLibrary.Absolute(path);
    }
    public static string SafeDirectory(string path)
    {
        string full=PathOnly(path);
        for(string? current=full;current!=null;current=Directory.GetParent(current)?.FullName)
        {
            var a=File.GetAttributes(current);
            if((a&FileAttributes.Directory)==0||(a&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Unavailable directory or filesystem link: "+current);
        }
        return full;
    }
    // A volume-GUID path resolves drive aliases (including SUBST) and short names.
    // Fail closed on network providers without a reliable canonical local volume.
    internal static string CanonicalDirectory(string path)
    {
        path=SafeDirectory(path);
        if(!OperatingSystem.IsWindows())return path;
        using var handle=CreateFileW(path,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero);
        if(handle.IsInvalid)throw new IOException("Cannot resolve folder identity: "+path,new Win32Exception(Marshal.GetLastWin32Error()));
        var buffer=new StringBuilder(32768);
        uint size=GetFinalPathNameByHandleW(handle,buffer,(uint)buffer.Capacity,1);
        if(size==0||size>=(uint)buffer.Capacity)throw new IOException("Local volume identity unavailable: "+path,new Win32Exception(Marshal.GetLastWin32Error()));
        return buffer.ToString().TrimEnd('\\');
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    private static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file,StringBuilder path,uint chars,uint flags);
    private static FileAttributes? AttributesIfPresent(string path)
    {
        try{return File.GetAttributes(path);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }
    private static HashSet<string> ExistingNames(string directory,CancellationToken cancel)
    {
        var existing=new HashSet<string>(Names);
        int count=0;
        foreach(var path in Directory.EnumerateFileSystemEntries(SafeDirectory(directory)))
        {
            cancel.ThrowIfCancellationRequested();
            if(++count>100000)throw new IOException("Target folder too large for safe collision check.");
            existing.Add(Path.GetFileName(path));
        }
        return existing;
    }
    internal static void RequireAbsent(string parent,string name,CancellationToken cancel)
    {
        if(!ValidName(name))throw new IOException("Invalid Windows name: "+name);
        if(ExistingNames(parent,cancel).Contains(name)||AttributesIfPresent(Path.Combine(parent,name))!=null)
            throw new IOException("Target already exists: "+Path.Combine(parent,name));
    }
    private static bool Within(string path,string folder)
    {
        string prefix=Path.EndsInDirectorySeparator(folder)?folder:folder+Path.DirectorySeparatorChar;
        return Names.Equals(path,folder)||path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase);
    }
    private static (bool Folder,long Bytes,DateTime Modified) Stat(string path)
    {
        var a=File.GetAttributes(path);
        if((a&FileAttributes.ReparsePoint)!=0)throw new IOException("Filesystem link: "+path);
        bool folder=(a&FileAttributes.Directory)!=0;
        if(folder)return (true,0,Directory.GetLastWriteTimeUtc(path));
        var info=new FileInfo(path);
        return (false,info.Length,info.LastWriteTimeUtc);
    }
    private static CommanderCopyNode Node(string parent,string path)
    {
        string rel=Path.GetRelativePath(parent,path);
        if(Path.IsPathRooted(rel)||rel.Split(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).Any(n=>!ValidName(n)))
            throw new IOException("Invalid relative path: "+rel);
        var s=Stat(path);
        return new(rel,s.Folder,s.Bytes,s.Modified);
    }
    private static CommanderCopyRoot Snapshot(string source,string name,ref int count,CancellationToken cancel)
    {
        var result=new List<CommanderCopyNode>();
        var pending=new Stack<(string Path,int Depth)>();
        pending.Push((Path.Combine(source,name),0));
        while(pending.TryPop(out var entry))
        {
            cancel.ThrowIfCancellationRequested();
            if(++count>MaxNodes||entry.Depth>MaxDepth)throw new IOException("Transfer exceeds safe entry/depth limit.");
            SafeDirectory(Path.GetDirectoryName(entry.Path)!);
            var node=Node(source,entry.Path);result.Add(node);
            if(!node.Folder)continue;
            var names=new HashSet<string>(Names);
            foreach(var child in Directory.EnumerateFileSystemEntries(entry.Path))
            {
                cancel.ThrowIfCancellationRequested();
                if(count+pending.Count>=MaxNodes||!names.Add(Path.GetFileName(child)))throw new IOException("Too many or conflicting entries: "+entry.Path);
                pending.Push((child,entry.Depth+1));
            }
        }
        return new(name,result.OrderBy(n=>n.Relative,StringComparer.Ordinal).ToList());
    }
    private static string SelectedPath(string source,CommanderEntry entry)
    {
        if(entry.IsParent||entry.IsLink||!ValidName(entry.Name))throw new IOException("Select a regular file or folder.");
        string path=PathOnly(entry.FullPath);
        if(!Names.Equals(Path.GetDirectoryName(path),source)||!string.Equals(Path.GetFileName(path),entry.Name,StringComparison.Ordinal))
            throw new IOException("Selection is not a direct entry of the source.");
        SafeDirectory(source);
        var s=Stat(path);
        if(s.Folder!=entry.IsFolder||s.Bytes!=entry.Bytes||s.Modified!=entry.ModifiedUtc)
            throw new IOException("Selection changed; refresh: "+path);
        return path;
    }
    public static CommanderArchiveSources PrepareArchive(string source,IReadOnlyList<CommanderEntry> selection,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        source=SafeDirectory(source);
        string identity=CanonicalDirectory(source);
        if(selection.Count==0||selection.Count>256)throw new IOException("Select up to 256 regular entries.");
        int count=0;var seen=new HashSet<string>(Names);var roots=new List<CommanderCopyRoot>();
        foreach(var entry in selection)
        {
            cancel.ThrowIfCancellationRequested();
            SelectedPath(source,entry);
            if(!seen.Add(entry.Name))throw new IOException("Duplicate archive selection.");
            roots.Add(Snapshot(source,entry.Name,ref count,cancel));
        }
        return new(source,identity,roots);
    }
    public static void ValidateArchiveSources(CommanderArchiveSources plan,string destination,CancellationToken cancel)
    {
        string source=SafeDirectory(plan.Source),targetIdentity=CanonicalDirectory(destination);
        if(!Names.Equals(CanonicalDirectory(source),plan.Identity)||plan.Roots.Count==0||plan.Roots.Count>256)
            throw new IOException("Archive source location changed.");
        int count=0;var seen=new HashSet<string>(Names);
        foreach(var root in plan.Roots)
        {
            cancel.ThrowIfCancellationRequested();
            if(!ValidName(root.Name)||!seen.Add(root.Name))throw new IOException("Invalid archive selection.");
            string path=Path.Combine(source,root.Name);
            if(Stat(path).Folder&&Within(targetIdentity,CanonicalDirectory(path)))
                throw new IOException("Archive destination inside selected folder.");
            if(!Snapshot(source,root.Name,ref count,cancel).Nodes.SequenceEqual(root.Nodes))
                throw new IOException("Archive source changed: "+root.Name);
        }
    }
    public static string ArchiveFile(string parent,CommanderEntry entry)
    {
        if(entry.IsFolder)throw new IOException("Choose one archive file.");
        return SelectedPath(SafeDirectory(parent),entry);
    }
    public static CommanderCopyPlan Prepare(string source,string destination,IReadOnlyList<CommanderEntry> selection,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        source=SafeDirectory(source);destination=SafeDirectory(destination);
        string sourceIdentity=CanonicalDirectory(source),targetIdentity=CanonicalDirectory(destination);
        if(Names.Equals(sourceIdentity,targetIdentity)||selection.Count==0||selection.Count>256)throw new IOException("Choose different source and target folders and a selection.");
        var existing=ExistingNames(destination,cancel);
        var seen=new HashSet<string>(Names);
        var roots=new List<CommanderCopyRoot>();
        int count=0;
        foreach(var entry in selection)
        {
            cancel.ThrowIfCancellationRequested();
            string path=SelectedPath(source,entry);
            if(!seen.Add(entry.Name)||existing.Contains(entry.Name)||AttributesIfPresent(Path.Combine(destination,entry.Name))!=null)
                throw new IOException("Target already exists: "+entry.Name);
            if(entry.IsFolder&&Within(targetIdentity,CanonicalDirectory(path)))throw new IOException("Cannot copy a folder into itself.");
            roots.Add(Snapshot(source,entry.Name,ref count,cancel));
        }
        return new(source,destination,roots);
    }
    public static void ValidateSource(CommanderCopyPlan plan,CancellationToken cancel)
    {
        string source=SafeDirectory(plan.Source),destination=SafeDirectory(plan.Destination);
        string sourceIdentity=CanonicalDirectory(source),targetIdentity=CanonicalDirectory(destination);
        if(Names.Equals(sourceIdentity,targetIdentity)||plan.Roots.Count==0||plan.Roots.Count>256)throw new IOException("Invalid transfer plan.");
        var names=new HashSet<string>(Names);
        int count=0;
        foreach(var root in plan.Roots)
        {
            if(!ValidName(root.Name)||!names.Add(root.Name))throw new IOException("Invalid transfer target.");
            string rootPath=Path.Combine(source,root.Name);
            if(Stat(rootPath).Folder&&Within(targetIdentity,CanonicalDirectory(rootPath)))throw new IOException("Cannot copy a folder into itself.");
            var fresh=Snapshot(plan.Source,root.Name,ref count,cancel);
            if(!fresh.Nodes.SequenceEqual(root.Nodes))throw new IOException("Source changed: "+root.Name);
        }
    }
    internal static void ExclusiveDirectory(string path)
    {
        if(OperatingSystem.IsWindows())
        {
            if(!CreateDirectoryW(path,IntPtr.Zero))
                throw new IOException("Cannot create directory: "+path,new Win32Exception(Marshal.GetLastWin32Error()));
        }
        else
        {
            // Non-Windows is only for the platform-neutral regression project.
            if(AttributesIfPresent(path)!=null)throw new IOException("Target already exists: "+path);
            Directory.CreateDirectory(path);
        }
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateDirectoryW(string path,IntPtr securityAttributes);
    public static void CreateFolder(string folder,string name,CancellationToken cancel)
    {
        folder=SafeDirectory(folder);RequireAbsent(folder,name,cancel);
        cancel.ThrowIfCancellationRequested();
        ExclusiveDirectory(Path.Combine(folder,name));
    }
    public static void Rename(string folder,CommanderEntry entry,string name,CancellationToken cancel)
    {
        folder=SafeDirectory(folder);string old=SelectedPath(folder,entry);
        if(string.Equals(name,entry.Name,StringComparison.Ordinal))return;
        RequireAbsent(folder,name,cancel);
        cancel.ThrowIfCancellationRequested();
        string target=Path.Combine(folder,name);
        if(entry.IsFolder)Directory.Move(old,target);else File.Move(old,target,false);
    }
    private static byte[] Hash(string path,CancellationToken cancel)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,128*1024,FileOptions.SequentialScan);
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer=new byte[128*1024];
        int n;
        while((n=stream.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();hash.AppendData(buffer,0,n);}
        cancel.ThrowIfCancellationRequested();
        return hash.GetHashAndReset();
    }
    private static void VerifyFile(string source,string target,CommanderCopyNode node,CancellationToken cancel)
    {
        SafeDirectory(Path.GetDirectoryName(source)!);SafeDirectory(Path.GetDirectoryName(target)!);
        var src=Stat(source);
        if(src.Folder||src.Bytes!=node.Bytes||src.Modified!=node.ModifiedUtc)
            throw new IOException("Source changed: "+source);
        var dst=Stat(target);
        if(dst.Folder||dst.Bytes!=node.Bytes||!Hash(source,cancel).SequenceEqual(Hash(target,cancel)))
            throw new IOException("Copy verification failed: "+target);
    }
    // Called again before any later move of originals; compares both manifests and bytes.
    public static void VerifyPublished(CommanderCopyPlan plan,CancellationToken cancel)
    {
        ValidateSource(plan,cancel);
        SafeDirectory(plan.Destination);
        int count=0;
        foreach(var root in plan.Roots)
        {
            var fresh=Snapshot(plan.Destination,root.Name,ref count,cancel);
            if(!fresh.Nodes.Select(n=>(n.Relative,n.Folder,n.Bytes)).SequenceEqual(root.Nodes.Select(n=>(n.Relative,n.Folder,n.Bytes))))
                throw new IOException("Target changed: "+root.Name);
            foreach(var node in root.Nodes.Where(n=>!n.Folder))
                VerifyFile(Path.Combine(plan.Source,node.Relative),Path.Combine(plan.Destination,node.Relative),node,cancel);
        }
        ValidateSource(plan,cancel);
    }
    // Do not request permanent deletion on a provider without a local fixed-volume recycle path.
    private static string RecycleDirectory(string source)
    {
        source=SafeDirectory(source);
        if(OperatingSystem.IsWindows()&&new DriveInfo(Path.GetPathRoot(source)!).DriveType!=DriveType.Fixed)
            throw new IOException("Recycle operations require a local fixed drive; use Copy on this source.");
        return CanonicalDirectory(source);
    }
    public static CommanderRemovalPlan PrepareRemoval(string source,IReadOnlyList<CommanderEntry> selection,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        source=SafeDirectory(source);
        string identity=RecycleDirectory(source);
        if(selection.Count==0||selection.Count>256)throw new IOException("Select up to 256 regular entries.");
        var names=new HashSet<string>(Names);
        var roots=new List<CommanderCopyRoot>();int count=0;
        foreach(var entry in selection)
        {
            cancel.ThrowIfCancellationRequested();
            SelectedPath(source,entry);
            if(!names.Add(entry.Name))throw new IOException("Duplicate selection.");
            roots.Add(Snapshot(source,entry.Name,ref count,cancel));
        }
        return new(source,identity,roots);
    }
    public static void ValidateRemovalRoot(CommanderRemovalPlan plan,CommanderCopyRoot root,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if(!Names.Equals(RecycleDirectory(plan.Source),plan.Identity)||!ValidName(root.Name)||
            !plan.Roots.Any(r=>ReferenceEquals(r,root)))throw new IOException("Removal selection or location changed.");
        int count=0;
        var current=Snapshot(plan.Source,root.Name,ref count,cancel);
        if(!current.Nodes.SequenceEqual(root.Nodes))throw new IOException("Source changed: "+root.Name);
    }
    public static void ValidateRemoval(CommanderRemovalPlan plan,CancellationToken cancel)
    {
        if(plan.Roots.Count==0||plan.Roots.Count>256||plan.Roots.Select(r=>r.Name).Distinct(Names).Count()!=plan.Roots.Count)
            throw new IOException("Invalid removal plan.");
        foreach(var root in plan.Roots)ValidateRemovalRoot(plan,root,cancel);
    }
    public static CommanderRemovalOutcome CompleteMove(CommanderCopyPlan plan,CommanderRemovalPlan original,CancellationToken cancel,
        Func<CommanderRemovalPlan,CommanderCopyPlan,CancellationToken,CommanderRemovalOutcome> recycle)
    {
        if(!Names.Equals(plan.Source,original.Source)||plan.Roots.Count!=original.Roots.Count||
            !plan.Roots.Zip(original.Roots).All(pair=>Names.Equals(pair.First.Name,pair.Second.Name)&&pair.First.Nodes.SequenceEqual(pair.Second.Nodes)))
            throw new IOException("Move selection changed before copying.");
        // No callback that removes originals is reachable until every target copy
        // has been published and its manifest and regular-file hashes verified.
        VerifyPublished(plan,cancel);
        ValidateRemoval(original,cancel);
        cancel.ThrowIfCancellationRequested();
        return recycle(original,plan,cancel);
    }
    public static bool RecycleAllowed(uint flags,bool exactSelection,bool cancelled)
        =>(flags&0x80)!=0&&exactSelection&&!cancelled;
    public static int Copy(CommanderCopyPlan plan,CancellationToken cancel,Action<int,int>? progress=null)
    {
        ValidateSource(plan,cancel);
        string destination=SafeDirectory(plan.Destination);
        foreach(var root in plan.Roots)RequireAbsent(destination,root.Name,cancel);
        string stage=Path.Combine(destination,".nebula-copy-"+Guid.NewGuid().ToString("N"));
        var owned=new List<(string Path,bool Folder)>();
        int published=0,done=0,total=plan.Roots.Sum(r=>r.Nodes.Count);
        try
        {
            cancel.ThrowIfCancellationRequested();
            ExclusiveDirectory(stage);owned.Add((stage,true));
            foreach(var root in plan.Roots)
            {
                foreach(var node in root.Nodes)
                {
                    cancel.ThrowIfCancellationRequested();
                    string source=Path.Combine(plan.Source,node.Relative),target=Path.Combine(stage,node.Relative);
                    SafeDirectory(Path.GetDirectoryName(source)!);SafeDirectory(Path.GetDirectoryName(target)!);
                    if(Node(plan.Source,source)!=node)throw new IOException("Source changed: "+source);
                    if(node.Folder){ExclusiveDirectory(target);owned.Add((target,true));}
                    else
                    {
                        // OS file copy, no overwrite. A failed copy can leave a partial file in our stage.
                        owned.Add((target,false));
                        File.Copy(source,target,false);
                        VerifyFile(source,target,node,cancel);
                    }
                    progress?.Invoke(++done,total);
                }
                foreach(var node in root.Nodes.Where(n=>n.Folder).Reverse())
                    Directory.SetLastWriteTimeUtc(Path.Combine(stage,node.Relative),node.ModifiedUtc);
            }
            ValidateSource(plan,cancel);
            foreach(var root in plan.Roots)RequireAbsent(destination,root.Name,cancel);
            foreach(var root in plan.Roots)
            {
                cancel.ThrowIfCancellationRequested();
                RequireAbsent(destination,root.Name,cancel);
                string from=Path.Combine(stage,root.Name),to=Path.Combine(destination,root.Name);
                if(root.Nodes[0].Folder)Directory.Move(from,to);else File.Move(from,to,false);
                published++;
            }
            Directory.Delete(stage,false);
            return published;
        }
        catch(Exception ex)
        {
            // Only stage paths created by this invocation, in reverse order. Never delete
            // published outputs, pre-existing destinations, or anything in the source.
            foreach(var item in owned.AsEnumerable().Reverse())
            {
                try
                {
                    if(AttributesIfPresent(item.Path) is not {} a)continue;
                    SafeDirectory(Path.GetDirectoryName(item.Path)!);
                    if((a&FileAttributes.ReparsePoint)!=0)continue;
                    if(item.Folder)Directory.Delete(item.Path,false);
                    else{var writable=a&~FileAttributes.ReadOnly;File.SetAttributes(item.Path,writable==0?FileAttributes.Normal:writable);File.Delete(item.Path);}
                }
                catch(Exception){}
            }
            string? leftover=owned.Count>0&&Directory.Exists(stage)?stage:null;
            throw new CommanderCopyException(ex.Message,published,leftover,ex);
        }
    }
}
