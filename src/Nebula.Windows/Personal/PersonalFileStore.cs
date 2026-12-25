namespace Nebula.Windows.Personal;

internal enum PersonalCategory { Images,Videos,Files }
internal sealed record PersonalItem(PersonalCategory Category,string Name,long Bytes,DateTime LastWriteUtc);

// Local app-owned files only. No shell thumbnails, recent-items calls,
// container rewrites, imported-file execution, or global OS changes.
internal sealed class PersonalFileStore
{
    private readonly string _root;
    private readonly PersonalSession _session;
    internal const int MaxVisibleItems=10000;
    internal PersonalFileStore(string root,PersonalSession session)
    {_root=Path.GetFullPath(root);_session=session;}
    internal static string DefaultRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NEBULA","PersonalWindows");

    internal static void CheckDirectory(string path)
    {
        var attributes=File.GetAttributes(path);
        if((attributes&FileAttributes.Directory)==0||(attributes&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Unsupported Personal directory.");
    }

    internal static void EnsureDirectory(string path,bool hidden=false)
    {
        Directory.CreateDirectory(path);CheckDirectory(path);
        if(OperatingSystem.IsWindows())
        {
            var flags=File.GetAttributes(path)|FileAttributes.NotContentIndexed;
            if(hidden)flags|=FileAttributes.Hidden;
            File.SetAttributes(path,flags);
        }
    }

    internal static bool SafeName(string? name)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Length>200||name is "." or ".."||name.EndsWith(' ')||name.EndsWith('.')||
            name.Any(c=>char.IsControl(c)||"<>:\"/\\|?*".Contains(c)))return false;
        var stem=name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$")&&
            !(stem.Length==4&&(stem.StartsWith("COM")||stem.StartsWith("LPT"))&&(stem[3] is >= '1' and <= '9' or '¹' or '²' or '³'));
    }

    private string Folder(PersonalCategory category)
    {
        if(!Enum.IsDefined(category))throw new ArgumentOutOfRangeException(nameof(category));
        CheckDirectory(_root);
        var files=Path.Combine(_root,"files");EnsureDirectory(files,true);
        var folder=Path.Combine(files,category.ToString());EnsureDirectory(folder);
        return folder;
    }

    private string ItemPath(PersonalCategory category,string name)
    {
        if(!SafeName(name))throw new InvalidDataException("Invalid personal filename.");
        return Path.Combine(Folder(category),name);
    }

    private static FileInfo InspectFile(string path)
    {
        var info=new FileInfo(path);
        if(!info.Exists||(info.Attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
            throw new InvalidDataException("Unsupported personal file.");
        return info;
    }

    internal List<PersonalItem> List(PersonalCategory category)
    {
        long lease=_session.Lease();
        var result=new List<PersonalItem>();
        foreach(var path in Directory.EnumerateFiles(Folder(category)))
        {
            if(!_session.Current(lease))throw new OperationCanceledException();
            var name=Path.GetFileName(path);
            if(!SafeName(name)||name.EndsWith(".personal-part",StringComparison.OrdinalIgnoreCase))continue;
            var info=new FileInfo(path);
            if(!info.Exists||(info.Attributes&FileAttributes.ReparsePoint)!=0)continue;
            if(result.Count>=MaxVisibleItems)throw new InvalidDataException("Personal list limit.");
            result.Add(new(category,name,info.Length,info.LastWriteTimeUtc));
        }
        return result.OrderBy(i=>i.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Only the internal viewer may use this path; the UI has to lock and
    // release all active streams/players when its session leaves the area.
    internal string OpenInternal(PersonalItem item)
    {
        long lease=_session.Lease();
        string path=ItemPath(item.Category,item.Name);
        var info=InspectFile(path);
        if(info.Length!=item.Bytes||info.LastWriteTimeUtc!=item.LastWriteUtc||!_session.Current(lease))
            throw new InvalidDataException("Personal file changed or locked.");
        return path;
    }

    internal async Task<PersonalItem> ImportAsync(PersonalCategory category,string source,CancellationToken cancel)
    {
        long lease=_session.Lease();
        string full=Path.GetFullPath(source);
        if(InsideRoot(full))throw new InvalidDataException("Cannot import from Personal storage.");
        string name=Path.GetFileName(full);
        if(!SafeName(name)||name.EndsWith(".personal-part",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid filename.");
        string target=ItemPath(category,name);
        await TransferAsync(full,target,lease,cancel).ConfigureAwait(false);
        var info=InspectFile(target);
        return new(category,name,info.Length,info.LastWriteTimeUtc);
    }

    internal async Task ExportAsync(PersonalItem item,string destination,CancellationToken cancel)
    {
        long lease=_session.Lease();string source=OpenInternal(item),target=Path.GetFullPath(destination);
        if(InsideRoot(target)||!SafeName(Path.GetFileName(target)))throw new InvalidDataException("Invalid export location.");
        CheckDirectory(Path.GetDirectoryName(target)!);
        await TransferAsync(source,target,lease,cancel).ConfigureAwait(false);
    }

    internal PersonalItem Rename(PersonalItem item,string newName)
    {
        long lease=_session.Lease();string source=OpenInternal(item),target=ItemPath(item.Category,newName);
        if(newName.EndsWith(".personal-part",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid filename.");
        _session.Commit(lease,()=>File.Move(source,target,false));
        var info=InspectFile(target);return new(item.Category,newName,info.Length,info.LastWriteTimeUtc);
    }

    // The calling UI must explicitly confirm permanent deletion of the
    // selected item; never send it to the external Windows Recycle Bin.
    internal void DeleteConfirmed(PersonalItem item)
    {
        long lease=_session.Lease();string path=OpenInternal(item);
        _session.Commit(lease,()=>File.Delete(path));
    }

    private bool InsideRoot(string path)
    {
        var relative=Path.GetRelativePath(_root,path);
        return relative=="."||!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal);
    }

    private async Task TransferAsync(string source,string target,long lease,CancellationToken cancel)
    {
        var before=InspectFile(source);long length=before.Length;var modified=before.LastWriteTimeUtc;
        if(File.Exists(target)||Directory.Exists(target))throw new IOException("Personal filename already exists.");
        var temp=Path.Combine(Path.GetDirectoryName(target)!,"."+Guid.NewGuid().ToString("N")+".personal-part");
        try
        {
            await using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,128*1024,FileOptions.Asynchronous|FileOptions.SequentialScan))
            await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,128*1024,FileOptions.Asynchronous))
            {
                byte[] buffer=new byte[128*1024];long copied=0;
                while(true)
                {
                    cancel.ThrowIfCancellationRequested();
                    if(!_session.Current(lease))throw new OperationCanceledException("Personal area locked.");
                    int n=await input.ReadAsync(buffer.AsMemory(),cancel).ConfigureAwait(false);
                    if(n==0)break;
                    if(copied+n>length)throw new IOException("Source changed during copy.");
                    await output.WriteAsync(buffer.AsMemory(0,n),cancel).ConfigureAwait(false);
                    copied+=n;
                }
                if(copied!=length||InspectFile(source).LastWriteTimeUtc!=modified)throw new IOException("Source changed during copy.");
                await output.FlushAsync(cancel).ConfigureAwait(false);
                output.Flush(true);
            }
            cancel.ThrowIfCancellationRequested();
            _session.Commit(lease,()=>{cancel.ThrowIfCancellationRequested();File.Move(temp,target,false);});
        }
        finally{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
