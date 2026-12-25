using System.Text.Json;

namespace Nebula.Windows;

internal record Song(string File, string Title, string Artist, string Album, string RelativePath, long Seconds)
{
    internal string Folder => Path.GetDirectoryName(File) ?? "";
    public override string ToString()
    {
        var length = TimeSpan.FromSeconds(Seconds);
        var time = Seconds > 0 ? $" · {(int)length.TotalMinutes}:{length.Seconds:00}" : "";
        return string.Join(" · ", new[] { Title, Artist, Album }.Where(s => s.Length > 0)) + time;
    }
}

internal record MusicList(string Name, List<string> Files);
internal record MusicLibrary(List<string> Roots, List<Song> Songs, List<string> Favorites, List<MusicList> Lists)
{
    internal const int MaxTracks=20000,MaxLists=200,MaxRoots=64,MaxPlaylistReferences=50000,MaxScanEntries=250000;
    internal const int MaxIndexBytes=32*1024*1024,MaxImportBytes=8*1024*1024;
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".flac", ".m4a", ".aac", ".wma", ".wav", ".ogg", ".opus", ".alac" };

    internal static IEnumerable<(string File, string Relative)> Files(IEnumerable<string> roots,CancellationToken cancel=default)
    {
        int visited=0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth=32,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Hidden
        };
        foreach (var root in roots.Take(MaxRoots))
        {
            cancel.ThrowIfCancellationRequested();
            if (!Path.IsPathFullyQualified(root)||!Directory.Exists(root)) continue;
            if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)continue;
            foreach (var path in Directory.EnumerateFiles(root, "*", options))
            {
                cancel.ThrowIfCancellationRequested();
                if(++visited>MaxScanEntries)throw new InvalidDataException("Music scan entry limit.");
                if (!Extensions.Contains(Path.GetExtension(path)) || !seen.Add(path)) continue;
                var directory = Path.GetDirectoryName(path)!;
                var relative = Path.GetRelativePath(root, directory).Replace('\\', '/');
                yield return (path, relative == "." ? "" : relative + "/");
            }
        }
    }

    internal static string CleanTag(string? text,int max=300)=>new string((text??"").Where(ch=>!char.IsControl(ch)).Take(max).ToArray()).Trim();
    internal static bool ValidTrack(Song song)=>song!=null&&!string.IsNullOrWhiteSpace(song.File)&&Path.IsPathFullyQualified(song.File)&&
        song.File.Length<=4096&&Extensions.Contains(Path.GetExtension(song.File))&&
        !string.IsNullOrWhiteSpace(song.Title)&&song.Title.Length<=300&&song.Artist!=null&&song.Artist.Length<=300&&song.Album!=null&&song.Album.Length<=300&&
        song.RelativePath!=null&&song.RelativePath.Length<=4096&&song.Seconds is >=0 and <=31536000;
    internal static bool Valid(MusicLibrary library)
    {
        if(library.Songs==null||library.Roots==null||library.Lists==null||library.Favorites==null||
            library.Songs.Count>MaxTracks||library.Roots.Count>MaxRoots||library.Lists.Count>MaxLists||
            library.Favorites.Count>MaxTracks||library.Songs.Any(s=>!ValidTrack(s))||
            library.Songs.Select(s=>s.File).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=library.Songs.Count||
            library.Roots.Any(r=>string.IsNullOrWhiteSpace(r)||r.Length>4096||!Path.IsPathFullyQualified(r))||
            library.Favorites.Any(f=>string.IsNullOrWhiteSpace(f)||f.Length>4096||!Path.IsPathFullyQualified(f)))return false;
        int refs=0;
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var list in library.Lists)
        {
            if(list==null||string.IsNullOrWhiteSpace(list.Name)||list.Name.Length>100||!names.Add(list.Name)||list.Files==null||
                list.Files.Count>MaxTracks||list.Files.Any(f=>string.IsNullOrWhiteSpace(f)||f.Length>4096||!Path.IsPathFullyQualified(f))||
                list.Files.Count>MaxPlaylistReferences-refs)return false;
            refs+=list.Files.Count;
        }
        return true;
    }
    internal List<Song> Filter(string query, int mode, string? group, MusicList? playlist)
    {
        IEnumerable<Song> result = Songs;
        if (playlist != null)
        {
            var byFile = Songs.ToDictionary(t => t.File, StringComparer.OrdinalIgnoreCase);
            result = playlist.Files.Where(byFile.ContainsKey).Select(id => byFile[id]);
        }
        else if (mode == 4)
        {
            var favorites = Favorites.ToHashSet(StringComparer.OrdinalIgnoreCase);
            result = Songs.Where(t => favorites.Contains(t.File));
        }
        if (group != null) result = result.Where(t => Group(t, mode) == group);
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return result.Where(t => terms.All(term =>
            t.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            t.Artist.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            t.Album.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            t.File.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    internal static string Group(Song song, int mode) => mode switch
    {
        1 => song.Artist, 2 => song.Album, 3 => song.Folder, _ => ""
    };

    internal string Export()
    {
        var byFile = Songs.ToDictionary(t => t.File, StringComparer.OrdinalIgnoreCase);
        return JsonSerializer.Serialize(new
        {
            format = "nebula-playlists", version = 1, createdAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            playlists = Lists.Select(list => new
            {
                name = list.Name,
                tracks = list.Files.Where(byFile.ContainsKey).Select(id => byFile[id]).Select(song => new
                {
                    fileName = Path.GetFileName(song.File), relativePath = song.RelativePath,
                    title = song.Title, artist = song.Artist, album = song.Album
                })
            })
        });
    }
}

internal sealed class MusicQueue
{
    private List<Song> _order = [];
    private List<Song> _original = [];
    private int _index;
    internal Song? Current => _order.Count == 0 ? null : _order[_index];

    internal void Start(List<Song> songs, Song first, bool shuffle)
    {
        _original = songs;
        _order = [.. songs];
        _index = _order.IndexOf(first);
        if (shuffle) Shuffle(true);
    }

    internal void Shuffle(bool enabled)
    {
        if (Current is not { } current) return;
        _order = [.. _original];
        if (enabled)
        {
            _order.Remove(current);
            Random.Shared.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_order));
            _order.Insert(0, current);
        }
        _index = _order.IndexOf(current);
    }

    internal bool Move(int delta, int repeat, bool automatic = false)
    {
        if (Current == null) return false;
        if (automatic && repeat == 2) return true;
        var next = _index + delta;
        if (repeat != 1 && (next < 0 || next >= _order.Count)) return false;
        _index = (next + _order.Count) % _order.Count;
        return true;
    }
}
