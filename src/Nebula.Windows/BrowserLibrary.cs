using System.Text.Json;

namespace Nebula.Windows;

internal sealed record Bookmark(string Title, string Address)
{
    public override string ToString() => $"{Title}   ·   {Address}";
}

internal static class BrowserLibrary
{
    internal const int Limit = 10;
    internal static Uri? Address(string input)
    {
        var value = input.Trim();
        if (value.Length == 0 || value.Any(char.IsControl)) return null;
        if (!value.Contains("://") && value.Contains('.') && !value.Any(char.IsWhiteSpace))
            value = "https://" + value;
        else if (!value.Contains("://") && !System.Text.RegularExpressions.Regex.IsMatch(value, @"^[a-zA-Z][a-zA-Z0-9+.-]*:"))
            value = "https://www.google.com/search?q=" + Uri.EscapeDataString(value);
        return WebUrl(value) ? new Uri(value) : null;
    }

    internal static bool WebUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var address) &&
        address.Scheme is "http" or "https" && address.Host.Length > 0 && address.UserInfo.Length == 0;

    internal static List<Bookmark> Read(string path)
    {
        if (!File.Exists(path)) return [];
        var saved = JsonSerializer.Deserialize<List<Bookmark>>(File.ReadAllText(path)) ?? [];
        return saved.Where(b => b != null && WebUrl(b.Address)).DistinctBy(b => b.Address).Take(Limit).ToList();
    }

    internal static void Save(string path, List<Bookmark> items)
    {
        if (items.Count > Limit || items.Any(b => !WebUrl(b.Address))) throw new InvalidDataException();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(items));
        File.Move(path + ".tmp", path, true);
    }
}

internal record PageMedia(string Url, int Height, double Duration)
{
    internal string? Kind => !BrowserLibrary.WebUrl(Url) ? null :
        Path.GetExtension(new Uri(Url).AbsolutePath).ToLowerInvariant() switch
        {
            ".m3u8" or ".mpd" => "Stream",
            ".mp4" or ".m4v" or ".webm" or ".mov" or ".ogv" => "Video",
            ".mp3" or ".m4a" or ".aac" or ".ogg" or ".opus" or ".wav" or ".flac" => "Audio",
            _ => null
        };

    internal string Details
    {
        get
        {
            var fields = new List<string>();
            if (Height > 0) fields.Add($"{Height}p");
            if (Duration > 0 && Duration < 8640000)
            {
                var t = TimeSpan.FromSeconds(Duration);
                fields.Add($"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}");
            }
            return string.Join(" · ", fields);
        }
    }
}
