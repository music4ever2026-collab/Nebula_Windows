using System.Net;
using System.Text;
using System.Text.Json;

namespace Nebula.Windows;

public sealed record DiscoveryEntry(string Title,string Topic,string Description,string Channel,int DurationSeconds,string Page,string Source,string SourcePage,long Timestamp=0);
public enum DiscoveryDokStatus{Loaded,Cached,Throttled,Failed}
public sealed record DiscoverySearchResult(IReadOnlyList<DiscoveryEntry> Results,bool MediathekFailed,DiscoveryDokStatus DokStatus);

public static class DiscoveryCatalog
{
    public const int MinimumSeconds=1200,MaxQuery=160,MaxSaved=200,MaxJsonBytes=4*1024*1024;
    public const string MediathekName="MediathekViewWeb",DokName="DOKsite / Haus des Dokumentarfilms";
    public const string MediathekHome="https://mediathekviewweb.de/",DokHome="https://doksite.de/de/doku/mediathekenumschau";
    private static readonly string[] Domains=["ardmediathek.de","ard.de","daserste.de","zdf.de","arte.tv","3sat.de","phoenix.de","kika.de","swr.de","br.de","mdr.de","ndr.de","wdr.de","hr.de","rbb-online.de","sr.de","orf.at","srf.ch","dw.com","deutschlandfunk.de","youtube.com","youtu.be","kabeleins.de","zdfheute.de","doksite.de"];
    private static readonly string[] MediaExtensions=[".mp4",".m4v",".m3u8",".mpd",".mp3",".aac",".m4a",".ts",".webm",".mov",".avi",".mkv",".wav"];
    public static bool SafeOriginalPage(string? value)
    {
        if(string.IsNullOrWhiteSpace(value)||value.Length>2048||!Uri.TryCreate(value,UriKind.Absolute,out var uri)||
            uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length!=0||uri.IsLoopback)return false;
        string host=uri.IdnHost;
        return Domains.Any(d=>host.Equals(d,StringComparison.OrdinalIgnoreCase)||host.EndsWith("."+d,StringComparison.OrdinalIgnoreCase))&&
            !MediaExtensions.Contains(Path.GetExtension(uri.AbsolutePath),StringComparer.OrdinalIgnoreCase);
    }
    private static string Clean(string? value,int max)=>new string((value??"").Where(ch=>!char.IsControl(ch)||ch=='\n'||ch=='\t').Take(max).ToArray()).Trim();
    private static string S(JsonElement e,string key,int max=2048)
    {
        if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty(key,out var v))return "";
        return v.ValueKind is JsonValueKind.String or JsonValueKind.Number?Clean(v.ToString(),max):"";
    }
    private static JsonElement Child(JsonElement e,string name)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(name,out var v)?v:default;
    private static long Number(JsonElement e,string key)=>long.TryParse(S(e,key,24),System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out long n)?n:0;
    private static int Duration(long seconds)=>seconds is >=0 and <=86400?(int)seconds:-1;
    private static string ExactString(JsonElement e,string key,int max)
    {
        if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty(key,out var v)||v.ValueKind!=JsonValueKind.String)return "";
        string? value=v.GetString();return value!=null&&value.Length<=max&&!value.Any(char.IsControl)?value:"";
    }
    private static bool DurationAllowed(int seconds)=>seconds==0||seconds>=MinimumSeconds&&seconds<=86400;
    private static bool ValidId(string id)=>id.Length is >0 and <=20&&id.All(ch=>ch is >= '0' and <= '9');
    public static string DokSourcePage(string id)=>ValidId(id)?"https://doksite.de/api/appmediathekenumschau/mediainfo.json?id="+id:throw new InvalidDataException("DOKsite ID.");
    public static string QueryBody(string query,int offset=0)
    {
        query=query.Trim();if(query.Length is <1 or >MaxQuery||offset<0||offset>400)throw new ArgumentOutOfRangeException();
        return JsonSerializer.Serialize(new{queries=new[]{new{fields=new[]{"title","topic","description","channel"},query}},
            sortBy="timestamp",sortOrder="desc",future=false,offset,size=40,duration_min=MinimumSeconds});
    }
    private static JsonDocument ReadJson(string json)
    {
        if(json.Length==0||json.Length>MaxJsonBytes)throw new InvalidDataException("Discovery JSON limit.");
        return JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=24});
    }
    public static IReadOnlyList<DiscoveryEntry> ParseMediathek(string json)
    {
        using var doc=ReadJson(json);var payload=Child(doc.RootElement,"result");
        var rows=Child(payload,"results");
        if(rows.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("MediathekViewWeb response schema.");
        var result=new List<DiscoveryEntry>();
        foreach(var row in rows.EnumerateArray().Take(40))
        {
            string title=S(row,"title",200),channel=S(row,"channel",100),page=ExactString(row,"url_website",2048);
            int seconds=Duration(Number(row,"duration"));
            if(title.Length==0||!SafeOriginalPage(page)||!DurationAllowed(seconds)||channel.EndsWith(".FR",StringComparison.OrdinalIgnoreCase))continue;
            result.Add(new(title,S(row,"topic",150),S(row,"description",700),channel,seconds,page,MediathekName,MediathekHome,Number(row,"timestamp")));
        }
        return result;
    }
    public static IReadOnlyList<DiscoveryEntry> ParseDok(string json)
    {
        using var doc=ReadJson(json);var root=doc.RootElement;
        var error=Child(root,"error");
        if(error.ValueKind!=JsonValueKind.Object||Number(error,"id")!=0)throw new InvalidDataException("DOKsite API error.");
        var rows=Child(root,"result");
        if(rows.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("DOKsite response schema.");
        var result=new List<DiscoveryEntry>();
        foreach(var row in rows.EnumerateArray().Take(100))
        {
            string id=ExactString(row,"guid",20),title=S(row,"title",200),page=ExactString(Child(row,"href"),"url",2048);
            string sender=S(Child(row,"sender"),"name",100),mediathek=S(Child(row,"mediathek"),"name",100);
            int seconds=Duration(Number(Child(row,"duration"),"sec"));
            if(!ValidId(id)||title.Length==0||!SafeOriginalPage(page)||!DurationAllowed(seconds))continue;
            result.Add(new(title,mediathek,S(row,"description",700),sender,seconds,page,DokName,DokSourcePage(id)));
        }
        return result;
    }
    public static IReadOnlyList<DiscoveryEntry> Merge(IEnumerable<DiscoveryEntry> mv,IEnumerable<DiscoveryEntry> dok)
    {
        var entries=new Dictionary<string,DiscoveryEntry>(StringComparer.Ordinal);
        foreach(var entry in mv.Concat(dok))
        {
            if(!Valid(entry))continue;
            var key=new Uri(entry.Page).AbsoluteUri;
            if(!entries.ContainsKey(key)||entry.Source==DokName)entries[key]=entry;
        }
        return entries.Values.ToArray();
    }
    public static bool Valid(DiscoveryEntry e)
    {
        if(e.Title==null||e.Title.Length is <1 or >200||e.Topic==null||e.Topic.Length>150||e.Channel==null||e.Channel.Length>100||
            e.Description==null||e.Description.Length>700||!DurationAllowed(e.DurationSeconds)||!SafeOriginalPage(e.Page))return false;
        if(e.Source==MediathekName)return e.SourcePage==MediathekHome;
        if(e.Source!=DokName||!Uri.TryCreate(e.SourcePage,UriKind.Absolute,out var source))return false;
        const string prefix="?id=";
        return source.Query.StartsWith(prefix,StringComparison.Ordinal)&&ValidId(source.Query[prefix.Length..])&&
            e.SourcePage==DokSourcePage(source.Query[prefix.Length..]);
    }
    public static DiscoveryEntry Remember(DiscoveryEntry entry)=>Valid(entry)?entry with{Description=""}:throw new InvalidDataException("Invalid Discovery bookmark.");
    public static List<DiscoveryEntry> ReadSaved(string path)
    {
        if(!File.Exists(path))return [];
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<=0||stream.Length>1024*1024)throw new InvalidDataException("Discovery saved list size.");
        var result=JsonSerializer.Deserialize<List<DiscoveryEntry>>(stream)??throw new InvalidDataException("Invalid saved list.");
        if(result.Count>MaxSaved||result.Any(e=>e==null||!Valid(e)))throw new InvalidDataException("Invalid saved entry.");
        return result.Select(Remember).DistinctBy(e=>new Uri(e.Page).AbsoluteUri,StringComparer.Ordinal).ToList();
    }
    public static void Save(string path,List<DiscoveryEntry> items)
    {
        if(items.Count>MaxSaved||items.Any(e=>!Valid(e)))throw new InvalidDataException("Invalid saved list.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";bool owned=false;
        try
        {
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,items.Select(Remember).ToList());output.Flush(true);}
            File.Move(temporary,path,true);owned=false;
        }
        finally{if(owned)File.Delete(temporary);}
    }
}

