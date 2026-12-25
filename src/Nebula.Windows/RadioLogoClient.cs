using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;

namespace Nebula.Windows;

// Directory metadata is untrusted. Only explicit selected-station image URLs
// are eligible; no localhost/private DNS, credentials, proxy or TLS bypass.
internal static class RadioLogoPolicy
{
    internal const int MaxBytes=512*1024;
    internal static Uri? Parse(string? value)
    {
        if(string.IsNullOrWhiteSpace(value)||value.Length>2048||!Uri.TryCreate(value,UriKind.Absolute,out var uri)||
            uri.Scheme is not ("http" or "https")||!uri.IsDefaultPort||uri.UserInfo.Length!=0||uri.IsLoopback)return null;
        try
        {
            string host=uri.IdnHost.Trim('[',']').TrimEnd('.').ToLowerInvariant();
            if(IPAddress.TryParse(host,out var ip))return IsPublic(ip)?uri:null;
            if(uri.HostNameType!=UriHostNameType.Dns||!host.Contains('.')||
                new[]{".local",".localhost",".lan",".home",".internal",".test",".invalid",".onion",".arpa"}.Any(s=>host.EndsWith(s,StringComparison.Ordinal)))return null;
            return uri;
        }
        catch(ArgumentException){return null;}
        catch(UriFormatException){return null;}
    }
    internal static bool IsPublic(IPAddress address)
    {
        if(address.AddressFamily==AddressFamily.InterNetworkV6&&address.ScopeId!=0)return false;
        if(address.IsIPv4MappedToIPv6)return IsPublic(address.MapToIPv4());
        byte[] p=address.GetAddressBytes();
        if(address.AddressFamily==AddressFamily.InterNetwork)
        {
            int a=p[0],b=p[1],c=p[2];
            if(a is 0 or 10 or 127||a>=224||a==100&&b is >=64 and <=127||
                a==169&&b==254||a==172&&b is >=16 and <=31||
                a==192&&(b==168||b==0&&(c==0||c==2)||b==88&&c==99)||
                a==198&&(b is 18 or 19||b==51&&c==100)||a==203&&b==0&&c==113)return false;
            return true;
        }
        // Only ordinary global-unicast IPv6; avoid documentation, transition
        // protocols and scoped/locally routed addresses.
        return address.AddressFamily==AddressFamily.InterNetworkV6&&address.ScopeId==0&&
            (p[0]&0xe0)==0x20&&!(p[0]==0x20&&p[1]==0x01&&(p[2]==0||p[2]==0x0d&&p[3]==0xb8))&&
            !(p[0]==0x20&&p[1]==0x02)&&!(p[0]==0x3f&&p[1]==0xff);
    }
    internal static bool ResolvedPublic(IReadOnlyCollection<IPAddress> addresses)=>
        addresses.Count is >0 and <=16&&addresses.All(IsPublic);
    internal static Uri? Redirect(Uri from,Uri? location)
    {
        if(location==null)return null;
        try
        {
            var next=Parse(new Uri(from,location).AbsoluteUri);
            return from.Scheme=="https"&&next?.Scheme=="http"?null:next;
        }
        catch(UriFormatException){return null;}
    }
    internal static bool AllowsContent(string? type)=>type==null||type=="application/octet-stream"||
        type is "image/png" or "image/jpeg" or "image/gif" or "image/webp" or "image/x-icon" or "image/vnd.microsoft.icon";
    internal static bool IsRaster(ReadOnlySpan<byte> prefix)
    {
        if(prefix.Length<12)return false;
        return prefix[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||
            prefix[0]==255&&prefix[1]==216&&prefix[2]==255||
            prefix[..6].SequenceEqual("GIF87a"u8)||prefix[..6].SequenceEqual("GIF89a"u8)||
            prefix[..4].SequenceEqual("RIFF"u8)&&prefix.Slice(8,4).SequenceEqual("WEBP"u8)||
            prefix[0]==0&&prefix[1]==0&&prefix[2]==1&&prefix[3]==0;
    }
    internal static bool AcceptDimensions(uint w,uint h)=>w>0&&h>0&&w<=4096&&h<=4096&&(ulong)w*h<=4*1024*1024;
}

internal static class RadioLogoClient
{
    private static readonly HttpClient Http=new(new SocketsHttpHandler
    {
        AllowAutoRedirect=false,UseProxy=false,UseCookies=false,
        ConnectTimeout=TimeSpan.FromSeconds(4),MaxResponseHeadersLength=16,
        MaxConnectionsPerServer=1,MaxResponseDrainSize=0,PooledConnectionLifetime=TimeSpan.FromMinutes(2),
        AutomaticDecompression=DecompressionMethods.None,ConnectCallback=ConnectPublicAsync
    }){Timeout=Timeout.InfiniteTimeSpan};

    private static async ValueTask<Stream> ConnectPublicAsync(SocketsHttpConnectionContext context,CancellationToken cancel)
    {
        var endpoint=context.DnsEndPoint;
        if(endpoint.Port is not (80 or 443))throw new HttpRequestException("Non-public logo port.");
        var host=endpoint.Host.Trim('[',']');
        var addresses=IPAddress.TryParse(host,out var direct)?new[]{direct}:await Dns.GetHostAddressesAsync(host,cancel);
        if(!RadioLogoPolicy.ResolvedPublic(addresses))throw new HttpRequestException("Non-public logo endpoint.");
        foreach(var address in addresses.Take(4))
        {
            var socket=new Socket(address.AddressFamily,SocketType.Stream,ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address,endpoint.Port),cancel);
                return new NetworkStream(socket,ownsSocket:true);
            }
            catch(OperationCanceledException){socket.Dispose();throw;}
            catch(SocketException){socket.Dispose();}
            catch{socket.Dispose();throw;}
        }
        throw new HttpRequestException("Logo connection unavailable.");
    }

    internal static async Task<byte[]?> FetchAsync(Uri initial,CancellationToken cancel,bool allowRedirects=true)
    {
        var uri=RadioLogoPolicy.Parse(initial.AbsoluteUri);if(uri==null)return null;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(7));var token=limit.Token;
        for(int hops=0;hops<=2;hops++)
        {
            token.ThrowIfCancellationRequested();
            using var request=new HttpRequestMessage(HttpMethod.Get,uri){Version=HttpVersion.Version11,VersionPolicy=HttpVersionPolicy.RequestVersionExact};
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/*"));
            using var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
            if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                if(!allowRedirects)return null;
                uri=RadioLogoPolicy.Redirect(uri,response.Headers.Location);
                if(uri==null)return null;
                continue;
            }
            if(!response.IsSuccessStatusCode||!RadioLogoPolicy.AllowsContent(response.Content.Headers.ContentType?.MediaType))return null;
            if(response.Content.Headers.ContentLength is long length&&(length<=0||length>RadioLogoPolicy.MaxBytes))return null;
            await using var stream=await response.Content.ReadAsStreamAsync(token);
            return await ReadRasterAsync(stream,token);
        }
        return null;
    }
    internal static async Task<byte[]?> ReadRasterAsync(Stream stream,CancellationToken token)
    {
        using var output=new MemoryStream();
        byte[] buffer=new byte[8192];
        while(true)
        {
            int n=await stream.ReadAsync(buffer.AsMemory(),token);
            if(n==0)break;
            if(output.Length+n>RadioLogoPolicy.MaxBytes)return null;
            output.Write(buffer,0,n);
        }
        return RadioLogoPolicy.IsRaster(output.GetBuffer().AsSpan(0,(int)output.Length))?output.ToArray():null;
    }
}
