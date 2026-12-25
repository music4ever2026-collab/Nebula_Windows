using System.Text.Json;

namespace Nebula.Windows;

internal sealed record MusicPlaylistImportPlan(List<MusicList> Lists,int Matched,int Missing,int Skipped,int Replaced);

internal static class MusicPlaylistImport
{
    private static string Text(JsonElement item,string key,int max)
    {
        if(item.ValueKind!=JsonValueKind.Object||!item.TryGetProperty(key,out var value)||value.ValueKind!=JsonValueKind.String)return "";
        string text=value.GetString()??"";
        if(text.Length>max||text.Any(char.IsControl))throw new InvalidDataException("Playlist field limit.");
        return text;
    }
    private static string? Key(string relative,string fileName)
    {
        if(string.IsNullOrWhiteSpace(fileName)||fileName is "." or ".."||fileName.Contains('/')||fileName.Contains('\\')||
            fileName.Contains(':')||fileName.Any(char.IsControl))return null;
        if(relative.Contains(':')||relative.Any(char.IsControl))return null;
        var parts=relative.Replace('\\','/').Trim('/').Split('/',StringSplitOptions.RemoveEmptyEntries);
        if(parts.Any(p=>p is "." or ".."||p.Contains(':')))return null;
        return string.Join("/",parts.Append(fileName));
    }
    public static MusicPlaylistImportPlan Parse(string json,MusicLibrary library)
    {
        if(json.Length==0||json.Length>MusicLibrary.MaxImportBytes||!MusicLibrary.Valid(library))throw new InvalidDataException("Invalid playlist import.");
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=12});
        var root=doc.RootElement;
        if(Text(root,"format",40)!="nebula-playlists"||!root.TryGetProperty("version",out var version)||version.ValueKind!=JsonValueKind.Number||!version.TryGetInt32(out int v)||v!=1||
            !root.TryGetProperty("playlists",out var rows)||rows.ValueKind!=JsonValueKind.Array||rows.GetArrayLength()>MusicLibrary.MaxLists)
            throw new InvalidDataException("Unsupported playlist backup.");
        var byPath=library.Songs.Select(song=>(Key:Key(song.RelativePath,Path.GetFileName(song.File)),Song:song)).Where(x=>x.Key!=null)
            .GroupBy(x=>x.Key!,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.Select(x=>x.Song).ToArray(),StringComparer.OrdinalIgnoreCase);
        var byName=library.Songs.GroupBy(song=>Path.GetFileName(song.File),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
        var lists=library.Lists.ToList();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int matched=0,missing=0,skipped=0,replaced=0,references=0;
        foreach(var row in rows.EnumerateArray())
        {
            string name=Text(row,"name",100).Trim();
            if(name.Length==0||!names.Add(name)||!row.TryGetProperty("tracks",out var tracks)||tracks.ValueKind!=JsonValueKind.Array||
                tracks.GetArrayLength()>MusicLibrary.MaxTracks||tracks.GetArrayLength()>MusicLibrary.MaxPlaylistReferences-references)
                throw new InvalidDataException("Playlist count or name limit.");
            references+=tracks.GetArrayLength();
            var files=new List<string>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var entry in tracks.EnumerateArray())
            {
                string file=Text(entry,"fileName",260),relative=Text(entry,"relativePath",4096);
                string? key=Key(relative,file);
                Song? local=null;
                if(key!=null)
                {
                    if(byPath.TryGetValue(key,out var exact)){if(exact.Length==1)local=exact[0];}
                    else if(byName.TryGetValue(file,out var candidates)&&candidates.Length==1)local=candidates[0];
                }
                if(local==null){missing++;continue;}
                if(seen.Add(local.File)){files.Add(local.File);matched++;}
            }
            if(tracks.GetArrayLength()>0&&files.Count==0){skipped++;continue;}
            int index=lists.FindIndex(l=>l.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
            if(index>=0){lists[index]=new(name,files);replaced++;}
            else lists.Add(new(name,files));
        }
        if(!MusicLibrary.Valid(library with{Lists=lists}))throw new InvalidDataException("Imported playlist limit.");
        return new(lists,matched,missing,skipped,replaced);
    }
}

internal static class MusicArtworkPath
{
    internal const int MaxCoverBytes=8*1024*1024;
    private static readonly string[] Names=["cover.jpg","cover.png","cover.jpeg","folder.jpg","folder.png","folder.jpeg","album.jpg","album.png","front.jpg","front.png"];
    internal static bool SafeLocalSong(string song)
    {
        if(!Path.IsPathFullyQualified(song)||song.StartsWith(@"\\",StringComparison.Ordinal)||!File.Exists(song))return false;
        try
        {
            if((File.GetAttributes(song)&FileAttributes.ReparsePoint)!=0)return false;
            for(string? current=Path.GetDirectoryName(song);current!=null;current=Path.GetDirectoryName(current))
                if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
    internal static string? FolderCover(string song)
    {
        if(!SafeLocalSong(song))return null;
        try
        {
            var dir=Path.GetDirectoryName(song);
            if(dir==null)return null;
            foreach(string name in Names)
            {
                var path=Path.Combine(dir,name);var info=new FileInfo(path);
                if(info.Exists&&info.Length is >0 and <=MaxCoverBytes&&(info.Attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))==0)return path;
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
        return null;
    }
}
