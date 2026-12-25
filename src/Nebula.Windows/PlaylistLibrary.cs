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
        return ImportParsed(name,LiveCatalog.Parse(text,name));
    }

    internal PlaylistLibrary ImportFile(string name,string path,CancellationToken cancel)
    {
        name=name.Trim();
        if(name.Length==0)throw new InvalidDataException();
        return ImportParsed(name,LiveFeedStorage.ParseFile(path,name,cancel,rejectReparse:false));
    }

    private PlaylistLibrary ImportParsed(string name,List<TvEntry> entries)
    {
        if(Lists.Count>=500||Lists.Sum(p=>(long)p.Channels.Count)+entries.Count>LiveFeedStorage.MaxEntries)
            throw new InvalidDataException("Playlist library limit.");
        var entry=new TvPlaylist(Guid.NewGuid(),name,entries);
        return new([..Lists,entry],entry.Id);
    }

    internal bool CanRename(Guid id,string? name)
    {
        name=name?.Trim();
        return name is {Length:>0 and <=100}&&!name.Any(char.IsControl)&&Lists.Any(p=>p.Id==id)&&
            !Lists.Any(p=>p.Id!=id&&string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
    }
    internal PlaylistLibrary Rename(Guid id,string name)
    {
        if(!CanRename(id,name))throw new InvalidDataException("Invalid or duplicate playlist name.");
        name=name.Trim();
        return this with {Lists=Lists.Select(p=>p.Id==id?p with {Name=name}:p).ToList()};
    }

    internal PlaylistLibrary DeleteActive()
    {
        var remaining = Lists.Where(p => p.Id != ActiveId).ToList();
        return new(remaining, remaining.FirstOrDefault()?.Id);
    }

    internal static async Task<PlaylistLibrary> ReadAsync(string path)
    {
        if (!File.Exists(path)) return new([], null);
        using var file=LiveFeedStorage.OpenRead(path);
        var library=await JsonSerializer.DeserializeAsync<PlaylistLibrary>(file,new JsonSerializerOptions{MaxDepth=32}).ConfigureAwait(false);
        if (library?.Lists == null || library.Lists.Any(p => p == null || string.IsNullOrWhiteSpace(p.Name)
            || p.Channels == null || p.Channels.Any(c => c?.Name == null || c.Group == null || c.Id == null
                || c.Sources is not { Length: > 0 } || c.Sources.Any(s =>
                    !Uri.TryCreate(s?.Url, UriKind.Absolute, out var u) || u.Host.Length == 0 ||
                    u.Scheme is not ("http" or "https" or "rtsp")))))
            throw new InvalidDataException();
        if(library.Lists.Count>500||library.Lists.Sum(p=>(long)p.Channels.Count)>LiveFeedStorage.MaxEntries)
            throw new InvalidDataException("Playlist library limit.");
        return library.Active == null ? library with { ActiveId = null } : library;
    }

    internal async Task SaveAsync(string path)
    {
        if(Lists.Count>500||Lists.Sum(p=>(long)p.Channels.Count)>LiveFeedStorage.MaxEntries)
            throw new InvalidDataException("Playlist library limit.");
        string temp=LiveFeedStorage.TempFor(path);
        try
        {
            await using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(file,this).ConfigureAwait(false);
                if(file.Length>LiveFeedStorage.MaxBytes)throw new InvalidDataException("Playlist library size limit.");
                await file.FlushAsync().ConfigureAwait(false);
            }
            LiveFeedStorage.Replace(temp,path);
        }
        finally{LiveFeedStorage.DeleteTemp(temp);}
    }
}
