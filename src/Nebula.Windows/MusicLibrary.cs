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
public sealed record MusicPickerEntry(string FullPath,string Name,bool IsFolder)
{
    public string Glyph=>IsFolder?"\uE8B7":"\uE8A5";
    public string Label=>(IsFolder?"▸ ":"♫ ")+Name;
    public override string ToString()=>Label;
}
internal sealed record MusicPickerListing(List<MusicPickerEntry> Entries,bool Limited);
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

    // A folder player is deliberately independent of the recursive library
    // scan and its expensive per-file metadata requests. Never follows links.
    internal static (List<Song> Songs,bool Limited) DirectFolder(string root,IReadOnlyList<Song> indexed,CancellationToken cancel=default,int limit=MaxTracks)
    {
        root=CheckedLocalFolder(root,cancel);
        limit=Math.Clamp(limit,1,MaxTracks);
        var known=indexed.Where(ValidTrack).DistinctBy(x=>x.File,StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x=>x.File,StringComparer.OrdinalIgnoreCase);
        var songs=new List<Song>();int visited=0;bool limited=false;
        var options=new EnumerationOptions{RecurseSubdirectories=false,IgnoreInaccessible=true,
            AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden};
        foreach(var file in Directory.EnumerateFiles(root,"*",options))
        {
            cancel.ThrowIfCancellationRequested();
            if(++visited>MaxScanEntries){limited=true;break;}
            if(file.Length>4096||!Extensions.Contains(Path.GetExtension(file)))continue;
            if(songs.Count>=limit){limited=true;break;}
            if(known.TryGetValue(file,out var track)){songs.Add(track);continue;}
            string title=CleanTag(Path.GetFileNameWithoutExtension(file));
            if(title.Length==0)title=CleanTag(Path.GetFileName(file));
            var song=new Song(file,title,"","",string.Empty,0);
            if(ValidTrack(song))songs.Add(song);
        }
        cancel.ThrowIfCancellationRequested();
        return(songs.OrderBy(x=>Path.GetFileName(x.File),StringComparer.CurrentCultureIgnoreCase).ToList(),limited);
    }

    private static string CheckedLocalFolder(string root,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if(!Path.IsPathFullyQualified(root)||root.StartsWith(@"\\",StringComparison.Ordinal)||!Directory.Exists(root))
            throw new DirectoryNotFoundException();
        for(DirectoryInfo? directory=new(root);directory!=null;directory=directory.Parent)
        {
            cancel.ThrowIfCancellationRequested();
            if((directory.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked directory.");
        }
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    }

    internal static MusicPickerListing BrowsePlaylistFolder(string root,CancellationToken cancel=default,int limit=10000)
    {
        root=CheckedLocalFolder(root,cancel);
        limit=Math.Clamp(limit,1,10000);
        var results=new List<MusicPickerEntry>();int visited=0;bool limited=false;
        var options=new EnumerationOptions{RecurseSubdirectories=false,IgnoreInaccessible=true,
            AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden};
        foreach(var entry in new DirectoryInfo(root).EnumerateFileSystemInfos("*",options))
        {
            cancel.ThrowIfCancellationRequested();
            if(++visited>MaxScanEntries){limited=true;break;}
            bool folder=entry is DirectoryInfo;
            if(entry.FullName.Length>4096||!folder&&!Extensions.Contains(Path.GetExtension(entry.Name)))continue;
            if(results.Count>=limit){limited=true;break;}
            results.Add(new(entry.FullName,entry.Name,folder));
        }
        cancel.ThrowIfCancellationRequested();
        return new(results.OrderBy(x=>!x.IsFolder).ThenBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList(),limited);
    }

    // Expand only explicitly marked entries at confirmation time. Keep selection
    // order, sort each selected subtree, deduplicate overlapping folders and
    // files, and fail atomically rather than silently saving a partial playlist.
    internal static List<string> ExpandPlaylistSelection(MusicLibrary library,IEnumerable<MusicPickerEntry> entries,
        CancellationToken cancel=default,int scanLimit=MaxScanEntries)
    {
        if(!Valid(library))throw new InvalidDataException("Invalid library.");
        var known=library.Songs.Select(x=>x.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int available=Math.Min(MaxTracks,MaxPlaylistReferences-library.Lists.Sum(x=>x.Files.Count));
        int newSlots=MaxTracks-library.Songs.Count,visited=0;
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result=new List<string>();
        var options=new EnumerationOptions{RecurseSubdirectories=false,IgnoreInaccessible=false,
            AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden};
        void Visit()
        {
            cancel.ThrowIfCancellationRequested();
            if(++visited>Math.Clamp(scanLimit,1,MaxScanEntries))throw new InvalidDataException("Playlist traversal limit.");
        }
        void Add(string path)
        {
            cancel.ThrowIfCancellationRequested();
            if(!seen.Add(path))return;
            if(path.Length>4096||result.Count>=available||!known.Contains(path)&&newSlots--<=0)
                throw new InvalidDataException("Playlist limit.");
            result.Add(path);
        }
        foreach(var entry in entries)
        {
            Visit();
            if(!entry.IsFolder)
            {
                if(!Path.IsPathFullyQualified(entry.FullPath)||!Extensions.Contains(Path.GetExtension(entry.FullPath))||
                    !MusicArtworkPath.SafeLocalSong(entry.FullPath))throw new IOException("Selected music file unavailable.");
                Add(Path.GetFullPath(entry.FullPath));continue;
            }
            var root=CheckedLocalFolder(entry.FullPath,cancel);
            var pending=new Stack<(string Path,int Depth)>();pending.Push((root,0));
            var subtree=new List<string>();
            while(pending.Count>0)
            {
                var (directory,depth)=pending.Pop();
                foreach(var item in new DirectoryInfo(directory).EnumerateFileSystemInfos("*",options))
                {
                    Visit();
                    if((item.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    if(item is DirectoryInfo)
                    {
                        if(depth>=32)throw new InvalidDataException("Playlist directory depth limit.");
                        pending.Push((item.FullName,depth+1));
                    }
                    else if(Extensions.Contains(Path.GetExtension(item.Name)))
                    {
                        if(subtree.Count>=MaxTracks)throw new InvalidDataException("Playlist limit.");
                        subtree.Add(item.FullName);
                    }
                }
            }
            subtree.Sort(StringComparer.CurrentCultureIgnoreCase);
            foreach(string path in subtree)Add(path);
        }
        cancel.ThrowIfCancellationRequested();
        return result;
    }

    internal static bool CanCreatePlaylist(MusicLibrary library,string? input)
    {
        string name=input?.Trim()??string.Empty;
        return name.Length is >0 and <=100&&!name.Any(char.IsControl)&&library.Lists.Count<MaxLists&&
            !library.Lists.Any(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
    }

    internal static MusicLibrary CreateSelectedPlaylist(MusicLibrary library,string input,IEnumerable<string> paths,CancellationToken cancel=default)
    {
        if(!Valid(library)||!CanCreatePlaylist(library,input))throw new InvalidDataException("Playlist name or library limit.");
        var known=library.Songs.ToDictionary(x=>x.File,StringComparer.OrdinalIgnoreCase);
        var order=new List<string>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var additions=new List<Song>();
        int available=MaxPlaylistReferences-library.Lists.Sum(x=>x.Files.Count);
        foreach(var raw in paths)
        {
            cancel.ThrowIfCancellationRequested();
            if(string.IsNullOrWhiteSpace(raw)||raw.Length>4096||!Path.IsPathFullyQualified(raw))throw new InvalidDataException("Invalid playlist path.");
            var file=Path.GetFullPath(raw);
            if(!seen.Add(file))continue;
            if(order.Count>=MaxTracks||order.Count>=available||!Extensions.Contains(Path.GetExtension(file))||!MusicArtworkPath.SafeLocalSong(file))
                throw new InvalidDataException("Unavailable file or playlist limit.");
            if(!known.TryGetValue(file,out var track))
            {
                string title=CleanTag(Path.GetFileNameWithoutExtension(file));
                if(title.Length==0)title=CleanTag(Path.GetFileName(file));
                string relative=string.Empty;
                foreach(var root in library.Roots)
                {
                    var path=Path.GetRelativePath(root,Path.GetDirectoryName(file)!);
                    if(path=="."||!Path.IsPathFullyQualified(path)&&path!=".."&&!path.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)
                        &&!path.StartsWith(".."+Path.AltDirectorySeparatorChar,StringComparison.Ordinal))
                    {relative=path=="."?string.Empty:path.Replace('\\','/')+"/";break;}
                }
                track=new Song(file,title,"","",relative,0);
                if(!ValidTrack(track)||library.Songs.Count+additions.Count>=MaxTracks)throw new InvalidDataException("Library limit.");
                additions.Add(track);
            }
            order.Add(track.File);
        }
        cancel.ThrowIfCancellationRequested();
        if(order.Count==0)throw new InvalidDataException("Empty playlist.");
        var next=library with{Songs=library.Songs.Concat(additions).ToList(),Lists=library.Lists.Append(new MusicList(input.Trim(),order)).ToList()};
        if(!Valid(next))throw new InvalidDataException("Invalid result.");
        return next;
    }

    // Explicitly selected playlist tracks (including an unplugged disk) and
    // favorites must survive a later rescan of the separate indexed roots.
    // Prefer freshly scanned metadata, reserve referenced slots, cap the rest.
    internal static (List<Song> Songs,bool Limited) MergeScannedTracks(MusicLibrary prior,IEnumerable<Song> scanned,CancellationToken cancel=default)
    {
        var fresh=scanned.Where(ValidTrack).DistinctBy(x=>x.File,StringComparer.OrdinalIgnoreCase).Take(MaxTracks).ToList();
        var byFile=fresh.ToDictionary(x=>x.File,StringComparer.OrdinalIgnoreCase);
        var refs=prior.Lists.SelectMany(x=>x.Files).Concat(prior.Favorites).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result=new List<Song>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var old in prior.Songs)
        {
            cancel.ThrowIfCancellationRequested();
            if(refs.Contains(old.File)&&seen.Add(old.File))result.Add(byFile.GetValueOrDefault(old.File)??old);
        }
        bool limited=false;
        foreach(var song in fresh)
        {
            cancel.ThrowIfCancellationRequested();
            if(!seen.Add(song.File))continue;
            if(result.Count>=MaxTracks){limited=true;break;}
            result.Add(song);
        }
        return(result.OrderBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase).ToList(),limited);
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
        return SearchTracks(result,query);
    }
    internal static List<Song> SearchTracks(IEnumerable<Song> result,string query)
    {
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
    private List<Song> _order=[];
    private List<Song> _original=[];
    private int _index=-1;
    internal Song? Current=>_index>=0&&_index<_order.Count?_order[_index]:null;
    internal IReadOnlyList<Song> Order=>_order.AsReadOnly();
    internal int Index=>_index;

    internal void Start(List<Song> songs,Song first,bool shuffle)
    {
        _original=songs.DistinctBy(s=>s.File,StringComparer.OrdinalIgnoreCase).Take(MusicLibrary.MaxTracks).ToList();
        _order=[.._original];
        _index=_order.FindIndex(s=>string.Equals(s.File,first.File,StringComparison.OrdinalIgnoreCase));
        if(_index<0){_original=[];_order=[];return;}
        if(shuffle)Shuffle(true);
    }
    internal void Shuffle(bool enabled)
    {
        if(Current is not {} current)return;
        _order=[.._original];
        if(enabled)
        {
            _order.Remove(current);
            Random.Shared.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_order));
            _order.Insert(0,current);
        }
        _index=_order.IndexOf(current);
    }
    internal bool Jump(string file)
    {
        int position=_order.FindIndex(s=>string.Equals(s.File,file,StringComparison.OrdinalIgnoreCase));
        if(position<0)return false;_index=position;return true;
    }
    internal bool Move(int delta,int repeat,bool automatic=false)
    {
        if(Current==null||delta is not (-1 or 1)||repeat is <0 or >2)return false;
        if(automatic&&repeat==2)return true;
        int next=_index+delta;
        if(repeat!=1&&(next<0||next>=_order.Count))return false;
        _index=(next+_order.Count)%_order.Count;return true;
    }
    internal MusicSessionState? Snapshot(Guid id,bool shuffled)
    {
        if(Current==null)return null;
        var index=_original.Select((s,i)=>(s.File,i)).ToDictionary(x=>x.File,x=>x.i,StringComparer.OrdinalIgnoreCase);
        return new(id,_original.Select(s=>s.File).ToList(),_order.Select(s=>index[s.File]).ToList(),_index,shuffled);
    }
    internal bool Restore(MusicSessionState saved,MusicProgress progress,IReadOnlyList<Song> available,out long resume)
    {
        resume=0;_order=[];_original=[];_index=-1;
        if(!saved.Valid())return false;
        var local=available.Where(MusicLibrary.ValidTrack).DistinctBy(s=>s.File,StringComparer.OrdinalIgnoreCase).ToDictionary(s=>s.File,StringComparer.OrdinalIgnoreCase);
        _original=saved.Original.Where(local.ContainsKey).Select(f=>local[f]).ToList();
        _order=saved.Order.Select(i=>saved.Original[i]).Where(local.ContainsKey).Select(f=>local[f]).ToList();
        if(_order.Count==0)return false;
        string originalCurrent=saved.Original[saved.Order[saved.CurrentIndex]];
        string requested=progress.SessionId==saved.Id&&progress.File!=null?progress.File:originalCurrent;
        if(Jump(requested))
        {
            if(progress.SessionId==saved.Id&&string.Equals(progress.File,Current!.File,StringComparison.OrdinalIgnoreCase))
                resume=MusicProgress.ClampPosition(progress.PositionMs,Current.Seconds*1000);
        }
        else
        {
            // Missing current file: next available track in the prior order (wrap once).
            int oldIndex=saved.Order.FindIndex(i=>string.Equals(saved.Original[i],requested,StringComparison.OrdinalIgnoreCase));
            if(oldIndex<0)oldIndex=saved.CurrentIndex;
            for(int step=1;step<=saved.Order.Count;step++)
                if(Jump(saved.Original[saved.Order[(oldIndex+step)%saved.Order.Count]]))break;
            if(_index<0)_index=0;
        }
        return true;
    }
}
