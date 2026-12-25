using System.Text.Json;

namespace Nebula.Windows;

public sealed record LocalVideo(string File, long Bytes, long ModifiedTicks)
{
    public string Name => Path.GetFileName(File);
    public string Folder => Path.GetDirectoryName(File) ?? "";
    public string Details => $"{Bytes / 1048576d:0.##} MiB";
    public override string ToString() => Name;
}

public sealed record VideoResume(string File, long Bytes, long ModifiedTicks, long PositionMs, long UpdatedTicks);
public sealed record VideoSettings(List<string> Roots, List<VideoResume> Positions)
{
    public static VideoSettings Empty() => new([], []);

    public long ResumeAt(LocalVideo video, long durationMs)
    {
        var entry = Positions.FirstOrDefault(p => string.Equals(p.File, video.File, StringComparison.OrdinalIgnoreCase) &&
            p.Bytes == video.Bytes && p.ModifiedTicks == video.ModifiedTicks);
        return entry != null && ResumeValid(entry.PositionMs, durationMs) ? entry.PositionMs : 0;
    }
    public static bool ResumeValid(long positionMs,long durationMs) => positionMs > 5000 && durationMs > 10000 && positionMs < durationMs - 10000;
    public VideoSettings WithPosition(LocalVideo video,long positionMs,long durationMs,long nowTicks)
    {
        var remaining = Positions.Where(p => !string.Equals(p.File,video.File,StringComparison.OrdinalIgnoreCase)).ToList();
        if (ResumeValid(positionMs,durationMs))
            remaining.Add(new(video.File,video.Bytes,video.ModifiedTicks,positionMs,nowTicks));
        return this with { Positions = remaining.OrderByDescending(p => p.UpdatedTicks).Take(512).ToList() };
    }
}

public static class VideoLibrary
{
    private static readonly string[] Extensions = [".mp4",".m4v",".mkv",".avi",".divx",".mov",".wmv",".webm",".mpg",".mpeg",".ts",".m2ts",".3gp",".vob",".flv",".asf"];
    public static IReadOnlyList<string> FileExtensions => Extensions;
    public static bool IsVideo(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static LocalVideo? Inspect(string path)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path) || !IsVideo(path)) return null;
            var file = new FileInfo(path);
            if (!file.Exists || (file.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0) return null;
            return new(file.FullName,file.Length,file.LastWriteTimeUtc.Ticks);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { return null; }
    }

    // External launch is a deliberate action on the same inspected local file.
    // Re-selection is required if the file changed or is a UNC path.
    public static LocalVideo? InspectSameLocal(LocalVideo expected)
    {
        if(expected.File.StartsWith(@"\\",StringComparison.Ordinal))return null;
        return Inspect(expected.File) is {} actual&&
            string.Equals(actual.File,expected.File,StringComparison.OrdinalIgnoreCase)&&
            actual.Bytes==expected.Bytes&&actual.ModifiedTicks==expected.ModifiedTicks?actual:null;
    }

    public static List<string> Roots(IEnumerable<string> roots)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root)) continue;
            try { result.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException) { }
        }
        return result.OrderBy(p => p,StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static List<LocalVideo> Scan(IEnumerable<string> roots,CancellationToken token,out bool limited)
    {
        const int cap=20000;
        var found = new Dictionary<string,LocalVideo>(StringComparer.OrdinalIgnoreCase);
        limited=false;
        var opts = new EnumerationOptions
        {
            RecurseSubdirectories=true,IgnoreInaccessible=true,MaxRecursionDepth=64,
            AttributesToSkip=FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
        };
        foreach (var root in Roots(roots))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var info = new DirectoryInfo(root);
                if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint)!=0) continue;
                foreach (var path in Directory.EnumerateFiles(root,"*",opts))
                {
                    token.ThrowIfCancellationRequested();
                    if (Inspect(path) is not { } video) continue;
                    if (found.ContainsKey(video.File)) continue;
                    if(found.Count==cap){limited=true;return Sort(found.Values);}
                    found.Add(video.File,video);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        }
        return Sort(found.Values);
    }
    private static List<LocalVideo> Sort(IEnumerable<LocalVideo> videos) => videos.OrderBy(v=>v.Folder,StringComparer.OrdinalIgnoreCase)
        .ThenBy(v=>v.Name,StringComparer.OrdinalIgnoreCase).ToList();
    public static List<LocalVideo> Filter(IEnumerable<LocalVideo> videos,string? folder,string? search)
    {
        var query=(search??"").Trim();
        return Sort(videos.Where(v => (string.IsNullOrEmpty(folder)||string.Equals(folder,v.Folder,StringComparison.OrdinalIgnoreCase)) &&
            (query.Length==0||v.Name.Contains(query,StringComparison.OrdinalIgnoreCase)||v.Folder.Contains(query,StringComparison.OrdinalIgnoreCase))));
    }
    public static int MoveIndex(int index,int count,int delta)
    {
        if(index<0||index>=count)return -1;
        var next=(long)index+delta;
        return next>=0&&next<count?(int)next:-1;
    }
    public static VideoSettings Read(string path)
    {
        if(!File.Exists(path))return VideoSettings.Empty();
        var state=JsonSerializer.Deserialize<VideoSettings>(File.ReadAllText(path));
        if(state?.Roots==null||state.Positions==null||state.Positions.Any(p=>p==null||string.IsNullOrWhiteSpace(p.File)))
            throw new InvalidDataException("Invalid video index");
        return state with { Roots=Roots(state.Roots),Positions=state.Positions.Take(512).ToList() };
    }
    public static void Save(string path, VideoSettings state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+".tmp";
        File.WriteAllText(temporary,JsonSerializer.Serialize(state));
        File.Move(temporary,path,true);
    }
}
