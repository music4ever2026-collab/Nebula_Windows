using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Nebula.Windows.Personal;

internal sealed record PersonalStream(string Name,string Url);
internal sealed record PersonalPlaylistInfo(string Name,long Bytes,DateTime ModifiedUtc);

// Separate locked Personal storage; no shared public TV catalogue or history.
internal sealed class PersonalPlaylistStore(string root,PersonalSession session)
{
    internal const int MaxLists=50,MaxEntries=10000,MaxInputBytes=8*1024*1024,MaxStoredBytes=16*1024*1024,MaxLine=16384;
    private const string Suffix=".playlist.json";
    internal static bool ValidName(string? name)=>name!=null&&name.Length<=120&&PersonalFileStore.SafeName(name)&&
        CommanderFileOperations.ValidName(name);
    internal static bool WebUri(string? address,out Uri uri)
    {
        uri=null!;
        if(address==null||address.Length>8192||address.Any(char.IsControl)||
            !Uri.TryCreate(address,UriKind.Absolute,out var candidate)||candidate.Scheme is not ("http" or "https")||
            string.IsNullOrEmpty(candidate.Host)||!string.IsNullOrEmpty(candidate.UserInfo))return false;
        uri=candidate;return true;
    }

    private string Folder()
    {
        PersonalFileStore.CheckDirectory(root);
        string folder=Path.Combine(root,"playlists");PersonalFileStore.EnsureDirectory(folder,true);
        return folder;
    }
    private static bool Current(PersonalSession session,long lease,CancellationToken cancel)
    {cancel.ThrowIfCancellationRequested();if(!session.Current(lease))throw new OperationCanceledException();return true;}

