using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace Nebula.Windows.Personal;

internal sealed record PersonalCbTag(string Name,int Count)
{
    public string Label=>Count>0?$"{Name} · {Count}":Name;
}
internal sealed record PersonalCbRoom(string Username,int Viewers,string Subject)
{
    public string DisplayName=>(Viewers>0?$"{Username} · {Viewers}":Username)+(Subject.Length>0?"\n"+Subject:"");
}

// User-authorized existing Android API flow, only for public rooms. Requests
// occur on the user's Windows device after explicit 18+ consent and action.
// No fake mobile UA, token rewriting, private access, login, cookies or traces.
internal static class PersonalCbDirectory
{
    internal const int MaxRooms=60,MaxTags=100,MaxBytes=2*1024*1024;
    internal static string[] GenderCodes=>["","f","m","c","t"];
    internal static bool ValidGender(string? code)=>code!=null&&GenderCodes.Contains(code,StringComparer.Ordinal);
    internal static bool ValidUser(string? user)=>user is {Length:>0 and <=64}&&
        user.All(ch=>ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' or '.')&&
        user.Any(char.IsLetterOrDigit)&&user is not ("." or "..");
    internal static bool ValidTag(string? tag)=>tag==null||tag is {Length:>0 and <=80}&&!tag.Any(char.IsControl);
    private static string Text(JsonElement item,string key)=>item.ValueKind==JsonValueKind.Object&&item.TryGetProperty(key,out var node)&&node.ValueKind==JsonValueKind.String?
        node.GetString()??"":"";
    private static int Count(JsonElement item,string key)=>item.ValueKind==JsonValueKind.Object&&item.TryGetProperty(key,out var node)&&node.ValueKind==JsonValueKind.Number&&node.TryGetInt32(out int n)?Math.Clamp(n,0,10000000):0;
    private static JsonDocument Parse(string json)
    {
        if(json.Length>MaxBytes)throw new InvalidDataException("Response limit.");
        return JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=16});
    }
    internal static List<PersonalCbTag> ParseTags(string json)
    {
        using var doc=Parse(json);var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("hashtags",out var array)||array.ValueKind!=JsonValueKind.Array)
            throw new InvalidDataException("Unexpected tag data.");
        List<PersonalCbTag> tags=[];var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in array.EnumerateArray())
        {
            string tag=Text(item,"hashtag").Trim().TrimStart('#');
            if(!ValidTag(tag)||tag.Length==0||!seen.Add(tag))continue;
            tags.Add(new(tag,Count(item,"room_count")));if(tags.Count==MaxTags)break;
        }
        return tags;
    }
    internal static List<PersonalCbRoom> ParseRooms(string json)
    {
        using var doc=Parse(json);var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("rooms",out var array)||array.ValueKind!=JsonValueKind.Array)
            throw new InvalidDataException("Unexpected room data.");
        List<PersonalCbRoom> rooms=[];var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in array.EnumerateArray())
        {
            string user=Text(item,"username").Trim(),status=Text(item,"room_status");
            if(!ValidUser(user)||(status.Length>0&&status!="public")||!seen.Add(user))continue;
            // Plain display text only. No injected markup, image requests,
            // persisted subjects, or room URLs in the directory.
            string raw=Text(item,"subject");if(raw.Length>1024)raw=raw[..1024];
            string subject=System.Text.RegularExpressions.Regex.Replace(WebUtility.HtmlDecode(raw),"<[^>]*>","");
            subject=new string(subject.Where(c=>!char.IsControl(c)).Take(180).ToArray()).Trim();
            rooms.Add(new(user,Count(item,"num_users"),subject));if(rooms.Count==MaxRooms)break;
        }
        return rooms;
    }
    internal static Uri ParsePublicStream(string json)
    {
        using var doc=Parse(json);var root=doc.RootElement;
        if(Text(root,"room_status")!="public")throw new InvalidDataException("Room is not public.");
        string url=Text(root,"url");
        if(!PersonalPlaylistStore.WebUri(url,out var uri)||uri.Scheme!="https"||!uri.IsDefaultPort)
            throw new InvalidDataException("Public stream unavailable.");
        return uri; // keep the provider's delivered URI unchanged
    }

    private static string TagsAddress(string gender)
    {
        if(!ValidGender(gender))throw new InvalidDataException();
        return "https://chaturbate.com/api/ts/hashtags/tag-table-data/?g="+Uri.EscapeDataString(gender)+"&page=1&limit=100&sort=ht";
    }
    private static string RoomsAddress(string gender,string? tag)
    {
        if(!ValidGender(gender)||!ValidTag(tag))throw new InvalidDataException();
        string address="https://chaturbate.com/api/ts/roomlist/room-list/?enable_recommendations=false&limit=60&offset=0";
        if(gender.Length>0)address+="&genders="+Uri.EscapeDataString(gender);
        if(tag!=null)address+="&hashtags="+Uri.EscapeDataString(tag);
        return address;
    }
    private static async Task<string> RequestAsync(HttpRequestMessage request,CancellationToken cancel)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(18));var token=timeout.Token;
        using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,
            AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate};
        using var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(18)};
        request.Headers.UserAgent.ParseAdd("NebulaStream/1.0 (Windows)");
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Referrer=new Uri("https://chaturbate.com/");
        request.Headers.TryAddWithoutValidation("X-Requested-With","XMLHttpRequest");
        using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        // No retries or alternate routes when service refuses the request.
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength is >MaxBytes)throw new InvalidDataException("Response limit.");
        await using var input=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var memory=new MemoryStream();var buffer=new byte[32768];
        while(true)
        {
            int read=await input.ReadAsync(buffer.AsMemory(),token).ConfigureAwait(false);
            if(read==0)break;if(read>MaxBytes-memory.Length)throw new InvalidDataException("Response limit.");memory.Write(buffer,0,read);
        }
        return new System.Text.UTF8Encoding(false,true).GetString(memory.GetBuffer(),0,(int)memory.Length);
    }
    internal static async Task<List<PersonalCbTag>> TagsAsync(string gender,CancellationToken cancel)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,TagsAddress(gender));
        return ParseTags(await RequestAsync(request,cancel).ConfigureAwait(false));
    }
    internal static async Task<List<PersonalCbRoom>> RoomsAsync(string gender,string? tag,CancellationToken cancel)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,RoomsAddress(gender,tag));
        return ParseRooms(await RequestAsync(request,cancel).ConfigureAwait(false));
    }
    internal static async Task<Uri> StreamAsync(string user,CancellationToken cancel)
    {
        if(!ValidUser(user))throw new InvalidDataException("Invalid room.");
        using var request=new HttpRequestMessage(HttpMethod.Post,"https://chaturbate.com/get_edge_hls_url_ajax/") {
            Content=new FormUrlEncodedContent(new[]{new KeyValuePair<string,string>("room_slug",user),new KeyValuePair<string,string>("bandwidth","high")})
        };
        return ParsePublicStream(await RequestAsync(request,cancel).ConfigureAwait(false));
    }
}
