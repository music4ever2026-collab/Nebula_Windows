using HtmlAgilityPack;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Nebula.Windows;

public sealed record MobileReadBook(string Title,string Author,string Genre,Uri Thread)
{
    public override string ToString()=>Title;
}
public sealed record MobileReadAttachment(Uri Download,string Name,Uri? Cover,bool RightsNotice);
public enum MobileReadSort{TitleAscending,TitleDescending,Author,Genre}

public static class MobileReadCatalog
{
    public static readonly Uri Source=new("https://wiki.mobileread.com/wiki/Free_eBooks-de/de");
    public const int Limit=10000,MaxHtmlBytes=8*1024*1024,MaxDownloadBytes=128*1024*1024,MaxCoverBytes=4*1024*1024;
    private static readonly string[] ForumHosts=["www.mobileread.com","mobileread.com","www2.mobileread.com"];
    private static readonly HttpClient Http=new(new HttpClientHandler
    {
        AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,
        AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate
    }){Timeout=Timeout.InfiniteTimeSpan};
    private static bool Basic(Uri u)=>u.IsAbsoluteUri&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Fragment.Length==0;
    private static string? Number(Uri u,string key)
    {
        var match=u.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries)
            .Select(s=>s.Split('=',2)).Where(kv=>kv.Length==2&&kv[0]==key).Select(kv=>kv[1]).ToArray();
        return match.Length==1&&match[0].Length is >0 and <=20&&match[0].All(ch=>ch is >= '0' and <= '9')?match[0]:null;
    }
    private static Uri? Canonical(Uri baseUri,string? href,bool thread)
    {
        if(string.IsNullOrWhiteSpace(href)||href.Length>2048)return null;
        if(!Uri.TryCreate(baseUri,HtmlEntity.DeEntitize(href),out var u)||!u.IsAbsoluteUri||
            u.UserInfo.Length!=0||!u.IsDefaultPort||!ForumHosts.Contains(u.IdnHost,StringComparer.OrdinalIgnoreCase)||
            u.Scheme is not ("http" or "https"))return null;
        string path=thread?"/forums/showthread.php":"/forums/attachment.php";
        if(!string.Equals(u.AbsolutePath,path,StringComparison.Ordinal))return null;
        string key=thread?"t":"attachmentid";
        string? number=Number(u,key);if(number==null)return null;
        string? date=thread?null:Number(u,"d");
        return new UriBuilder("https",u.IdnHost,-1,path){Query=key+"="+number+(date!=null?"&d="+date:""),Fragment=""}.Uri;
    }
    public static Uri? ThreadUri(Uri baseUri,string? href)=>Canonical(baseUri,href,true);
    public static Uri? AttachmentUri(Uri baseUri,string? href)=>Canonical(baseUri,href,false);
    internal static bool SameTarget(Uri uri,Uri original,Func<Uri,Uri?> canonical)
    {
        if(!Basic(uri))return false;
        var normalized=canonical(uri);
        if(normalized==null||normalized!=uri)return false;
        var key=original.AbsolutePath.EndsWith("showthread.php",StringComparison.Ordinal)?"t":"attachmentid";
        return original==Source?uri==Source:uri.AbsolutePath==original.AbsolutePath&&Number(uri,key)==Number(original,key);
    }
    private static async Task<HttpResponseMessage> FetchAsync(Uri original,Func<Uri,Uri?> canonical,CancellationToken cancel)
    {
        Uri current=original;
        for(int hops=0;hops<=4;hops++)
        {
            cancel.ThrowIfCancellationRequested();
            if(!SameTarget(current,original,canonical))throw new InvalidDataException("Unsafe MobileRead URL or redirect.");
            using var request=new HttpRequestMessage(HttpMethod.Get,current);
            request.Headers.UserAgent.ParseAdd("NEBULA-Reader/1.0");
            var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel);
            if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                var location=response.Headers.Location;response.Dispose();
                if(location==null)throw new InvalidDataException("Redirect without location.");
                var next=location.IsAbsoluteUri?location:new Uri(current,location);
                if(next.Scheme!="https")throw new InvalidDataException("Insecure MobileRead redirect.");
                // Strip sessions and unrelated query parameters; still require same resource ID.
                current=canonical(next)??throw new InvalidDataException("Invalid redirect.");
                continue;
            }
            if(!response.IsSuccessStatusCode){var status=response.StatusCode;response.Dispose();throw new HttpRequestException("MobileRead request failed: "+status);}
            return response;
        }
        throw new InvalidDataException("Too many redirects.");
    }
    internal static async Task<long> CopyBoundedAsync(HttpResponseMessage response,Stream output,int cap,CancellationToken cancel)
    {
        long? expected=response.Content.Headers.ContentLength;
        if(expected.HasValue&&(expected.Value<=0||expected.Value>cap))throw new InvalidDataException("Download size limit.");
        using var input=await response.Content.ReadAsStreamAsync(cancel);
        var buffer=new byte[64*1024];long total=0;int count;
        while((count=await input.ReadAsync(buffer.AsMemory(),cancel))>0)
        {
            total+=count;
            if(total>cap||expected.HasValue&&total>expected.Value)throw new InvalidDataException("Download size limit.");
            await output.WriteAsync(buffer.AsMemory(0,count),cancel);
        }
        if(total==0||expected.HasValue&&total!=expected.Value)throw new InvalidDataException("Incomplete download.");
        return total;
    }
    private static async Task<string> HtmlAsync(Uri uri,Func<Uri,Uri?> canonical,CancellationToken cancel)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var response=await FetchAsync(uri,canonical,timeout.Token);
        if(response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() is not ("text/html" or "application/xhtml+xml"))throw new InvalidDataException("Expected catalog HTML.");
        using var data=new MemoryStream();await CopyBoundedAsync(response,data,MaxHtmlBytes,timeout.Token);
        string charset=response.Content.Headers.ContentType?.CharSet?.Trim('"').ToLowerInvariant()??"";
        var encoding=charset is "iso-8859-1" or "latin1"?Encoding.Latin1:Encoding.UTF8;
        return encoding.GetString(data.GetBuffer(),0,(int)data.Length);
    }
    private static HtmlDocument Parse(string html)
    {
        if(html.Length==0||html.Length>MaxHtmlBytes)throw new InvalidDataException("HTML size limit.");
        var doc=new HtmlDocument{OptionMaxNestedChildNodes=80,OptionCheckSyntax=false,OptionFixNestedTags=true,OptionAutoCloseOnEnd=true,OptionUseIdAttribute=false};
        doc.LoadHtml(html);return doc;
    }
    private static bool HasClass(HtmlNode node,string name)=>node.GetAttributeValue("class","").Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Contains(name,StringComparer.OrdinalIgnoreCase);
    private static string Text(HtmlNode node,int max=180)
    {
        string raw=HtmlEntity.DeEntitize(node.InnerText);
        return new string(Regex.Replace(raw,@"\s+"," ").Trim().Where(ch=>!char.IsControl(ch)).Take(max).ToArray());
    }
    public static IReadOnlyList<MobileReadBook> ParseCatalog(string html,CancellationToken cancel)
    {
        var doc=Parse(html);
        var table=doc.DocumentNode.Descendants("table").FirstOrDefault(n=>HasClass(n,"wikitable"))??throw new InvalidDataException("MobileRead table missing.");
        var result=new List<MobileReadBook>();var seen=new HashSet<string>(StringComparer.Ordinal);int scanned=0;
        foreach(var row in table.Descendants("tr"))
        {
            cancel.ThrowIfCancellationRequested();
            if(++scanned>Limit+100)throw new InvalidDataException("Catalog row limit.");
            var cells=row.ChildNodes.Where(n=>n.Name=="td").Take(10).ToArray();
            if(cells.Length<7)continue;
            string title=Text(cells[2]);if(title.Length==0)continue;
            Uri? thread=null;
            foreach(var a in cells[6].Descendants("a"))
            {
                cancel.ThrowIfCancellationRequested();
                if(!Text(a,50).Contains("epub",StringComparison.OrdinalIgnoreCase))continue;
                thread=ThreadUri(Source,a.GetAttributeValue("href",""));if(thread!=null)break;
            }
            if(thread==null||!seen.Add(Number(thread,"t")!))continue;
            string author=(Text(cells[0],110)+" "+Text(cells[1],70)).Trim();
            result.Add(new(title,author,Text(cells[3],100),thread));
        }
        if(result.Count==0||result.Count>Limit)throw new InvalidDataException("No valid catalog entries.");
        return result;
    }
    public static IReadOnlyList<MobileReadBook> Filter(IEnumerable<MobileReadBook> books,string? query,string? genre,MobileReadSort sort)
    {
        query=(query??"").Trim();var list=books.Where(b=>(genre==null||b.Genre==genre)&&
            (query.Length==0||b.Title.Contains(query,StringComparison.CurrentCultureIgnoreCase)||b.Author.Contains(query,StringComparison.CurrentCultureIgnoreCase)));
        var comparer=StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("de-DE"),true);
        return (sort switch
        {
            MobileReadSort.TitleDescending=>list.OrderByDescending(b=>b.Title,comparer),
            MobileReadSort.Author=>list.OrderBy(b=>b.Author,comparer).ThenBy(b=>b.Title,comparer),
            MobileReadSort.Genre=>list.OrderBy(b=>b.Genre,comparer).ThenBy(b=>b.Title,comparer),
            _=>list.OrderBy(b=>b.Title,comparer)
        }).ToArray();
    }
    public static MobileReadAttachment ParseThread(Uri thread,string html,CancellationToken cancel)
    {
        if(ThreadUri(Source,thread.AbsoluteUri)!=thread)throw new InvalidDataException("Invalid MobileRead thread.");
        var doc=Parse(html);
        // Only the opening post, not replies, footers, site policies or suggested threads.
        var message=doc.DocumentNode.Descendants().FirstOrDefault(n=>Regex.IsMatch(n.GetAttributeValue("id",""),@"^post_message_[0-9]+$"))??
            throw new InvalidDataException("Opening post missing.");
        string postId=message.GetAttributeValue("id","")["post_message_".Length..];
        var post=message.Ancestors("table").FirstOrDefault(n=>n.GetAttributeValue("id","")=="post"+postId)??
            message.Ancestors("td").FirstOrDefault(n=>n.GetAttributeValue("id","")=="td_post_"+postId)??throw new InvalidDataException("Opening post container missing.");
        cancel.ThrowIfCancellationRequested();
        string rights=Text(post,20000);
        bool hasNotice=rights.Contains("public domain",StringComparison.OrdinalIgnoreCase)||
            rights.Contains("gemeinfrei",StringComparison.OrdinalIgnoreCase)||rights.Contains("creative commons",StringComparison.OrdinalIgnoreCase)||
            rights.Contains("life+70",StringComparison.OrdinalIgnoreCase)||rights.Contains("life + 70",StringComparison.OrdinalIgnoreCase);
        if(!hasNotice||rights.Contains("not in the public domain",StringComparison.OrdinalIgnoreCase)||rights.Contains("nicht gemeinfrei",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("No clear rights notice in opening post.");
        Uri? attachment=null;string name="";
        foreach(var field in post.Descendants("fieldset"))
        {
            cancel.ThrowIfCancellationRequested();
            if(!Text(field.Descendants("legend").FirstOrDefault()??field,100).Contains("Attached Files",StringComparison.OrdinalIgnoreCase))continue;
            foreach(var a in field.Descendants("a"))
            {
                string label=Text(a,200);
                if(!label.EndsWith(".epub",StringComparison.OrdinalIgnoreCase))continue;
                attachment=AttachmentUri(thread,a.GetAttributeValue("href",""));
                if(attachment!=null){name=label;break;}
            }
            if(attachment!=null)break;
        }
        if(attachment==null)throw new InvalidDataException("No EPUB attachment in opening post.");
        Uri? cover=null;
        foreach(var field in post.Descendants("fieldset"))
        {
            if(!Text(field.Descendants("legend").FirstOrDefault()??field,100).Contains("Attached Thumbnails",StringComparison.OrdinalIgnoreCase))continue;
            var img=field.Descendants("img").FirstOrDefault(n=>HasClass(n,"thumbnail"));
            if(img==null)continue;
            var anchor=img.Ancestors("a").FirstOrDefault();
            cover=AttachmentUri(thread,anchor?.GetAttributeValue("href",""));
            if(cover!=null)break;
        }
        return new(attachment,name,cover,true);
    }
    public static async Task<IReadOnlyList<MobileReadBook>> LoadAsync(CancellationToken cancel)
    {
        string html=await HtmlAsync(Source,u=>u==Source?Source:null,cancel);
        return await Task.Run(()=>ParseCatalog(html,cancel),cancel);
    }
    public static async Task<MobileReadAttachment> InspectAsync(MobileReadBook entry,CancellationToken cancel)
    {
        var thread=entry.Thread;
        string html=await HtmlAsync(thread,u=>ThreadUri(Source,u.AbsoluteUri),cancel);
        return await Task.Run(()=>ParseThread(thread,html,cancel),cancel);
    }
    public static async Task DownloadAsync(Uri attachment,string destination,CancellationToken cancel)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);timeout.CancelAfter(TimeSpan.FromMinutes(3));
        using var response=await FetchAsync(attachment,u=>AttachmentUri(Source,u.AbsoluteUri),timeout.Token);
        string? mime=response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
        if(mime is not ("application/epub+zip" or "application/octet-stream" or "application/zip" or "application/x-zip-compressed" or "application/force-download"))
            throw new InvalidDataException("Expected EPUB download.");
        bool owned=false;
        try
        {
            using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;await CopyBoundedAsync(response,output,MaxDownloadBytes,timeout.Token);await output.FlushAsync(timeout.Token);}
            // Verify an ordinary, readable EPUB package before importing.
            await Task.Run(()=>EpubReader.Inspect(destination,timeout.Token),timeout.Token);
        }
        catch{if(owned)File.Delete(destination);throw;}
    }
    public static async Task<EpubImage?> DownloadCoverAsync(Uri cover,CancellationToken cancel)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var response=await FetchAsync(cover,u=>AttachmentUri(Source,u.AbsoluteUri),timeout.Token);
        string? ext=response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() switch {"image/jpeg"=>".jpg","image/png"=>".png",_=>null};
        if(ext==null)return null;
        using var output=new MemoryStream();await CopyBoundedAsync(response,output,MaxCoverBytes,timeout.Token);
        var bytes=output.ToArray();return EpubReader.ValidImage(bytes,ext)?new(bytes,ext,""):null;
    }
}
