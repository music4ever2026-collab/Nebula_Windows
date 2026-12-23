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
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".flac", ".m4a", ".aac", ".wma", ".wav", ".ogg", ".opus", ".alac" };

    internal static IEnumerable<(string File, string Relative)> Files(IEnumerable<string> roots)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Hidden
        };
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var path in Directory.EnumerateFiles(root, "*", options))
            {
                if (!Extensions.Contains(Path.GetExtension(path)) || !seen.Add(path)) continue;
                var directory = Path.GetDirectoryName(path)!;
                var relative = Path.GetRelativePath(root, directory).Replace('\\', '/');
                yield return (path, relative == "." ? "" : relative + "/");
            }
        }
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
