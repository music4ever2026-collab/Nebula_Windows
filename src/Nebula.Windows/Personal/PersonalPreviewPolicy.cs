namespace Nebula.Windows.Personal;

internal enum PersonalPreviewKind { None,Image,Video,Audio }

internal static class PersonalPreviewPolicy
{
    internal const long MaxImageBytes=64L*1024*1024;
    internal const ulong MaxPixels=24_000_000;
    internal const int PreviewEdge=960;

    // Only local, self-contained media formats. In particular no playlists,
    // HTML, vector images, shortcuts, or URI-based media sources.
    internal static (PersonalPreviewKind Kind,string Mime) Format(string name)=>Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => (PersonalPreviewKind.Image,"image/jpeg"),
        ".png" => (PersonalPreviewKind.Image,"image/png"),
        ".bmp" => (PersonalPreviewKind.Image,"image/bmp"),
        ".gif" => (PersonalPreviewKind.Image,"image/gif"),
        ".webp" => (PersonalPreviewKind.Image,"image/webp"),
        ".tif" or ".tiff" => (PersonalPreviewKind.Image,"image/tiff"),
        ".heic" => (PersonalPreviewKind.Image,"image/heic"),
        ".mp4" or ".m4v" => (PersonalPreviewKind.Video,"video/mp4"),
        ".mov" => (PersonalPreviewKind.Video,"video/quicktime"),
        ".avi" => (PersonalPreviewKind.Video,"video/x-msvideo"),
        ".mkv" => (PersonalPreviewKind.Video,"video/x-matroska"),
        ".webm" => (PersonalPreviewKind.Video,"video/webm"),
        ".wmv" => (PersonalPreviewKind.Video,"video/x-ms-wmv"),
        ".mpg" or ".mpeg" => (PersonalPreviewKind.Video,"video/mpeg"),
        ".mp3" => (PersonalPreviewKind.Audio,"audio/mpeg"),
        ".wav" => (PersonalPreviewKind.Audio,"audio/wav"),
        ".flac" => (PersonalPreviewKind.Audio,"audio/flac"),
        ".m4a" or ".aac" => (PersonalPreviewKind.Audio,"audio/mp4"),
        ".ogg" or ".opus" => (PersonalPreviewKind.Audio,"audio/ogg"),
        ".wma" => (PersonalPreviewKind.Audio,"audio/x-ms-wma"),
        _ => (PersonalPreviewKind.None,"")
    };
    internal static bool ImageBytesAllowed(long bytes)=>bytes>0&&bytes<=MaxImageBytes;
    internal static bool TryDimensions(uint width,uint height,out uint scaledWidth,out uint scaledHeight)
    {
        scaledWidth=scaledHeight=0;
        if(width==0||height==0||(ulong)width*height>MaxPixels)return false;
        var edge=Math.Max(width,height);
        double factor=Math.Min(1d,(double)PreviewEdge/edge);
        scaledWidth=Math.Max(1u,(uint)Math.Round(width*factor));
        scaledHeight=Math.Max(1u,(uint)Math.Round(height*factor));
        return true;
    }
    internal static TimeSpan ThumbnailTime(TimeSpan duration)=>duration<=TimeSpan.Zero?TimeSpan.Zero:
        TimeSpan.FromTicks(Math.Min(TimeSpan.FromSeconds(2).Ticks,duration.Ticks/4));
}
