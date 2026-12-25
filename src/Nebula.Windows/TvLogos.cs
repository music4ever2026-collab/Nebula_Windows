using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Nebula.Windows;

internal static class TvLogos
{
    // Same pinned tree as Nebula2026/vendor/tvlogos. Never follow arbitrary playlist image URLs.
    private const string Root = "https://raw.githubusercontent.com/cytec/tvlogos/1efbd36968705eeee28b8a2b317b0322adcf4617/";
    internal static readonly string[] Files = """
        13th-street-universal.png
        13th-street.png
        3sat-hd.png
        3sat.png
        amazon-instant-video.png
        amazon.png
        animax.png
        anixe-hd.png
        anixe-sd.png
        apple_tv.png
        ard-plus.png
        ard.png
        arte-hd.png
        arte.png
        axn.png
        axn_black.png
        axn_white.png
        bbc.png
        bibel-tv.png
        br-alpha.png
        br.png
        clipfish.png
        cnbc.png
        cnn.png
        comedy-central.png
        crunchyroll.png
        das-erste-hd.png
        das-erste.png
        das-vierte.png
        deluxe-music.png
        discovery-channel.png
        disney+.png
        disney-channel.png
        disney-cinemagic.png
        disney-junior.png
        disney-xd.png
        dmax-hd.png
        dmax.png
        e-entertainment-television.png
        einsfestival-hd.png
        einsfestival.png
        einsplus.png
        euronews.png
        eurosport-hd.png
        eurosport.png
        fox-channel.png
        fox.png
        freevee.png
        glitz.png
        hbo-max.png
        heimatkanal.png
        history.png
        hr.png
        im1.png
        joiz.png
        joyn.png
        junior.png
        kabel-eins-classics.png
        kabel-eins-hd.png
        kabel-eins.png
        kika-hd.png
        kika.png
        magenta-tv.png
        maxdome.png
        mdr.png
        mgm.png
        motorvision-tv.png
        mtv.png
        n-tv.png
        n24-hd.png
        n24.png
        nat-geo-wild.png
        nat-geo.png
        national-georaphic-channel.png
        nbc.png
        ndr-hd.png
        ndr.png
        neo-kika.png
        netflix.png
        nick-comedy.png
        nickelodeon.png
        nicktoons.png
        one.png
        orf-eins.png
        paramount+.png
        phoenix-hd.png
        phoenix.png
        pluto-tv.png
        premiere.png
        prime-video.png
        pro7-hd.png
        pro7-maxx.png
        pro7.png
        prosieben-fun.png
        prosieben.png
        puls4.png
        radio-bremen-tv.png
        rbb.png
        regio-tv.png
        rtl+.png
        rtl-crime-hd.png
        rtl-crime.png
        rtl-hd.png
        rtl-living-hd.png
        rtl-living.png
        rtl-nitro.png
        rtl-passion-hd.png
        rtl-passion.png
        rtl.png
        rtl2-hd.png
        rtl2.png
        sat.1-emotions.png
        sat.1-gold.png
        sat.1-hd.png
        sat.1.png
        servustv-hd.png
        servustv.png
        set.png
        sixx-hd.png
        sixx.png
        sky-1.png
        sky-action.png
        sky-atlantic-hd.png
        sky-atlantic.png
        sky-bundesliga.png
        sky-cinema-+1.png
        sky-cinema-+24.png
        sky-cinema-family.png
        sky-cinema.png
        sky-comedy.png
        sky-crime.png
        sky-emotion.png
        sky-hits.png
        sky-krimi.png
        sky-nostalgie.png
        sky-one-hd.png
        sky-one.png
        sky-sci-fi.png
        sky-select.png
        sky-sport-austria.png
        sky-sport-news-hd.png
        sky-sport-news.png
        sky-sport1.png
        sky-sport2.png
        sky-star-wars-hd.png
        sky.png
        sony-channel.png
        sony_axn.png
        spiegel-geschichte.png
        sport1-hd.png
        sport1.png
        sr.png
        srf-zwei.png
        super-rtl-hd.png
        super-rtl.png
        swr-hd.png
        swr.png
        syfy.png
        tagesschau24.png
        tele-5-hd.png
        tele-5.png
        tlc.png
        tnt-comedy.png
        tnt-glitz.png
        tnt-serie.png
        tv-now.png
        tving.png
        universal-channel.png
        universal-tv.png
        viva-hd.png
        viva.png
        vox-hd.png
        vox.png
        warnertv-comedy.png
        warnertv-film.png
        warnertv-serie.png
        wdr-hd.png
        wdr.png
        wow.png
        youtube-premium.png
        zdf-hd.png
        zdf.kultur-hd.png
        zdf.kultur.png
        zdf.png
        zdfinfo-hd.png
        zdfinfo.png
        zdfneo-hd.png
        zdfneo.png
        """.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static readonly HashSet<string> Available = new(Files, StringComparer.OrdinalIgnoreCase);
    private static string Slug(string text)
    {
        var normalized = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var plain = string.Concat(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
        return Regex.Replace(plain.Replace("&", " and "), "[^a-z0-9]+", "-").Trim('-');
    }

    internal static IEnumerable<string> Keys(string id, string name)
    {
        if (Slug(id).Length > 0) yield return "id:" + Slug(id);
        if (Slug(name).Length > 0) yield return "name:" + Slug(name);
    }

    internal static string? Canonical(string? file)=>file!=null&&Available.TryGetValue(file,out var actual)?actual:null;
    internal static Uri? ImageUri(string? file)=>Canonical(file) is {} actual
        ?new Uri(Root+Uri.EscapeDataString(actual)):null;
    internal static string? Manual(string id,string name,IReadOnlyDictionary<string,string> manual)
    {
        foreach(var key in Keys(id,name))
            if(manual.TryGetValue(key,out var file)&&Canonical(file) is {} actual)return actual;
        return null;
    }

    internal static string? Resolve(string id, string name, string hint, Dictionary<string, string> manual)
    {
        foreach (var key in Keys(id, name))
            if (manual.TryGetValue(key, out var file) && Available.Contains(file)) return file;
        var image = hint.Split('?', '#')[0].Split('/').Last();
        if (Available.TryGetValue(image, out var exact)) return exact;
        foreach (var raw in new[] { id.Split('@')[0].Split('.')[0], name, Path.GetFileNameWithoutExtension(image) })
        {
            var stem = Regex.Replace(Slug(raw), "^(de|germany)-|-(hd|sd|uhd)$", "");
            var alias = stem.Replace("prosieben", "pro7").Replace("pro-sieben", "pro7")
                .Replace("pro-7", "pro7").Replace("sat-1", "sat.1").Replace("rtl-2", "rtl2")
                .Replace("tagesschau-24", "tagesschau24").Replace("zdf-info", "zdfinfo")
                .Replace("zdf-neo", "zdfneo").Replace("daserste", "das-erste");
            foreach (var candidate in new[] { Slug(raw), stem, alias, alias + "-hd" })
                if (Available.TryGetValue(candidate + ".png", out var found)) return found;
        }
        return null;
    }
}


// Search/paging is independent of image loading, and never replaces an explicit choice.
internal sealed class TvLogoGalleryState
{
    internal const int PageSize=9;
    private string[] _matches=TvLogos.Files;
    internal string? Selected {get;private set;}
    internal int Index {get;private set;}
    internal int Count=>_matches.Length;
    internal int Pages=>Math.Max(1,(Count+PageSize-1)/PageSize);
    internal string[] Visible=>_matches.Skip(Index*PageSize).Take(PageSize).ToArray();

    internal TvLogoGalleryState(string? initial)
    {
        Selected=TvLogos.Canonical(initial);
        if(Selected!=null)Index=Array.IndexOf(_matches,Selected)/PageSize;
    }
    internal void Filter(string? query)
    {
        string term=query?.Trim()??"";
        _matches=TvLogos.Files.Where(file=>Path.GetFileNameWithoutExtension(file).Contains(term,StringComparison.OrdinalIgnoreCase)).ToArray();
        Index=0;
    }
    internal void Move(int delta)=>Index=(int)Math.Clamp((long)Index+delta,0,Pages-1);
    internal bool Choose(string? file)
    {
        if(TvLogos.Canonical(file) is not {} actual||!Visible.Contains(actual,StringComparer.Ordinal))return false;
        Selected=actual;return true;
    }
}
