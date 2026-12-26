using System.Globalization;
using System.Text.Json;

namespace Nebula.Windows;

public enum CommanderSort { Name, Size, Date, Type }
public sealed record CommanderEntry(string FullPath,string Name,bool IsFolder,bool IsLink,long Bytes,DateTime ModifiedUtc,bool IsParent=false)
{
    public bool CanOpenFolder=>IsFolder&&!IsLink;
    public string Glyph=>IsParent?"\uE72B":IsLink?"\uE71B":IsFolder?"\uE8B7":"\uE8A5";
    public string Details=>IsParent?"":string.Join(" · ",new[]{IsFolder||IsLink?"":Bytes.ToString("N0",CultureInfo.CurrentCulture)+" B",ModifiedUtc==DateTime.MinValue?"":ModifiedUtc.ToLocalTime().ToString("g",CultureInfo.CurrentCulture)}.Where(s=>s.Length>0));
}
public sealed record CommanderListing(List<CommanderEntry> Entries,bool Limited,int Skipped);
public sealed record CommanderLocations(string Left,string Right);
public static class CommanderLibrary
{
    public const int Limit=10000;
    public const int OperationSelectionLimit=256;
    public static bool BulkSelectable(CommanderEntry entry)=>!entry.IsParent&&!entry.IsLink;
    public static string Absolute(string path)
    {
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path))throw new ArgumentException("Absolute path required.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
    public static string? Parent(string path)=>Directory.GetParent(Absolute(path))?.FullName;
    public static CommanderListing List(string path,CancellationToken cancel,int limit=Limit)
    {
        if(limit<1||limit>Limit)throw new ArgumentOutOfRangeException(nameof(limit));
        cancel.ThrowIfCancellationRequested();
        var directory=new DirectoryInfo(Absolute(path));
        var attrs=directory.Attributes;
        if(!directory.Exists||(attrs&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Folder unavailable or a filesystem link.");
        var result=new List<CommanderEntry>();
        int skipped=0;bool limited=false;
        var options=new EnumerationOptions{AttributesToSkip=0,IgnoreInaccessible=false,RecurseSubdirectories=false,ReturnSpecialDirectories=false};
        foreach(var entry in directory.EnumerateFileSystemInfos("*",options))
        {
            cancel.ThrowIfCancellationRequested();
            if(result.Count+skipped>=limit){limited=true;break;}
            try
            {
                // Enumeration caches attributes and timestamps. Refresh them so a
                // selection is compared to current metadata rather than stale listing data.
                entry.Refresh();
                var a=entry.Attributes;
                if(a==(FileAttributes)(-1)){skipped++;continue;}
                bool link=(a&FileAttributes.ReparsePoint)!=0;
                bool folder=!link&&(a&FileAttributes.Directory)!=0;
                long bytes=!link&&!folder&&entry is FileInfo file?file.Length:0;
                result.Add(new(entry.FullName,entry.Name,folder,link,bytes,entry.LastWriteTimeUtc));
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){skipped++;}
        }
        cancel.ThrowIfCancellationRequested();
        return new(result,limited,skipped);
    }
    public static List<CommanderEntry> View(CommanderListing data,string folder,string? query,CommanderSort sort,bool descending,bool foldersFirst=true)
    {
        var items=data.Entries.Where(e=>string.IsNullOrWhiteSpace(query)||e.Name.Contains(query.Trim(),StringComparison.OrdinalIgnoreCase));
        var grouped=items.OrderBy(e=>foldersFirst&&!e.IsFolder?1:0);
        IOrderedEnumerable<CommanderEntry> ordered=sort switch
        {
            CommanderSort.Size=>descending?grouped.ThenByDescending(e=>e.Bytes):grouped.ThenBy(e=>e.Bytes),
            CommanderSort.Date=>descending?grouped.ThenByDescending(e=>e.ModifiedUtc):grouped.ThenBy(e=>e.ModifiedUtc),
            CommanderSort.Type=>descending?grouped.ThenByDescending(e=>Path.GetExtension(e.Name),StringComparer.OrdinalIgnoreCase):grouped.ThenBy(e=>Path.GetExtension(e.Name),StringComparer.OrdinalIgnoreCase),
            _=>descending?grouped.ThenByDescending(e=>e.Name,StringComparer.OrdinalIgnoreCase):grouped.ThenBy(e=>e.Name,StringComparer.OrdinalIgnoreCase)
        };
        var result=ordered.ThenBy(e=>e.Name,StringComparer.OrdinalIgnoreCase).ThenBy(e=>e.Name,StringComparer.Ordinal).ToList();
        if(Parent(folder) is {} parent)result.Insert(0,new(parent,"..",true,false,0,DateTime.MinValue,true));
        return result;
    }
    public static bool CanOpenFile(CommanderEntry entry)
    {
        if(entry.IsFolder||entry.IsLink||entry.IsParent)return false;
        try
        {
            var a=File.GetAttributes(Absolute(entry.FullPath));
            return (a&(FileAttributes.Directory|FileAttributes.ReparsePoint))==0;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return false;}
    }
    public static CommanderLocations Read(string path,string fallback)
    {
        if(!File.Exists(path))return new(Absolute(fallback),Absolute(fallback));
        var state=BoundedPreferences.Read<CommanderLocations>(path,256*1024);
        return new(Absolute(state.Left),Absolute(state.Right));
    }
    public static void Save(string path,CommanderLocations state)
    {
        state=new(Absolute(state.Left),Absolute(state.Right));
        var parent=Path.GetDirectoryName(path)??throw new ArgumentException("Settings path required.");
        Directory.CreateDirectory(parent);
        string temporary=Path.Combine(parent,Guid.NewGuid().ToString("N")+".tmp");
        try{File.WriteAllText(temporary,JsonSerializer.Serialize(state));File.Move(temporary,path,true);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
}
