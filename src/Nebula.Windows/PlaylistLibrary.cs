using System.Text.Json;

namespace Nebula.Windows;

internal record TvPlaylist(Guid Id, string Name, List<TvEntry> Channels);

internal record PlaylistLibrary(List<TvPlaylist> Lists, Guid? ActiveId)
{
    internal TvPlaylist? Active => Lists.Find(p => p.Id == ActiveId);

    internal static bool IsWebAddress(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Host.Length > 0 && uri.Scheme is "http" or "https";

    internal PlaylistLibrary Import(string name, string text)
    {
        name = name.Trim();
        if (name.Length == 0) throw new InvalidDataException();
        var entry = new TvPlaylist(Guid.NewGuid(), name, LiveCatalog.Parse(text, name));
        return new([.. Lists, entry], entry.Id);
    }

    internal PlaylistLibrary DeleteActive()
    {
        var remaining = Lists.Where(p => p.Id != ActiveId).ToList();
        return new(remaining, remaining.FirstOrDefault()?.Id);
    }

    internal static async Task<PlaylistLibrary> ReadAsync(string path)
    {
        if (!File.Exists(path)) return new([], null);
        await using var file = File.OpenRead(path);
        var library = await JsonSerializer.DeserializeAsync<PlaylistLibrary>(file).ConfigureAwait(false);
        if (library?.Lists == null || library.Lists.Any(p => p == null || string.IsNullOrWhiteSpace(p.Name)
            || p.Channels == null || p.Channels.Any(c => c?.Name == null || c.Group == null || c.Id == null
                || c.Sources is not { Length: > 0 } || c.Sources.Any(s =>
                    !Uri.TryCreate(s?.Url, UriKind.Absolute, out var u) || u.Host.Length == 0 ||
                    u.Scheme is not ("http" or "https" or "rtsp")))))
            throw new InvalidDataException();
        return library.Active == null ? library with { ActiveId = null } : library;
    }

    internal async Task SaveAsync(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var file = File.Create(temp))
                await JsonSerializer.SerializeAsync(file, this).ConfigureAwait(false);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
