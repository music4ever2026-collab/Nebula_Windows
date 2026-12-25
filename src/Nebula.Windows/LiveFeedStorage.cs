using System.Text;
using System.Text.Json;

namespace Nebula.Windows;

// Existing 64 MiB input budget, enforced on actual bytes rather than only
// Content-Length. Stream to disk so the response, decoded text and cache
// never need to coexist in large managed byte/string buffers.
internal static class LiveFeedStorage
{
    internal const int MaxBytes=64*1024*1024,MaxEntries=100000,MaxLineChars=64*1024;
    internal static FileStream OpenRead(string path,bool rejectReparse=true)
    {
        if(rejectReparse&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsupported media list reparse point.");
        var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,65536,FileOptions.SequentialScan);
        if(file.Length>MaxBytes){file.Dispose();throw new InvalidDataException("Media list size limit.");}
        return file;
    }
    internal static string TempFor(string destination)
    {
        string path=Path.GetFullPath(destination);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path+"."+Guid.NewGuid().ToString("N")+".tmp";
    }
    internal static void DeleteTemp(string path)
    {
        try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static void Replace(string temporary,string destination)
    {
        try
        {
            if((File.GetAttributes(destination)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Unsupported media list reparse point.");
        }
        catch(FileNotFoundException){}
        File.Move(temporary,destination,true);
    }
    internal static async Task CopyBoundedAsync(Stream source,Stream target,long limit,CancellationToken cancel)
    {
        if(limit<=0)throw new ArgumentOutOfRangeException(nameof(limit));
        byte[] buffer=new byte[65536];long total=0;
        while(true)
        {
            int read=await source.ReadAsync(buffer.AsMemory(),cancel).ConfigureAwait(false);
            if(read==0)break;
            if(read>limit-total)throw new InvalidDataException("Media list size limit.");
            await target.WriteAsync(buffer.AsMemory(0,read),cancel).ConfigureAwait(false);
            total+=read;
        }
    }

    internal static List<TvEntry> ParseFile(string path,string provider,CancellationToken cancel,bool rejectReparse=true)
    {
        using var file=OpenRead(path,rejectReparse);
        using var reader=new StreamReader(file,Encoding.UTF8,true,8192);
        return LiveCatalog.Parse(reader,provider,cancel);
    }

    private static bool ValidCached(TvEntry? entry)=>entry?.Name!=null&&entry.Group!=null&&entry.Id!=null&&
        entry.Type!=null&&entry.Logo!=null&&entry.Language!=null&&entry.Sources is {Length:>0}&&
        entry.Sources.All(s=>s!=null&&Uri.TryCreate(s.Url,UriKind.Absolute,out var uri)&&uri.Host.Length>0&&uri.Scheme=="https");
    internal static async Task<List<TvEntry>> ReadCatalogAsync(string path,CancellationToken cancel)
    {
        using var file=OpenRead(path);
        var list=new List<TvEntry>();
        await foreach(var entry in JsonSerializer.DeserializeAsyncEnumerable<TvEntry>(file,new JsonSerializerOptions{MaxDepth=32},cancel).ConfigureAwait(false))
        {
            if(list.Count>=MaxEntries||!ValidCached(entry))throw new InvalidDataException("Invalid cached television catalogue.");
            list.Add(entry!);
        }
        if(list.Count==0)throw new InvalidDataException("Empty television catalogue.");
        return list;
    }
    internal static async Task SaveCatalogAsync(string path,List<TvEntry> entries,CancellationToken cancel)
    {
        if(entries.Count==0||entries.Count>MaxEntries||entries.Any(entry=>!ValidCached(entry)))
            throw new InvalidDataException("Invalid television catalogue.");
        string temporary=TempFor(path);
        try
        {
            await using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(file,entries,cancellationToken:cancel).ConfigureAwait(false);
                if(file.Length>MaxBytes)throw new InvalidDataException("Television catalogue size limit.");
                await file.FlushAsync(cancel).ConfigureAwait(false);
            }
            cancel.ThrowIfCancellationRequested();
            Replace(temporary,path);
        }
        finally{DeleteTemp(temporary);}
    }
}

// Read lines incrementally even for a malformed single-line feed. Never
// materialize a line larger than the cap; accept LF, CRLF and CR across buffers.
internal sealed class BoundedLiveLines(TextReader reader,int limit=LiveFeedStorage.MaxLineChars)
{
    private readonly char[] _buffer=new char[8192];
    private int _position,_count;
    private bool _skipLf;
    private bool Fill(CancellationToken cancel)
    {
        if(_position<_count)return true;
        cancel.ThrowIfCancellationRequested();
        _position=0;_count=reader.Read(_buffer,0,_buffer.Length);
        return _count>0;
    }
    internal string? ReadLine(CancellationToken cancel)
    {
        StringBuilder? accumulated=null;
        if(_skipLf)
        {
            _skipLf=false;
            if(Fill(cancel)&&_buffer[_position]=='\n')_position++;
        }
        while(Fill(cancel))
        {
            cancel.ThrowIfCancellationRequested();
            var span=_buffer.AsSpan(_position,_count-_position);
            int separator=span.IndexOfAny('\r','\n');
            int length=separator<0?span.Length:separator;
            if(length>limit-(accumulated?.Length??0))throw new InvalidDataException("Playlist line limit.");
            if(separator>=0)
            {
                _skipLf=span[separator]=='\r';
                _position+=length+1;
                return accumulated==null?new string(span[..length]):accumulated.Append(span[..length]).ToString();
            }
            accumulated??=new StringBuilder();
            accumulated.Append(span);
            _position=_count;
        }
        return accumulated?.ToString();
    }
}
