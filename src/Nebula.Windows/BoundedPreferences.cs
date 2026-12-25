using System.Text.Json;

namespace Nebula.Windows;

// Small preference records should never consume an entire device's RAM.
internal static class BoundedPreferences
{
    internal static T Read<T>(string path,int maxBytes) where T:class
    {
        if(maxBytes<=0)throw new ArgumentOutOfRangeException(nameof(maxBytes));
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Preference file is a reparse point.");
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        if(stream.Length<=0||stream.Length>maxBytes)throw new InvalidDataException("Preference file size limit.");
        return JsonSerializer.Deserialize<T>(stream,new JsonSerializerOptions{MaxDepth=32})??
            throw new InvalidDataException("Preference file has no object.");
    }
}