public sealed class DiscoveryRateGate
{
    private readonly string stampPath;
    public static readonly TimeSpan Interval=TimeSpan.FromMinutes(1),Lifetime=TimeSpan.FromMinutes(15);
    private readonly Dictionary<string,(DateTimeOffset Time,IReadOnlyList<DiscoveryEntry> Rows)> cache=new(StringComparer.OrdinalIgnoreCase);
    public DiscoveryRateGate(string path)=>stampPath=path;
    public static bool CanRequest(DateTimeOffset last,DateTimeOffset now)=>now>=last&&now-last>=Interval;
    public IReadOnlyList<DiscoveryEntry>? Cached(string query,DateTimeOffset now)
    {
        lock(cache)
        {
            if(cache.TryGetValue(query,out var item)&&now>=item.Time&&now-item.Time<Lifetime)return item.Rows;
            return null;
        }
    }
    public void Store(string query,DateTimeOffset now,IReadOnlyList<DiscoveryEntry> rows)
    {
        lock(cache)
        {
            cache[query]=(now,rows);
            while(cache.Count>12)cache.Remove(cache.OrderBy(kv=>kv.Value.Time).First().Key);
        }
    }
    // A small cross-instance exclusive stamp enforces the site's one-request/
    // minute rule even if the user restarts NEBULA. No search terms on disk.
    public bool TryReserve(DateTimeOffset now)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(stampPath)!);
            using var file=new FileStream(stampPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            if(file.Length>64)return false;
            if(file.Length>0)
            {
                byte[] bytes=new byte[(int)file.Length];file.ReadExactly(bytes);
                if(!long.TryParse(Encoding.ASCII.GetString(bytes),out long ticks)||ticks<DateTimeOffset.MinValue.UtcTicks||ticks>DateTimeOffset.MaxValue.UtcTicks)return false;
                if(!CanRequest(new DateTimeOffset(ticks,TimeSpan.Zero),now))return false;
            }
            byte[] stamp=Encoding.ASCII.GetBytes(now.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture));
            file.Position=0;file.SetLength(0);file.Write(stamp);file.Flush(true);return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
}

