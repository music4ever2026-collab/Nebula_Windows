using System.Text;
using System.Text.Json;

namespace Nebula.Windows;

// Source display is data, never executable HTML. A bounded snapshot of the
// current top-level loaded document is kept only for the explicit viewer.
internal sealed record BrowserSourceSnapshot(string Text,bool Truncated,bool Original=false)
{
    internal const int MaxCharacters=512*1024,PageCharacters=32*1024;
    internal const int MaxDomJsonCharacters=6*MaxCharacters+2048;
    internal const string DomScript="""
        (() => {
          const root = document.documentElement;
          if (!root) return null;
          const doctype = document.doctype ? new XMLSerializer().serializeToString(document.doctype) + '\n' : '';
          const html = doctype + root.outerHTML;
          const limit = 524288;
          let end = Math.min(html.length, limit);
          if (end > 0 && end < html.length && /[\uD800-\uDBFF]/.test(html[end - 1])) end--;
          return { Text: html.slice(0, end), Truncated: end < html.length };
        })()
        """;

    internal static BrowserSourceSnapshot DecodeDom(string json)
    {
        if(string.IsNullOrEmpty(json)||json.Length>MaxDomJsonCharacters)throw new InvalidDataException("Source result size limit.");
        using var document=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=8});
        var root=document.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("Text",out var text)||
            text.ValueKind!=JsonValueKind.String||!root.TryGetProperty("Truncated",out var truncated)||
            truncated.ValueKind is not(JsonValueKind.True or JsonValueKind.False))
            throw new InvalidDataException("Source result unavailable.");
        string value=text.GetString()??"";
        if(value.Length==0||value.Length>MaxCharacters)throw new InvalidDataException("Source result size limit.");
        return new(value,truncated.GetBoolean());
    }
    internal int PageCount=>Math.Max(1,(Text.Length+PageCharacters-1)/PageCharacters);
    // Keep a UTF-16 surrogate pair together when paginating; the TXT/copy
    // operation always uses the complete captured snapshot, not one page.
    private int Boundary(int index)
    {
        index=Math.Clamp(index,0,Text.Length);
        return index>0&&index<Text.Length&&char.IsHighSurrogate(Text[index-1])&&char.IsLowSurrogate(Text[index])?index-1:index;
    }
    internal string Page(int index)
    {
        if(index<0||index>=PageCount)throw new ArgumentOutOfRangeException(nameof(index));
        int begin=Boundary(index*PageCharacters),end=Boundary((index+1)*PageCharacters);
        return Text[begin..end];
    }
    internal async Task SaveTxtAsync(string path,CancellationToken cancel)
    {
        if(!Path.GetExtension(path).Equals(".txt",StringComparison.OrdinalIgnoreCase)||Text.Length==0||Text.Length>MaxCharacters)
            throw new InvalidDataException("Invalid source export.");
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            await File.WriteAllTextAsync(temp,Text,new UTF8Encoding(false),cancel).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            File.Move(temp,path,true);
        }
        finally{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
