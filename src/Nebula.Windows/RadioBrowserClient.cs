using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nebula.Windows;

internal sealed class RadioStation
{
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string Bitrate { get; set; } = string.Empty;
    public string StationUuid { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string Favicon { get; set; } = string.Empty;
}

internal static class RadioBrowserClient
{
    internal const int MaxResponseBytes=2*1024*1024,MaxResults=60,MaxTerm=512;
    private static readonly HttpClient Http=new(new SocketsHttpHandler
    {
        ConnectTimeout=TimeSpan.FromSeconds(5),MaxResponseHeadersLength=32,
        MaxConnectionsPerServer=1,MaxAutomaticRedirections=3,MaxResponseDrainSize=0
    }){Timeout=Timeout.InfiniteTimeSpan};
    private static readonly JsonSerializerOptions Options=new(){PropertyNameCaseInsensitive=true,MaxDepth=32};

    internal static string SearchPath(string term)
    {
        if(string.IsNullOrWhiteSpace(term)||term.Length>MaxTerm)throw new ArgumentException("Radio search term limit.");
        return "/json/stations/search?name="+Uri.EscapeDataString(term)+"&limit=60&hidebroken=true&order=clickcount&reverse=true";
    }

    internal static string[] Endpoints(IEnumerable<string> hosts)
    {
        var discovered=hosts.Select(s=>s.Trim().TrimEnd('.').ToLowerInvariant())
            .Where(s=>s.EndsWith(".api.radio-browser.info",StringComparison.Ordinal)
                &&Uri.CheckHostName(s)==UriHostNameType.Dns)
            .Select(s=>"https://"+s).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(_=>Guid.NewGuid()).Take(2);
        return discovered.Append("https://de1.api.radio-browser.info")
            .Append("https://all.api.radio-browser.info").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private static async Task<string[]> DiscoverAsync(CancellationToken cancel)
    {
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        budget.CancelAfter(TimeSpan.FromSeconds(4));
        var hosts=new List<string>();
        try
        {
            var addresses=await Dns.GetHostAddressesAsync("all.api.radio-browser.info",budget.Token).ConfigureAwait(false);
            foreach(var address in addresses.Take(6))
            {
                try
                {
                    var host=await Dns.GetHostEntryAsync(address.ToString(),budget.Token).ConfigureAwait(false);
                    hosts.Add(host.HostName);
                }
                catch(SocketException){}
            }
        }
        catch(SocketException){}
        catch(OperationCanceledException) when(!cancel.IsCancellationRequested){}
        cancel.ThrowIfCancellationRequested();
        return Endpoints(hosts);
    }

    // One bounded response per mirror. Caller holds the single search lease;
    // cancellation is propagated to DNS, response headers, body and parsing.
    internal static async Task<List<RadioStation>?> SearchAsync(string term,CancellationToken cancel)
    {
        string path=SearchPath(term);
        using var total=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        total.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            var endpoints=await DiscoverAsync(total.Token).ConfigureAwait(false);
            foreach(var endpoint in endpoints)
            {
                using var attempt=CancellationTokenSource.CreateLinkedTokenSource(total.Token);
                attempt.CancelAfter(TimeSpan.FromSeconds(6));
                try
                {
                    using var request=new HttpRequestMessage(HttpMethod.Get,endpoint+path);
                    request.Headers.UserAgent.ParseAdd("NEBULA-Stream/1.0 (Windows)");
                    request.Headers.Accept.ParseAdd("application/json");
                    using var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,attempt.Token).ConfigureAwait(false);
                    if(!response.IsSuccessStatusCode)continue;
                    return await ReadPageAsync(response.Content,attempt.Token).ConfigureAwait(false);
                }
                catch(OperationCanceledException) when(!total.IsCancellationRequested){}
                catch(Exception ex) when(ex is HttpRequestException or JsonException or IOException or InvalidDataException or InvalidOperationException or SocketException){}
                total.Token.ThrowIfCancellationRequested();
            }
        }
        catch(OperationCanceledException) when(!cancel.IsCancellationRequested){}
        cancel.ThrowIfCancellationRequested();
        return null;
    }

    internal static async Task<List<RadioStation>> ReadPageAsync(HttpContent content,CancellationToken cancel)
    {
        if(content.Headers.ContentLength is >MaxResponseBytes)throw new InvalidDataException("Radio response size limit.");
        using var buffer=new MemoryStream();
        await using var stream=await content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        var chunk=new byte[16384];
        while(true)
        {
            int read=await stream.ReadAsync(chunk.AsMemory(),cancel).ConfigureAwait(false);
            if(read==0)break;
            if(buffer.Length+read>MaxResponseBytes)throw new InvalidDataException("Radio response size limit.");
            buffer.Write(chunk,0,read);
        }
        buffer.Position=0;
        using var document=await JsonDocument.ParseAsync(buffer,new JsonDocumentOptions{MaxDepth=32},cancel).ConfigureAwait(false);
        if(document.RootElement.ValueKind!=JsonValueKind.Array)throw new JsonException("Radio response must be an array.");
        var items=new List<RadioStation>(Math.Min(document.RootElement.GetArrayLength(),MaxResults));
        foreach(var element in document.RootElement.EnumerateArray().Take(MaxResults))
        {
            cancel.ThrowIfCancellationRequested();
            var station=element.Deserialize<BrowserStation>(Options);
            if(station==null)continue;
            var address=string.IsNullOrWhiteSpace(station.UrlResolved)?station.Url:station.UrlResolved;
            if(address==null||address.Length>4096||!Uri.TryCreate(address,UriKind.Absolute,out var uri)||
                uri.Scheme is not ("http" or "https"))continue;
            items.Add(new RadioStation
            {
                Name=string.IsNullOrWhiteSpace(station.Name)?uri.Host:Text(station.Name.Trim(),1000),
                Url=uri.ToString(),Country=Text(station.Country,200),
                Bitrate=station.Bitrate>0?$"{station.Bitrate} kbps":string.Empty,
                StationUuid=Text(station.StationUuid,200),Language=Text(station.Language,1000),
                Tags=Text(station.Tags,4000),Favicon=Text(station.Favicon,4096)
            });
        }
        return items;
    }
    private static string Text(string? value,int max)=>value==null?"":value.Length>max?value[..max]:value;

    private sealed class BrowserStation
    {
        [JsonPropertyName("name")]public string? Name{get;set;}
        [JsonPropertyName("url")]public string? Url{get;set;}
        [JsonPropertyName("url_resolved")]public string? UrlResolved{get;set;}
        [JsonPropertyName("country")]public string? Country{get;set;}
        [JsonPropertyName("bitrate")]public int Bitrate{get;set;}
        [JsonPropertyName("stationuuid")]public string? StationUuid{get;set;}
        [JsonPropertyName("language")]public string? Language{get;set;}
        [JsonPropertyName("tags")]public string? Tags{get;set;}
        [JsonPropertyName("favicon")]public string? Favicon{get;set;}
    }
}
