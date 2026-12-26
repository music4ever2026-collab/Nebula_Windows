using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nebula.Windows;

public enum MovieSort { Title,Added,Watched }
public sealed record MovieShelf(Guid Id,string Name);
public sealed record MovieEntry(Guid Id,string Title,string File,long Bytes,long ModifiedTicks,long AddedTicks,long WatchedTicks,
    long PositionMs,long DurationMs,Guid? CoverId,string? CoverExtension,List<Guid> ShelfIds)
{
    [JsonIgnore] public LocalVideo Media=>new(File,Bytes,ModifiedTicks);
    [JsonIgnore] public bool Continuing=>VideoSettings.ResumeValid(PositionMs,DurationMs);
}
public sealed record MovieImportResult(int Added,int Existing,int Unavailable,bool Limited,Guid? ShelfId=null,int Assigned=0);

// A local metadata library, not a second media copy. Only explicitly chosen
// cover images are copied into app storage; films remain at original paths.
public sealed class MovieLibrary
{
    public const int MaxMovies=5000,MaxShelves=128,MaxMembership=32,MaxTitle=180,MaxIndexBytes=8*1024*1024;
    public const long MaxCoverBytes=8L*1024*1024;
    private static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    private readonly string _root,_index;
    private readonly object _gate=new();
    private sealed record Index(int Version,List<MovieEntry> Movies,List<MovieShelf> Shelves);
    private Index _state;

    public MovieLibrary(string root)
    {
        _root=Path.GetFullPath(root);Directory.CreateDirectory(_root);CommanderFileOperations.SafeDirectory(_root);
        _index=Path.Combine(_root,"library.json");
        if(!File.Exists(_index)){_state=new(1,[],[]);return;}
        using var input=OpenRegular(_index,MaxIndexBytes);
        var state=JsonSerializer.Deserialize<Index>(input,new JsonSerializerOptions{MaxDepth=12});
        Validate(state);_state=state!;
    }

