using System.Security.Cryptography;
using System.Text;

namespace Nebula.Windows;

// User-selected covers live separately from the original media and playlists.
// A 320 px PNG is saved under a deterministic track-path hash; no metadata
// or other user data is touched. Read/write only the application-owned folder.
internal static class MusicManualCoverStore
{
    internal const int MaxStoredBytes=1024*1024;
    internal const long MaxTotalBytes=128L*1024*1024;
    internal const int MaxItems=2048;
    private static readonly HashSet<string> ImageExtensions=new(StringComparer.OrdinalIgnoreCase){".jpg",".jpeg",".png"};

    internal static string Key(string song)
        =>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(song).ToUpperInvariant()))).ToLowerInvariant();

    private static bool DirectorySafe(string path)
    {
        if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\",StringComparison.Ordinal))return false;
        for(string? current=path;current!=null;current=Path.GetDirectoryName(current))
            if(!Directory.Exists(current)||(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }

    private static string? Target(string root,string song,bool create)
    {
        if(!MusicArtworkPath.SafeLocalSong(song)||!Path.IsPathFullyQualified(root))return null;
        root=Path.GetFullPath(root);
        if(!Directory.Exists(root)&&create)
        {
            string? parent=Path.GetDirectoryName(root);
            while(parent!=null&&!Directory.Exists(parent))
            {
                if(File.Exists(parent))return null;
                parent=Path.GetDirectoryName(parent);
            }
            if(parent==null||!DirectorySafe(parent))return null;
            Directory.CreateDirectory(root);
        }
        if(!DirectorySafe(root))return null;
        return Path.Combine(root,Key(song)+".png");
    }

    private static bool ValidImage(string path,long cap)
    {
        if(!File.Exists(path)||!MusicArtworkPath.SafeLocalSong(path)||!ImageExtensions.Contains(Path.GetExtension(path)))return false;
        var info=new FileInfo(path);
        return info.Length>0&&info.Length<=cap&&(info.Attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))==0;
    }

    internal static string? Find(string root,string song)
    {
        try
        {
            var path=Target(root,song,false);
            return path!=null&&ValidImage(path,MaxStoredBytes)?path:null;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return null;}
    }

    internal static bool IsSelectable(string path)
    {
        try{return ValidImage(path,MusicArtworkPath.MaxCoverBytes);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }

    internal static string[] FolderImages(string song)
    {
        if(!MusicArtworkPath.SafeLocalSong(song))return [];
        try
        {
            var directory=Path.GetDirectoryName(song);
            if(directory==null)return [];
            return Directory.EnumerateFiles(directory).Take(8192)
                .Where(path=>ImageExtensions.Contains(Path.GetExtension(path))&&IsSelectable(path)).Take(128)
                .OrderBy(path=>Path.GetFileName(path),StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return [];}
    }

    private static bool OwnName(string path)
    {
        var name=Path.GetFileNameWithoutExtension(path);
        return Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase)&&name.Length==64&&name.All(Uri.IsHexDigit);
    }

    internal static bool Save(string root,string song,byte[] png,CancellationToken cancel)
    {
        if(png.Length==0||png.Length>MaxStoredBytes||
            !png.AsSpan().StartsWith(new byte[]{0x89,0x50,0x4e,0x47,0x0d,0x0a,0x1a,0x0a}))return false;
        string? temp=null;
        try
        {
            cancel.ThrowIfCancellationRequested();
            var target=Target(root,song,true);if(target==null)return false;
            if(File.Exists(target)&&!ValidImage(target,MaxStoredBytes))return false;
            long total=0;int count=0;
            foreach(string path in Directory.EnumerateFiles(Path.GetDirectoryName(target)!,"*.png"))
            {
                if(!OwnName(path)||Path.GetFullPath(path).Equals(target,StringComparison.OrdinalIgnoreCase))continue;
                if(++count>=MaxItems)return false;
                var info=new FileInfo(path);
                if((info.Attributes&FileAttributes.ReparsePoint)!=0)return false;
                if(info.Length>MaxTotalBytes-total)return false;
                total+=info.Length;
            }
            if(png.Length>MaxTotalBytes-total)return false;
            temp=Path.Combine(Path.GetDirectoryName(target)!,Guid.NewGuid().ToString("N")+".cover-part");
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {output.Write(png);output.Flush(true);}
            cancel.ThrowIfCancellationRequested();
            File.Move(temp,target,true);temp=null;
            return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or OperationCanceledException){return false;}
        finally{if(temp!=null)try{File.Delete(temp);}catch(Exception){}}
    }

    internal static bool Clear(string root,string song)
    {
        try
        {
            var path=Target(root,song,false);
            if(path==null||!File.Exists(path))return true;
            if(!ValidImage(path,MaxStoredBytes))return false;
            File.Delete(path);return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
}