public sealed class DiscoveryRepository
{
    private static readonly HttpClient Http=new(new HttpClientHandler
    {AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate})
    {Timeout=TimeSpan.FromSeconds(25)};
    private readonly DiscoveryRateGate dok;
    public DiscoveryRepository(string stampPath)=>dok=new DiscoveryRateGate(stampPath);
    public bool AllowDokDetails(DateTimeOffset now)=>dok.TryReserve(now);
    private static async Task<string> RequestAsync(HttpRequestMessage request,CancellationToken cancel)
    {
        request.Headers.UserAgent.ParseAdd("NEBULA-Discovery/1.0");request.Headers.Accept.ParseAdd("application/json");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);timeout.CancelAfter(TimeSpan.FromSeconds(25));
        using var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
        if(!response.IsSuccessStatusCode||response.Content.Headers.ContentLength>DiscoveryCatalog.MaxJsonBytes||
            response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() is not ("application/json" or "text/json" or "text/plain"))
            throw new InvalidDataException("Discovery metadata response.");
        using var input=await response.Content.ReadAsStreamAsync(timeout.Token);using var output=new MemoryStream();
        byte[] buffer=new byte[32*1024];int count;
        while((count=await input.ReadAsync(buffer.AsMemory(),timeout.Token))>0)
        {
            if(output.Length+count>DiscoveryCatalog.MaxJsonBytes)throw new InvalidDataException("Discovery response limit.");
            await output.WriteAsync(buffer.AsMemory(0,count),timeout.Token);
        }
        if(output.Length==0)throw new InvalidDataException("Empty metadata response.");
        return Encoding.UTF8.GetString(output.GetBuffer(),0,(int)output.Length);
    }
    public async Task<DiscoverySearchResult> SearchAsync(string query,CancellationToken cancel)
    {
        query=query.Trim();string body=DiscoveryCatalog.QueryBody(query);
        IReadOnlyList<DiscoveryEntry> mv=[],dr=[];bool mvFailed=false;var status=DiscoveryDokStatus.Throttled;
        try
        {
            using var request=new HttpRequestMessage(HttpMethod.Post,"https://mediathekviewweb.de/api/query")
            {Content=new StringContent(body,Encoding.UTF8,"text/plain")};
            string result=await RequestAsync(request,cancel);
            mv=await Task.Run(()=>DiscoveryCatalog.ParseMediathek(result),cancel);
        }
        catch(OperationCanceledException) when(cancel.IsCancellationRequested){throw;}
        catch(Exception){mvFailed=true;}
        cancel.ThrowIfCancellationRequested();
        var now=DateTimeOffset.UtcNow;
        if(dok.Cached(query,now) is {} cached){dr=cached;status=DiscoveryDokStatus.Cached;}
        else if(dok.TryReserve(now))
        {
            try
            {
                using var request=new HttpRequestMessage(HttpMethod.Get,"https://doksite.de/api/appmediathekenumschau/search.json?q="+Uri.EscapeDataString(query)+"&sort=lastminute&si=0");
                string result=await RequestAsync(request,cancel);
                dr=await Task.Run(()=>DiscoveryCatalog.ParseDok(result),cancel);dok.Store(query,now,dr);status=DiscoveryDokStatus.Loaded;
            }
            catch(OperationCanceledException) when(cancel.IsCancellationRequested){throw;}
            catch(Exception){status=DiscoveryDokStatus.Failed;}
        }
        return new(DiscoveryCatalog.Merge(mv,dr),mvFailed,status);
    }
}
