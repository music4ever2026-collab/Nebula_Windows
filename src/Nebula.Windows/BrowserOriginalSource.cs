using System.Net.Http.Headers;
using System.Text;

namespace Nebula.Windows;

internal static class BrowserOriginalSource
{
    internal const int MaxBytes=2*1024*1024;

    internal static bool SameDocument(string expected,string actual)=>
        BrowserLibrary.WebUrl(expected)&&BrowserLibrary.WebUrl(actual)&&
        Uri.Compare(new Uri(expected),new Uri(actual),UriComponents.HttpRequestUrl,UriFormat.UriEscaped,StringComparison.Ordinal)==0;

    // Only the explicit top-level GET document may be captured. Never use
    // fetch/XHR/iframe responses, cross-origin redirects or access failures.
    internal static bool Eligible(string expected,string actual,string method,string destination,int status,string contentType)
    {
        if(!SameDocument(expected,actual)||method!="GET"||!destination.Equals("document",StringComparison.OrdinalIgnoreCase)||
            status is <200 or >=300||!MediaTypeHeaderValue.TryParse(contentType,out var type))return false;
        return type.MediaType?.Equals("text/html",StringComparison.OrdinalIgnoreCase)==true||
            type.MediaType?.Equals("application/xhtml+xml",StringComparison.OrdinalIgnoreCase)==true;
    }

    internal static BrowserSourceSnapshot Decode(byte[] body,string contentType,string? browserCharset)
    {
        if(body.Length==0||body.Length>MaxBytes)throw new InvalidDataException("Original source size limit.");
        var bytes=body.AsSpan();
        Encoding encoding;int skip=0;
        if(bytes.StartsWith(new byte[]{255,254,0,0})){encoding=Encoding.UTF32;skip=4;}
        else if(bytes.StartsWith(new byte[]{0,0,254,255})){encoding=new UTF32Encoding(true,true);skip=4;}
        else if(bytes.StartsWith(new byte[]{239,187,191})){encoding=Encoding.UTF8;skip=3;}
        else if(bytes.StartsWith(new byte[]{255,254})){encoding=Encoding.Unicode;skip=2;}
        else if(bytes.StartsWith(new byte[]{254,255})){encoding=Encoding.BigEndianUnicode;skip=2;}
        else
        {
            MediaTypeHeaderValue.TryParse(contentType,out var type);
            string charset=(type?.CharSet??browserCharset??"utf-8").Trim().Trim('"');
            if(charset.Length==0||charset.Length>64)throw new InvalidDataException("Original source encoding unavailable.");
            try{encoding=Encoding.GetEncoding(charset);}
            catch(Exception ex) when(ex is ArgumentException or NotSupportedException)
            {
                encoding=CodePagesEncodingProvider.Instance.GetEncoding(charset)??throw new InvalidDataException("Original source encoding unavailable.");
            }
        }
        var text=encoding.GetString(bytes[skip..]);
        if(text.Length==0)throw new InvalidDataException("Empty original source.");
        int end=Math.Min(BrowserSourceSnapshot.MaxCharacters,text.Length);
        if(end<text.Length&&char.IsHighSurrogate(text[end-1])&&char.IsLowSurrogate(text[end]))end--;
        return new(text[..end],end<text.Length,Original:true);
    }
}

// UI thread lease: exactly one matching navigation and one eligible response.
internal sealed class BrowserOriginalLease(string target)
{
    internal string Target {get;}=target;
    internal ulong? NavigationId{get;private set;}
    internal bool Invalidated{get;private set;}
    private bool _claimed;

    internal bool ObserveNavigation(ulong id,string address)
    {
        if(Invalidated||!BrowserOriginalSource.SameDocument(Target,address)||
            NavigationId.HasValue&&NavigationId.Value!=id)
        {Invalidated=true;return false;}
        NavigationId=id;return true;
    }

    internal bool TryClaim(ulong currentId,string address,string method,string destination,int status,string contentType)
    {
        if(Invalidated||_claimed||NavigationId!=currentId||
            !BrowserOriginalSource.Eligible(Target,address,method,destination,status,contentType))return false;
        _claimed=true;return true;
    }

    internal bool IsCurrent(ulong id,string address)=>
        !Invalidated&&NavigationId==id&&BrowserOriginalSource.SameDocument(Target,address);
}