    private static string PathFor(string folder,string name)
    {
        if(!ValidName(name))throw new InvalidDataException("Invalid playlist name.");
        return Path.Combine(folder,name+Suffix);
    }
    private static FileInfo Inspect(string path)
    {
        var info=new FileInfo(path);
        if(!info.Exists||(info.Attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0||
            info.Length<=0||info.Length>MaxStoredBytes)throw new InvalidDataException("Invalid playlist file.");
        return info;
    }

    internal List<PersonalPlaylistInfo> List(CancellationToken cancel)
    {
        long lease=session.Lease();var list=new List<PersonalPlaylistInfo>();
        foreach(string path in Directory.EnumerateFiles(Folder(),"*"+Suffix))
        {
            Current(session,lease,cancel);
            string file=Path.GetFileName(path);
            if(!file.EndsWith(Suffix,StringComparison.OrdinalIgnoreCase))continue;
            string name=file[..^Suffix.Length];
            if(!ValidName(name)||list.Count>=MaxLists)throw new InvalidDataException("Playlist count or name limit.");
            var info=Inspect(path);list.Add(new(name,info.Length,info.LastWriteTimeUtc));
        }
        return list.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private string CheckedPath(PersonalPlaylistInfo item)
    {
        string path=PathFor(Folder(),item.Name);var info=Inspect(path);
        if(info.Length!=item.Bytes||info.LastWriteTimeUtc!=item.ModifiedUtc)throw new InvalidDataException("Playlist changed.");
        return path;
    }
    internal async Task<List<PersonalStream>> ReadAsync(PersonalPlaylistInfo item,CancellationToken cancel)
    {
        long lease=session.Lease();Current(session,lease,cancel);
        await using var file=new FileStream(CheckedPath(item),FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.Asynchronous);
        List<PersonalStream> entries=[];
        await foreach(var entry in JsonSerializer.DeserializeAsyncEnumerable<PersonalStream>(file,new JsonSerializerOptions{MaxDepth=8},cancel).ConfigureAwait(false))
        {
            Current(session,lease,cancel);
            if(entry==null||entries.Count>=MaxEntries)throw new InvalidDataException("Playlist count limit.");
            entries.Add(entry);
        }
        Validate(entries);Current(session,lease,cancel);return entries;
    }
    private static void Validate(List<PersonalStream>? entries)
    {
        if(entries==null||entries.Count==0||entries.Count>MaxEntries||entries.Any(e=>e==null||string.IsNullOrWhiteSpace(e.Name)||
            e.Name.Length>256||e.Name.Any(char.IsControl)||!WebUri(e.Url,out _)))
            throw new InvalidDataException("Playlist contains unsupported entries.");
    }
    internal PersonalPlaylistInfo Create(string name,List<PersonalStream> entries,long lease,CancellationToken cancel)
    {
        Current(session,lease,cancel);Validate(entries);
        if(!ValidName(name))throw new InvalidDataException("Invalid playlist name.");
        string folder=Folder();
        var existing=new HashSet<string>(List(cancel).Select(x=>x.Name),StringComparer.OrdinalIgnoreCase);
        if(existing.Count>=MaxLists)throw new IOException("Personal playlist limit.");
        if(existing.Contains(name)||File.Exists(PathFor(folder,name)))throw new IOException("Playlist already exists.");
        string path=PathFor(folder,name),temp=Path.Combine(folder,"."+Guid.NewGuid().ToString("N")+".playlist-part");
        bool owned=false;
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,entries);if(output.Length>MaxStoredBytes)throw new InvalidDataException("Playlist storage limit.");output.Flush(true);}
            session.Commit(lease,()=>{cancel.ThrowIfCancellationRequested();File.Move(temp,path,false);owned=false;});
            var info=Inspect(path);return new(name,info.Length,info.LastWriteTimeUtc);
        }
        finally{if(owned)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    internal void Rename(PersonalPlaylistInfo item,string name,CancellationToken cancel)
    {
        long lease=session.Lease();Current(session,lease,cancel);
        if(!ValidName(name))throw new InvalidDataException("Invalid playlist name.");
        string source=CheckedPath(item),target=PathFor(Folder(),name);
        if(name==item.Name)return;
        if(List(cancel).Any(i=>!string.Equals(i.Name,item.Name,StringComparison.Ordinal)&&string.Equals(i.Name,name,StringComparison.OrdinalIgnoreCase))||
           File.Exists(target))throw new IOException("Playlist name already exists.");
        session.Commit(lease,()=>{cancel.ThrowIfCancellationRequested();File.Move(source,target,false);});
    }
    internal void DeleteConfirmed(PersonalPlaylistInfo item,CancellationToken cancel)
    {
        long lease=session.Lease();Current(session,lease,cancel);string path=CheckedPath(item);
        session.Commit(lease,()=>{cancel.ThrowIfCancellationRequested();File.Delete(path);});
    }

    private static string Title(string? value,int index)
    {
        string name=value?.Trim()??"";
        if(name.Length>256)name=name[..256];
        name=new string(name.Where(c=>!char.IsControl(c)).ToArray()).Trim();
        return name.Length==0?"#"+index:name;
    }
    private static string? ExtInfTitle(ReadOnlySpan<char> line)
    {
        bool quoted=false;
        for(int i=0;i<line.Length;i++)
        {
            if(line[i]=='"')quoted=!quoted;
            else if(line[i]==','&&!quoted)return line[(i+1)..].ToString();
        }
        return null;
    }
    internal static List<PersonalStream> Parse(string text,Uri? remoteOrigin,string listName,CancellationToken cancel)
    {
        if(Encoding.UTF8.GetByteCount(text)>MaxInputBytes)throw new InvalidDataException("Playlist input limit.");
        List<PersonalStream> entries=[];string? pendingTitle=null;bool hls=false,header=false,seen=false;
        // A separate pass distinguishes HLS master/media documents from channel
        // lists. Never treat HLS segments as individual programme entries.
        for(int scan=0;scan<text.Length;)
        {
            cancel.ThrowIfCancellationRequested();
            var tail=text.AsSpan(scan);int eol=tail.IndexOfAny('\r','\n');
            int size=eol<0?tail.Length:eol;
            if(size>MaxLine)throw new InvalidDataException("Playlist line limit.");
            var line=tail[..size].Trim().TrimStart('\uFEFF');
            if(!seen&&!line.IsEmpty){seen=true;header=line.StartsWith("#EXTM3U",StringComparison.OrdinalIgnoreCase);}
            if(line.StartsWith("#EXT-X-",StringComparison.OrdinalIgnoreCase))hls=true;
            scan+=size+(eol<0?0:1);
        }
        if(hls)
        {
            if(!header||remoteOrigin==null||!WebUri(remoteOrigin.AbsoluteUri,out _))throw new InvalidDataException("HLS manifest needs a web URL.");
            return [new(Title(listName,1),remoteOrigin.AbsoluteUri)];
        }
        for(int pos=0;pos<text.Length;)
        {
            cancel.ThrowIfCancellationRequested();
            var tail=text.AsSpan(pos);int eol=tail.IndexOfAny('\r','\n');
            int size=eol<0?tail.Length:eol;
            var line=tail[..size].Trim().TrimStart('\uFEFF');pos+=size+(eol<0?0:1);
            if(line.IsEmpty)continue;
            if(line.StartsWith("#EXTINF:",StringComparison.OrdinalIgnoreCase)){pendingTitle=ExtInfTitle(line);continue;}
            if(line[0]=='#')continue; // metadata only, never custom headers/DRM directives
            string address=line.ToString();
            if(!WebUri(address,out var uri))
            {
                if(!header||remoteOrigin==null||address.Contains(':')||address.StartsWith("//",StringComparison.Ordinal)||
                    address.StartsWith("\\",StringComparison.Ordinal)||address.StartsWith("<",StringComparison.Ordinal)||
                    !Uri.TryCreate(remoteOrigin,address,out var relative)||!WebUri(relative.AbsoluteUri,out uri))
                    throw new InvalidDataException("Only HTTP(S) media sources are supported.");
            }
            if(entries.Count>=MaxEntries)throw new InvalidDataException("Playlist entries limit.");
            entries.Add(new(Title(pendingTitle,entries.Count+1),uri.AbsoluteUri));pendingTitle=null;
        }
        Validate(entries);return entries;
    }

    private static async Task<string> ReadTextAsync(Stream input,CancellationToken cancel)
    {
        using var memory=new MemoryStream();var buffer=new byte[64*1024];
        while(true)
        {
            int read=await input.ReadAsync(buffer.AsMemory(),cancel).ConfigureAwait(false);
            if(read==0)break;if(read>MaxInputBytes-memory.Length)throw new InvalidDataException("Playlist input limit.");
            memory.Write(buffer,0,read);
        }
        return new UTF8Encoding(false,true).GetString(memory.GetBuffer(),0,(int)memory.Length);
    }

    internal async Task<PersonalPlaylistInfo> ImportFileAsync(string path,string name,CancellationToken cancel)
    {
        long lease=session.Lease();Current(session,lease,cancel);
        if(!ValidName(name))throw new InvalidDataException("Invalid playlist name.");
        var file=new FileInfo(path);
        if(!file.Exists||(file.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0||file.Length>MaxInputBytes)
            throw new InvalidDataException("Invalid playlist file.");
        await using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.Asynchronous|FileOptions.SequentialScan);
        string text=await ReadTextAsync(input,cancel).ConfigureAwait(false);
        var entries=Parse(text,null,name,cancel);
        return Create(name,entries,lease,cancel);
    }

    // Only called after explicit user action in the unlocked Personal page.
    // No persistent network cookies, default credentials, public TV cache,
    // retries of background playlists, headers from M3U tags, or telemetry.
    internal async Task<PersonalPlaylistInfo> ImportUrlAsync(string address,string name,CancellationToken cancel)
    {
        long lease=session.Lease();Current(session,lease,cancel);
        if(!ValidName(name)||!WebUri(address,out var uri))throw new InvalidDataException("Invalid playlist address.");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));var token=timeout.Token;
        using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,
            AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate};
        using var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(30)};
        for(int redirects=0;redirects<=5;redirects++)
        {
            Current(session,lease,token);
            using var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                var location=response.Headers.Location;
                if(location==null||!Uri.TryCreate(uri,location,out var next)||!WebUri(next.AbsoluteUri,out _)||
                    (uri.Scheme=="https"&&next.Scheme!="https")||redirects==5)throw new InvalidDataException("Playlist redirect refused.");
                uri=next;continue;
            }
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength>MaxInputBytes)throw new InvalidDataException("Playlist input limit.");
            await using var input=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            string text=await ReadTextAsync(input,token).ConfigureAwait(false);
            var entries=Parse(text,uri,name,token);
            return Create(name,entries,lease,token);
        }
        throw new InvalidDataException("Too many redirects.");
    }
}
