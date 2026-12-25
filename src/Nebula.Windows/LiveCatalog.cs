using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;

namespace Nebula.Windows;

internal record TvSource(string Url, string Provider);
internal record TvEntry(string Name, string Group, string Id, string Logo, string Type, TvSource[] Sources, bool Radio = false, string Language = "Other");
internal record TvShow(string Channel, DateTimeOffset Start, DateTimeOffset End, string Title, string Description = "", string Category = "", Uri? Image = null, string Source = "FreeEPG DE");

internal static class GuideOrder
{
    internal static List<string> Restore(IEnumerable<string> saved, IEnumerable<string> catalogue)
    {
        var ids = catalogue.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return saved.Where(ids.Contains).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    internal static int Move(List<string> ids, int index, int delta)
    {
        var next = index + delta;
        if (index < 0 || index >= ids.Count || next < 0 || next >= ids.Count) return index;
        (ids[index], ids[next]) = (ids[next], ids[index]);
        return next;
    }
}

internal sealed class TvGuide
{
    internal List<TvShow> Shows { get; } = [];
    private readonly Dictionary<string, string?> _aliases = new(StringComparer.OrdinalIgnoreCase);
    internal Dictionary<string, string> Names { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal static DateTimeOffset Hour(DateTimeOffset now) =>
        DateTimeOffset.FromUnixTimeSeconds(now.ToUnixTimeSeconds() / 3600 * 3600);

    internal static IEnumerable<(TvShow Show, double Start, double Duration)> Timeline(
        IEnumerable<TvShow> shows, DateTimeOffset from)
    {
        double cursor = 0;
        foreach (var show in shows)
        {
            var start = Math.Max(cursor, (show.Start - from).TotalMinutes);
            var end = Math.Min(360, (show.End - from).TotalMinutes);
            if (end <= start) continue;
            yield return (show, start, end - start);
            cursor = end;
        }
    }

    internal HashSet<string> Missing(DateTimeOffset now)
    {
        var end = Hour(now).AddHours(6);
        var cursors = Names.Keys.ToDictionary(id => id, _ => now, StringComparer.OrdinalIgnoreCase);
        foreach (var show in Shows)
            if (cursors.TryGetValue(show.Channel, out var cursor) && show.Start <= cursor && show.End > cursor)
                cursors[show.Channel] = show.End;
        return cursors.Where(pair => pair.Value < end).Select(pair => pair.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    internal void Supplement(TvGuide extra, string source, DateTimeOffset now)
    {
        var missing = Missing(now);
        var existing = Shows.GroupBy(s => s.Channel, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        foreach (var show in extra.Shows)
        {
            var id = show.Channel;
            if (source == "FreeEPG AT")
            {
                if (id != "PULS24.at") continue;
                id = "575368";
            }
            else if (source == "Broadcast Atlas" && !missing.Contains(id))
                id = Regex.Replace(id, @"(?<=\.de)@(SD|HD|FHD|UHD)$", "", RegexOptions.IgnoreCase);
            if (!missing.Contains(id) || show.End <= Hour(now) || show.End <= show.Start) continue;
            if (!existing.TryGetValue(id, out var list)) existing[id] = list = [];
            if (list.Any(s => s.Start < show.End && show.Start < s.End)) continue;
            var candidate = show with { Channel = id, Source = source.Length == 0 ? show.Source : source };
            list.Add(candidate);
            Shows.Add(candidate);
        }
        Shows.Sort((a, b) => a.Start.CompareTo(b.Start));
    }

    private readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);

    private static string Key(string value) => string.Concat(Regex.Replace(value,
        @"^(DE\s*-\s*)|\s+(UHD|HD|SD)$", "", RegexOptions.IgnoreCase).Where(char.IsLetterOrDigit));

    internal void Register(string id, string name)
    {
        _ids.Add(id);
        if (name.Length == 0) return;
        Names[id] = name;
        var key = Key(name);
        if (key.Length == 0) return;
        if (_aliases.TryGetValue(key, out var previous) && previous != id) _aliases[key] = null;
        else _aliases[key] = id;
    }

    internal string? Resolve(TvEntry item)
    {
        if (_ids.Contains(item.Id)) return item.Id;
        var id = item.Id.Split('@')[0];
        return _ids.Contains(id) ? id : _aliases.GetValueOrDefault(Key(item.Name));
    }
}

internal static class LiveCatalog
{
    internal static readonly (string Provider, string Url)[] Feeds =
    [
        ("Broadcast Atlas", "https://broadcastatlas.com/data/playlists/DE.m3u"),
        ("M3U Player Pro", "https://m3uplayerpro.com/free-streams/de/playlist.m3u")
    ];

    private static readonly Regex Attribute = new(@"([\w-]+)\s*=\s*""([^""]*)""",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);

    internal static List<TvEntry> Parse(string content, string provider)
    {
        using var reader=new StringReader(content);
        return Parse(reader,provider,CancellationToken.None);
    }

    internal static List<TvEntry> Parse(TextReader reader,string provider,CancellationToken token)
    {
        var entries=new List<TvEntry>();
        var lines=new BoundedLiveLines(reader);
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string Field(string key) => metadata.GetValueOrDefault(key, "");
        string name = "";
        while (lines.ReadLine(token) is { } raw)
        {
            var line = raw.Trim().TrimStart('\uFEFF').Trim();
            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                metadata.Clear();
                bool quoted = false;
                int comma = 0;
                for (; comma < line.Length; comma++)
                {
                    if (line[comma] == '"') quoted = !quoted;
                    if (!quoted && line[comma] == ',') break;
                }
                name = comma < line.Length ? line[(comma + 1)..].Trim() : "";
                foreach (Match match in Attribute.Matches(line[..comma]))
                    metadata[match.Groups[1].Value] = match.Groups[2].Value.Trim();
            }
            else if (line.StartsWith("#EXTGRP:", StringComparison.OrdinalIgnoreCase))
                metadata["group-title"] = line[8..].Trim();
            else if (Uri.TryCreate(line, UriKind.Absolute, out var uri)
                     && uri.Scheme is "http" or "https" or "rtsp" && uri.Host.Length > 0)
            {
                if (name.Length == 0) name = Path.GetFileName(uri.AbsolutePath.TrimEnd('/'));
                if(entries.Count>=LiveFeedStorage.MaxEntries)throw new InvalidDataException("Playlist entry limit.");
                entries.Add(new(name.Length == 0 ? uri.Host : name, Field("group-title"),
                    Field("tvg-id"), Field("tvg-logo"), Field("tvg-type"), [new(line, provider)]));
                metadata.Clear();
                name = "";
            }
        }
        if (entries.Count == 0) throw new InvalidDataException();
        return entries;
    }

    private static bool IsRadio(TvEntry item)
    {
        var type = item.Type.ToLowerInvariant();
        if (type is "radio" or "audio" or "webradio") return true;
        if (type is "tv" or "television" or "video") return false;
        var description = $"{item.Name} {item.Group} {item.Id}".ToLowerInvariant();
        string[] terms = ["radio","deutschlandfunk","wdr 2","wdr 3","wdr 4","wdr 5",
            "hr info","ndr info","br24","swr1","swr2"];
        return terms.Any(term => description.Contains(term)) ||
            Path.GetExtension(new Uri(item.Sources[0].Url).AbsolutePath).ToLowerInvariant()
                is ".mp3" or ".aac" or ".m4a" or ".ogg" or ".oga" or ".opus" or ".flac" or ".wav" or ".wma" or ".pls";
    }

    // Ordered as in MainActivity.liveTvLanguage. Cache keys, never translated labels.
    private static readonly (string Key, Regex Tokens, string[] Hints)[] Languages =
    [
        ("German", new(@"\b(de|deu|ger|german|deutsch|germany|deutschland)\b", RegexOptions.CultureInvariant), ["ard", "das erste", "zdf", "3sat", "arte", "phoenix", "kika", "ndr", "wdr", "swr", "br fernsehen", "hr fernsehen", "mdr", "rbb", "tagesschau", "welt", "ntv", "rtl", "prosieben", "sat 1", "kabel eins", "vox", "super rtl", "sixx", "servus tv"]),
        ("English", new(@"\b(en|eng|engb|english|uk|gb|us|usa|united kingdom|united states)\b", RegexOptions.CultureInvariant), ["bbc", "itv", "channel 4", "sky news", "cnn", "fox news", "abc news", "cbs", "nbc", "bloomberg", "cnbc", "discovery channel"]),
        ("French", new(@"\b(fr|fra|fre|french|france)\b", RegexOptions.CultureInvariant), ["france 2", "france 3", "tf1", "bfm tv", "cnews"]),
        ("Spanish", new(@"\b(es|spa|spanish|spain|espana)\b", RegexOptions.CultureInvariant), ["rtve", "antena 3", "la sexta", "telecinco"]),
        ("Italian", new(@"\b(it|ita|italian|italy|italia)\b", RegexOptions.CultureInvariant), ["rai 1", "rai 2", "canale 5", "italia 1"]),
        ("Dutch", new(@"\b(nl|nld|dut|dutch|netherlands|nederland)\b", RegexOptions.CultureInvariant), ["npo 1", "npo 2", "rtl nederland"]),
        ("Polish", new(@"\b(pl|pol|polish|poland|polska)\b", RegexOptions.CultureInvariant), []),
        ("Turkish", new(@"\b(tr|tur|turkish|turkey|turkiye)\b", RegexOptions.CultureInvariant), []),
        ("Russian", new(@"\b(ru|rus|russian|russia)\b", RegexOptions.CultureInvariant), []),
        ("Portuguese", new(@"\b(pt|por|portuguese|portugal|br|brazil)\b", RegexOptions.CultureInvariant), []),
        ("Arabic", new(@"\b(ar|ara|arabic|arab)\b", RegexOptions.CultureInvariant), []),
    ];

    private static string LanguageOf(TvEntry item)
    {
        var description = $"{item.Name} {item.Group} {item.Id}".ToLowerInvariant();
        var compact = Regex.Replace(description, "[^a-z0-9]+", " ");
        foreach (var language in Languages)
            if (language.Tokens.IsMatch(compact) || language.Hints.Any(h => description.Contains(h)))
                return language.Key;
        return "Other";
    }

    internal static List<TvEntry> Merge(IEnumerable<TvEntry> entries)
    {
        string[] excluded = ["youtube.com","googlevideo.com","dazn","drm","visit-x","adult"];
        bool Allowed(TvEntry item)
        {
            var url = item.Sources[0].Url;
            var text = $"{item.Name} {url}".ToLowerInvariant();
            return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                && !excluded.Any(term => text.Contains(term));
        }
        return entries.Where(Allowed)
            .Select(item => item with { Radio = IsRadio(item) })
            .GroupBy(item => (item.Radio ? "radio:" : "tv:") +
                (item.Id.Length > 0 ? item.Id : string.Concat(item.Name.Where(char.IsLetterOrDigit))),
                StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First() with
            {
                Language = group.First().Radio ? "Other" : LanguageOf(group.First()),
                Sources = group.SelectMany(c => c.Sources)
                    .GroupBy(s => s.Url, StringComparer.OrdinalIgnoreCase)
                    .Select(g => new TvSource(g.First().Url, string.Join(" + ", g.Select(s => s.Provider).Distinct())))
                    .ToArray()
            }).ToList();
    }

    private static bool ReadTime(string? raw, out DateTimeOffset time)
    {
        time = default;
        if (raw is null) return false;
        var text = raw.Trim();
        if (text.Length == 14) text += " +0000";
        if (text.Length == 20) text = text.Insert(18, ":");
        return DateTimeOffset.TryParseExact(text, "yyyyMMddHHmmss zzz", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out time);
    }

    internal static TvGuide Guide(byte[] bytes, DateTimeOffset now, CancellationToken token)
    {
        using var input=new MemoryStream(bytes);
        return Guide(input,now,token);
    }

    internal static TvGuide Guide(Stream input,DateTimeOffset now,CancellationToken token)
    {
        if(!input.CanSeek)throw new ArgumentException("Seekable guide input required.");
        long startPosition=input.Position;
        bool compressed=input.ReadByte()==0x1f&&input.ReadByte()==0x8b;
        input.Position=startPosition;
        using var gzip=compressed?new GZipStream(input,CompressionMode.Decompress,leaveOpen:true):null;
        using var xml = XmlReader.Create((Stream?)gzip ?? input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = 300_000_000
        });
        var guide = new TvGuide();
        while (xml.Read())
        {
            token.ThrowIfCancellationRequested();
            if (xml.NodeType != XmlNodeType.Element) continue;
            if (xml.LocalName == "channel" && xml.GetAttribute("id") is { Length: > 0 } channel)
            {
                using var details = xml.ReadSubtree();
                if (details.ReadToFollowing("display-name"))
                    guide.Register(channel, details.ReadElementContentAsString());
                continue;
            }
            if (xml.LocalName != "programme") continue;
            if (xml.GetAttribute("channel") is not { Length: > 0 } id ||
                !ReadTime(xml.GetAttribute("start"), out var start) ||
                !ReadTime(xml.GetAttribute("stop"), out var end) ||
                end <= TvGuide.Hour(now) || end <= start || start > now.AddHours(24)) continue;
            using var subtree = xml.ReadSubtree();
            Uri? image = null;
            string title = "", description = "", category = "";
            subtree.Read();
            while (!subtree.EOF)
            {
                if (subtree.NodeType == XmlNodeType.Element && subtree.Depth == 1)
                {
                    if (subtree.LocalName == "icon" && image == null &&
                        Uri.TryCreate(subtree.GetAttribute("src"), UriKind.Absolute, out var icon) &&
                        icon.Scheme == "https" && icon.UserInfo.Length == 0 && !icon.IsLoopback)
                        image = icon;
                    if (subtree.LocalName == "title" && title.Length == 0)
                    {
                        title = subtree.ReadElementContentAsString().Trim();
                        continue;
                    }
                    if (subtree.LocalName == "desc" && description.Length == 0)
                    {
                        description = subtree.ReadElementContentAsString().Trim();
                        continue;
                    }
                    if (subtree.LocalName == "category" && category.Length == 0)
                    {
                        category = subtree.ReadElementContentAsString().Trim();
                        continue;
                    }
                }
                subtree.Read();
            }
            if (title.Length == 0) continue;
            guide.Register(id, "");
            guide.Shows.Add(new(id, start, end, title, description, category, image));
        }
        guide.Shows.Sort((a, b) => a.Start.CompareTo(b.Start));
        return guide;
    }
}
