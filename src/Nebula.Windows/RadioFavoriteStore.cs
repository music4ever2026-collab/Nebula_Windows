using System.Text.Json;

namespace Nebula.Windows;

internal static class RadioFavoriteStore
{
    // Match the existing backup limits; never truncate an existing list.
    internal const int MaxBytes=20*1024*1024,MaxCount=10000;
    private static readonly JsonSerializerOptions Options=new(){PropertyNameCaseInsensitive=true,MaxDepth=32};

    private static bool Valid(RadioStation? station)=>station!=null&&station.Name!=null&&
        Uri.TryCreate(station.Url,UriKind.Absolute,out var uri)&&(uri.Scheme is "http" or "https")&&
        station.Country!=null&&station.Bitrate!=null&&station.StationUuid!=null&&station.Language!=null&&station.Tags!=null&&station.Favicon!=null;

    internal static List<RadioStation> Read(string path)
    {
        try
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Radio favorites reparse point.");
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(stream.Length<=0||stream.Length>MaxBytes)throw new InvalidDataException("Radio favorites size limit.");
            var bytes=new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            if(stream.ReadByte()!=-1)throw new InvalidDataException("Radio favorites changed during read.");
            return Decode(bytes);
        }
        catch(FileNotFoundException){return [];}
        catch(DirectoryNotFoundException){return [];}
    }

    internal static List<RadioStation> Decode(ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length>MaxBytes)throw new InvalidDataException("Radio favorites size limit.");
        if(bytes.StartsWith(new byte[]{239,187,191}))bytes=bytes[3..];
        var reader=new Utf8JsonReader(bytes,new JsonReaderOptions{MaxDepth=32});
        if(!reader.Read()||reader.TokenType!=JsonTokenType.StartArray)throw new JsonException("Radio favorites must be an array.");
        var list=new List<RadioStation>();
        while(reader.Read())
        {
            if(reader.TokenType==JsonTokenType.EndArray)
            {
                if(reader.Read())throw new JsonException("Trailing radio favorites data.");
                return list;
            }
            if(list.Count>=MaxCount)throw new InvalidDataException("Radio favorites count limit.");
            var station=JsonSerializer.Deserialize<RadioStation>(ref reader,Options);
            if(!Valid(station))throw new InvalidDataException("Invalid radio favorite.");
            list.Add(station!);
        }
        throw new JsonException("Incomplete radio favorites.");
    }

    internal static void Save(string path,IReadOnlyList<RadioStation> items)
    {
        if(items.Count>MaxCount||items.Any(s=>!Valid(s)))throw new InvalidDataException("Invalid radio favorites.");
        var directory=Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        // Refuse to replace an unexpected reparse point. MainWindow also
        // disables writes if the original list could not be fully loaded.
        try
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Radio favorites reparse point.");
        }
        catch(FileNotFoundException){}
        var temp=Path.Combine(directory,"radio-favorites-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(file,items,Options);
                if(file.Length>MaxBytes)throw new InvalidDataException("Radio favorites size limit.");
                file.Flush(true);
            }
            File.Move(temp,path,true);
        }
        finally{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