    private static bool ValidName(string? name,int limit)=>name!=null&&!string.IsNullOrWhiteSpace(name)&&name.Length<=limit&&!name.Any(char.IsControl);
    private static bool ValidTicks(long ticks,bool zero=false)=>ticks>= (zero?0:1)&&ticks<=DateTime.MaxValue.Ticks;
    private static bool ValidCover(MovieEntry movie)=>movie.CoverId==null&&movie.CoverExtension==null||
        movie.CoverId is Guid id&&id!=Guid.Empty&&movie.CoverExtension is ".jpg" or ".png";
    private static void Validate(Index? state)
    {
        if(state==null||state.Version!=1||state.Movies==null||state.Shelves==null||state.Movies.Count>MaxMovies||state.Shelves.Count>MaxShelves||
           state.Shelves.Any(s=>s==null||s.Id==Guid.Empty||!ValidName(s.Name,100))||
           state.Shelves.Select(s=>s.Id).Distinct().Count()!=state.Shelves.Count||
           state.Shelves.Select(s=>s.Name).Distinct(Paths).Count()!=state.Shelves.Count)
            throw new InvalidDataException("Invalid movie shelf index.");
        var shelves=state.Shelves.Select(s=>s.Id).ToHashSet();
        if(state.Movies.Any(m=>m==null||m.Id==Guid.Empty||!ValidName(m.Title,MaxTitle)||string.IsNullOrEmpty(m.File)||m.File.Length>32760||
            !Path.IsPathFullyQualified(m.File)||!VideoLibrary.IsVideo(m.File)||m.Bytes<=0||!ValidTicks(m.ModifiedTicks)||
            !ValidTicks(m.AddedTicks)||!ValidTicks(m.WatchedTicks,true)||m.PositionMs<0||m.DurationMs<0||
            (m.PositionMs>0&&!VideoSettings.ResumeValid(m.PositionMs,m.DurationMs))||!ValidCover(m)||m.ShelfIds==null||
            m.ShelfIds.Count>MaxMembership||m.ShelfIds.Count!=m.ShelfIds.Distinct().Count()||m.ShelfIds.Any(id=>!shelves.Contains(id)))||
            state.Movies.Select(m=>m.Id).Distinct().Count()!=state.Movies.Count||
            state.Movies.Select(m=>m.File).Distinct(Paths).Count()!=state.Movies.Count||
            state.Movies.Where(m=>m.CoverId.HasValue).Select(m=>m.CoverId).Distinct().Count()!=state.Movies.Count(m=>m.CoverId.HasValue))
            throw new InvalidDataException("Invalid movie metadata.");
    }
    private static FileStream OpenRegular(string path,long cap)
    {
        if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new IOException("Unsafe library file.");
        var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length<=0||input.Length>cap){input.Dispose();throw new InvalidDataException("Library file size limit.");}
        return input;
    }

    private void Save(Index next,CancellationToken cancel=default)
    {
        cancel.ThrowIfCancellationRequested();Validate(next);CommanderFileOperations.SafeDirectory(_root);
        if(File.Exists(_index))using(OpenRegular(_index,MaxIndexBytes)){}
        string temp=Path.Combine(_root,"index-"+Guid.NewGuid().ToString("N")+".tmp");
        bool owned=false;
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,next);if(output.Length>MaxIndexBytes)throw new InvalidDataException("Movie index size limit.");output.Flush(true);}
            cancel.ThrowIfCancellationRequested();File.Move(temp,_index,true);owned=false;_state=next;
        }
        finally{if(owned)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    private MovieEntry GetLocked(Guid id)=>_state.Movies.Single(m=>m.Id==id);
    private static MovieEntry Snapshot(MovieEntry e)=>e with{ShelfIds=[..e.ShelfIds]};
    public IReadOnlyList<MovieShelf> Shelves{get{lock(_gate)return _state.Shelves.ToArray();}}
    public int Count{get{lock(_gate)return _state.Movies.Count;}}
    public MovieEntry Get(Guid id){lock(_gate)return Snapshot(GetLocked(id));}
    public IReadOnlyList<MovieEntry> View(Guid? shelf,bool continuing,MovieSort sort,string? search=null)
    {
        lock(_gate)
        {
            string query=(search??"").Trim();
            var items=_state.Movies.Where(m=>(shelf==null||m.ShelfIds.Contains(shelf.Value))&&
                (!continuing||m.Continuing)&&(query.Length==0||m.Title.Contains(query,StringComparison.OrdinalIgnoreCase)));
            var ordered=sort switch
            {
                MovieSort.Added=>items.OrderByDescending(m=>m.AddedTicks).ThenBy(m=>m.Title,StringComparer.CurrentCultureIgnoreCase),
                MovieSort.Watched=>items.OrderByDescending(m=>m.WatchedTicks).ThenBy(m=>m.Title,StringComparer.CurrentCultureIgnoreCase),
                _=>items.OrderBy(m=>m.Title,StringComparer.CurrentCultureIgnoreCase).ThenBy(m=>m.AddedTicks)
            };
            return ordered.Select(Snapshot).ToArray();
        }
    }

    private static string Title(string path)
    {
        var name=new string(Path.GetFileNameWithoutExtension(path).Where(c=>!char.IsControl(c)).Take(MaxTitle).ToArray()).Trim();
        return name.Length==0?"—":name;
    }
    private static bool Same(MovieEntry expected,LocalVideo actual)=>Paths.Equals(expected.File,actual.File)&&expected.Bytes==actual.Bytes&&expected.ModifiedTicks==actual.ModifiedTicks;
    public LocalVideo? Resolve(Guid id)
    {
        lock(_gate)
        {
            var entry=GetLocked(id);
            return VideoLibrary.Inspect(entry.File) is {} actual&&Same(entry,actual)?actual:null;
        }
    }

    public MovieImportResult Import(IEnumerable<string> paths,long nowTicks,CancellationToken cancel,Guid? shelfId=null,string? newShelfName=null)
    {
        if(!ValidTicks(nowTicks))throw new ArgumentOutOfRangeException(nameof(nowTicks));
        lock(_gate)
        {
            cancel.ThrowIfCancellationRequested();
            var shelves=_state.Shelves.ToList();
            MovieShelf? created=null;
            if(newShelfName!=null)
            {
                if(shelfId!=null)throw new InvalidDataException("Choose one shelf.");
                string name=newShelfName.Trim();
                if(!ValidName(name,100))throw new InvalidDataException("Invalid shelf.");
                var existingShelf=shelves.FirstOrDefault(x=>Paths.Equals(x.Name,name));
                if(existingShelf!=null)shelfId=existingShelf.Id;
                else
                {
                    if(shelves.Count>=MaxShelves)throw new InvalidDataException("Shelf limit.");
                    created=new(Guid.NewGuid(),name);shelfId=created.Id;
                }
            }
            else if(shelfId!=null&&!shelves.Any(x=>x.Id==shelfId))throw new InvalidDataException("Unknown shelf.");
            var next=_state.Movies.ToList();
            var known=next.Select((movie,index)=>(movie.File,index)).ToDictionary(x=>x.File,x=>x.index,Paths);
            int added=0,existing=0,unavailable=0,seen=0,assigned=0;bool limited=false;
            foreach(string path in paths)
            {
                cancel.ThrowIfCancellationRequested();
                if(++seen>20000){limited=true;break;}
                if(VideoLibrary.Inspect(path) is not {} actual||actual.Bytes<=0){unavailable++;continue;}
                if(known.TryGetValue(actual.File,out int index))
                {
                    existing++;
                    if(shelfId is Guid target&&!next[index].ShelfIds.Contains(target))
                    {
                        if(next[index].ShelfIds.Count>=MaxMembership){limited=true;continue;}
                        var prior=next[index];next[index]=prior with{ShelfIds=[..prior.ShelfIds,target]};assigned++;
                    }
                    continue;
                }
                if(next.Count>=MaxMovies){limited=true;break;}
                known.Add(actual.File,next.Count);
                next.Add(new(Guid.NewGuid(),Title(actual.File),actual.File,actual.Bytes,actual.ModifiedTicks,nowTicks,0,0,0,null,null,
                    shelfId is Guid targetShelf?[targetShelf]:[]));added++;
                if(shelfId!=null)assigned++;
            }
            cancel.ThrowIfCancellationRequested();
            // Folder shelf creation and membership are saved together. An empty
            // or cancelled folder import does not leave a phantom new shelf.
            if(created!=null)
            {
                if(assigned==0)shelfId=null;
                else shelves.Add(created);
            }
            if(added>0||assigned>0)Save(_state with{Movies=next,Shelves=shelves},cancel);
            return new(added,existing,unavailable,limited,shelfId,assigned);
        }
    }
    public void Rename(Guid id,string title)
    {
        title=title.Trim();if(!ValidName(title,MaxTitle))throw new InvalidDataException("Invalid movie title.");
        lock(_gate)
        {
            var old=GetLocked(id);if(old.Title==title)return;
            Replace(old with{Title=title});
        }
    }
    public void Relink(Guid id,string path)
    {
        if(VideoLibrary.Inspect(path) is not {} actual||actual.Bytes<=0)throw new InvalidDataException("Missing replacement movie.");
        lock(_gate)
        {
            var old=GetLocked(id);
            if(_state.Movies.Any(m=>m.Id!=id&&Paths.Equals(m.File,actual.File)))throw new InvalidDataException("Movie already in library.");
            if(Same(old,actual))return;
            Replace(old with{File=actual.File,Bytes=actual.Bytes,ModifiedTicks=actual.ModifiedTicks,WatchedTicks=0,PositionMs=0,DurationMs=0});
        }
    }
    private void Replace(MovieEntry movie,CancellationToken cancel=default)=>Save(_state with{Movies=_state.Movies.Select(m=>m.Id==movie.Id?movie:m).ToList()},cancel);

    public MovieShelf CreateShelf(string name)
    {
        name=name.Trim();lock(_gate)
        {
            if(!ValidName(name,100)||_state.Shelves.Count>=MaxShelves||_state.Shelves.Any(s=>Paths.Equals(s.Name,name)))
                throw new InvalidDataException("Invalid or duplicate shelf.");
            var shelf=new MovieShelf(Guid.NewGuid(),name);Save(_state with{Shelves=[.._state.Shelves,shelf]});return shelf;
        }
    }
    public void RenameShelf(Guid id,string name)
    {
        name=name.Trim();lock(_gate)
        {
            if(!ValidName(name,100)||!_state.Shelves.Any(s=>s.Id==id)||_state.Shelves.Any(s=>s.Id!=id&&Paths.Equals(s.Name,name)))
                throw new InvalidDataException("Invalid or duplicate shelf.");
            Save(_state with{Shelves=_state.Shelves.Select(s=>s.Id==id?s with{Name=name}:s).ToList()});
        }
    }
    public void DeleteShelf(Guid id)
    {
        lock(_gate)
        {
            if(!_state.Shelves.Any(s=>s.Id==id))return;
            Save(_state with{Shelves=_state.Shelves.Where(s=>s.Id!=id).ToList(),
                Movies=_state.Movies.Select(m=>m with{ShelfIds=m.ShelfIds.Where(x=>x!=id).ToList()}).ToList()});
        }
    }
    public void Assign(Guid id,IEnumerable<Guid> shelfIds)
    {
        var ids=shelfIds.Distinct().Take(MaxMembership+1).ToList();lock(_gate)
        {
            if(ids.Count>MaxMembership||ids.Any(id=>!_state.Shelves.Any(s=>s.Id==id)))throw new InvalidDataException("Unknown shelf.");
            var old=GetLocked(id);if(old.ShelfIds.ToHashSet().SetEquals(ids))return;
            Replace(old with{ShelfIds=ids});
        }
    }

    public long ResumeAt(LocalVideo actual,long duration)
    {
        lock(_gate)
        {
            var entry=_state.Movies.FirstOrDefault(e=>Same(e,actual));
            return entry!=null&&VideoSettings.ResumeValid(entry.PositionMs,duration)?entry.PositionMs:0;
        }
    }
    // Call only from the actual integrated player. Periodic checkpoints don't
    // rewrite the metadata index if less than 30s of position has changed.
    public bool Watch(LocalVideo actual,long position,long duration,long now,bool force=false)
    {
        if(!ValidTicks(now)||duration<=0)return false;
        lock(_gate)
        {
            var old=_state.Movies.FirstOrDefault(m=>Same(m,actual));if(old==null)return false;
            long resume=VideoSettings.ResumeValid(position,duration)?position:0;
            if(!force&&old.WatchedTicks!=0&&Math.Abs(old.PositionMs-resume)<30000&&old.DurationMs==duration&&
                (old.PositionMs==0)==(resume==0))return false;
            Replace(old with{WatchedTicks=now,PositionMs=resume,DurationMs=duration});return true;
        }
    }

    private static string Extension(string path)=>Path.GetExtension(path).ToLowerInvariant() switch {".jpeg"=>".jpg",var ext=>ext};
    private string? OwnedCover(MovieEntry entry)=>entry.CoverId is Guid id?Path.Combine(_root,"cover-"+id.ToString("N")+entry.CoverExtension):null;
    private static bool CoverValid(string path)
    {
        try
        {
            string ext=Extension(path);if(ext is not (".png" or ".jpg"))return false;
            using var input=OpenRegular(path,MaxCoverBytes);
            Span<byte> magic=stackalloc byte[8];input.ReadExactly(magic);
            return ext==".png"?magic.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}):magic[0]==255&&magic[1]==216&&magic[2]==255;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){return false;}
    }
    public string? CoverFor(Guid id)
    {
        lock(_gate)
        {
            var entry=GetLocked(id);string? manual=OwnedCover(entry);
            if(manual!=null&&CoverValid(manual))return manual;
            if(VideoLibrary.Inspect(entry.File) is not {} actual||!Same(entry,actual))return null;
            var stem=Path.Combine(Path.GetDirectoryName(entry.File)!,Path.GetFileNameWithoutExtension(entry.File));
            foreach(string suffix in new[]{".jpg",".jpeg",".png","-poster.jpg","-poster.png",".poster.jpg"})
            {string cover=stem+suffix;if(CoverValid(cover))return cover;}
            return null;
        }
    }
    public void SetCover(Guid id,string source,CancellationToken cancel)
    {
        string ext=Extension(source);if(!CoverValid(source))throw new InvalidDataException("Invalid cover image.");
        lock(_gate)
        {
            var old=GetLocked(id);var updated=old with{CoverId=Guid.NewGuid(),CoverExtension=ext};
            var target=OwnedCover(updated)!;bool owned=false;
            try
            {
                CommanderFileOperations.SafeDirectory(_root);
                using(var input=OpenRegular(source,MaxCoverBytes))
                using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    owned=true;long length=input.Length,written=0;byte[] buffer=new byte[128*1024];int read;
                    while((read=input.Read(buffer,0,buffer.Length))>0)
                    {cancel.ThrowIfCancellationRequested();written+=read;if(written>length)throw new IOException();output.Write(buffer,0,read);}
                    if(written!=length)throw new IOException();output.Flush(true);
                }
                if(!CoverValid(target))throw new InvalidDataException("Cover changed.");
                cancel.ThrowIfCancellationRequested();Replace(updated,cancel);owned=false;
            }
            finally{if(owned)DeleteOwned(target);}
            DeleteOwned(OwnedCover(old));
        }
    }
    private void DeleteOwned(string? path)
    {
        if(path==null)return;
        try
        {
            CommanderFileOperations.SafeDirectory(_root);
            if(File.Exists(path)&&(File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))==0)File.Delete(path);
        }
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void ClearCover(Guid id)
    {
        lock(_gate)
        {var old=GetLocked(id);if(old.CoverId==null)return;Replace(old with{CoverId=null,CoverExtension=null});DeleteOwned(OwnedCover(old));}
    }
    public void Remove(Guid id)
    {
        lock(_gate)
        {var old=GetLocked(id);Save(_state with{Movies=_state.Movies.Where(m=>m.Id!=id).ToList()});DeleteOwned(OwnedCover(old));}
        // Never delete, rename, copy or otherwise modify the original movie or sidecar.
    }
}
