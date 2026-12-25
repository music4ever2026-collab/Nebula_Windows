using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Nebula.Windows;

public sealed record EpubPackage(string Title,string[] Chapters,string[] Images,string? Cover);
public sealed record EpubSpan(string Text,bool Bold,bool Italic);
public sealed record EpubImage(byte[] Bytes,string Extension,string Alt);
public sealed record EpubBlock(int Heading,EpubSpan[] Text,EpubImage? Image);
public sealed record EpubChapter(string Title,EpubBlock[] Blocks);

public static class EpubReader
{
    private const int MaxEntries=4096,MaxChapters=1000,MaxXml=2*1024*1024,MaxImage=4*1024*1024;
    private const int MaxBlocks=800,MaxSpans=8000,MaxText=250000,MaxImages=8,MaxImageTotal=12*1024*1024;
    private static readonly HashSet<string> Ignore=new(StringComparer.OrdinalIgnoreCase)
        {"script","style","head","object","iframe","embed","svg","math","audio","video","form","input","button","link","meta","noscript","template"};
    private static readonly HashSet<string> Paragraphs=new(StringComparer.OrdinalIgnoreCase)
        {"p","div","section","article","blockquote","pre","li","dt","dd","figcaption","figure","tr","h1","h2","h3","h4","h5","h6"};
    private sealed class PackageZip:IDisposable
    {
        private readonly FileStream stream;
        private readonly ZipArchive zip;
        private readonly Dictionary<string,ZipArchiveEntry> entries=new(StringComparer.Ordinal);
        public PackageZip(string path,CancellationToken cancel)
        {
            if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new IOException("Unsafe book.");
            stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            ZipArchive? opened=null;
            try
            {
                if(stream.Length>EbookLibrary.MaxBookBytes)throw new InvalidDataException("Book size limit.");
                int count=CommanderZip.CheckCentralDirectory(stream,cancel);
                if(count>MaxEntries)throw new InvalidDataException("EPUB entry limit.");
                stream.Position=0;opened=new ZipArchive(stream,ZipArchiveMode.Read,true);zip=opened;
                if(zip.Entries.Count!=count)throw new InvalidDataException("EPUB directory mismatch.");
                var paths=new Dictionary<string,CommanderZip.PathKind>(StringComparer.OrdinalIgnoreCase);
                long total=0;
                foreach(var e in zip.Entries)
                {
                    cancel.ThrowIfCancellationRequested();
                    if(e.FullName.Contains('\\'))throw new InvalidDataException("Invalid EPUB separator.");
                    bool folder=e.FullName.EndsWith('/');
                    string name=CommanderZip.SafeArchivePath(e.FullName,folder);
                    uint attr=unchecked((uint)e.ExternalAttributes),type=(attr>>16)&0xf000;
                    if((attr&0x408)!=0||type is not (0 or 0x4000 or 0x8000)||(type==0x4000&&!folder)||(type==0x8000&&folder)||
                        (attr&16)!=0&&!folder||e.Length<0||e.Length>EbookLibrary.MaxBookBytes-total||(folder&&e.Length!=0))
                        throw new InvalidDataException("EPUB entry type or size limit.");
                    total+=e.Length;
                    for(int i=name.IndexOf('/');i>=0;i=name.IndexOf('/',i+1))CommanderZip.AddPath(paths,name[..i],true,false);
                    CommanderZip.AddPath(paths,name,folder,true);
                    if(!folder)entries.Add(name,e);
                }
                if(entries.ContainsKey("META-INF/encryption.xml"))throw new InvalidDataException("Encrypted or obfuscated EPUB not supported.");
                if(!Read("mimetype",20,cancel).AsSpan().SequenceEqual("application/epub+zip"u8))throw new InvalidDataException("EPUB mimetype.");
            }
            catch{opened?.Dispose();stream.Dispose();throw;}
        }
        public bool Contains(string path)=>entries.ContainsKey(path);
        public byte[] Read(string path,int cap,CancellationToken cancel)
        {
            if(!entries.TryGetValue(path,out var e)||e.Length<=0||e.Length>cap)throw new InvalidDataException("Missing or oversized EPUB resource.");
            cancel.ThrowIfCancellationRequested();
            using var input=e.Open();using var output=new MemoryStream((int)e.Length);
            uint crc=CommanderZip.Transfer(input,output,e.Length,cancel);
            if(crc!=e.Crc32)throw new InvalidDataException("EPUB CRC mismatch.");
            return output.ToArray();
        }
        public void Dispose(){zip.Dispose();stream.Dispose();}
    }
    private static string? Attr(XElement x,string name)=>x.Attributes().FirstOrDefault(a=>a.Name.LocalName==name)?.Value;
    private static IEnumerable<XElement> Named(XContainer x,string name)=>x.Descendants().Where(n=>n.Name.LocalName==name);
    private static string Clean(string? s,int max)=>new string((s??"").Where(ch=>!char.IsControl(ch)).Take(max).ToArray()).Trim();
    private static XDocument Xml(byte[] data,bool chapter,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        using var buffer=new MemoryStream(data,false);
        using var reader=XmlReader.Create(buffer,new XmlReaderSettings
        {
            DtdProcessing=chapter?DtdProcessing.Ignore:DtdProcessing.Prohibit,
            XmlResolver=null,MaxCharactersInDocument=MaxXml,MaxCharactersFromEntities=1024,IgnoreComments=true,IgnoreProcessingInstructions=true
        });
        var doc=XDocument.Load(reader,LoadOptions.PreserveWhitespace);
        int count=0;
        foreach(var element in doc.Descendants())
        {
            cancel.ThrowIfCancellationRequested();
            if(++count>40000||element.Ancestors().Take(65).Count()>64)throw new InvalidDataException("EPUB XML complexity limit.");
        }
        return doc;
    }
    // Resolve only within the virtual ZIP namespace. No URL, file system access
    // or percent-decoded separators. Relative .. is permitted only inside root.
    public static string Resolve(string parentFile,string href)
    {
        if(string.IsNullOrWhiteSpace(href)||href.Length>4096||href.StartsWith('/')||href.Contains('\\')||href.Contains(':')||href.Contains('?')||href.Contains('#'))
            throw new InvalidDataException("External or invalid EPUB reference.");
        var result=parentFile.Split('/').SkipLast(1).ToList();
        foreach(string raw in href.Split('/'))
        {
            string part=Uri.UnescapeDataString(raw);
            if(part=="."||part.Length==0){if(part.Length==0)throw new InvalidDataException("Invalid EPUB path.");continue;}
            if(part==".."){if(result.Count==0)throw new InvalidDataException("EPUB reference escapes root.");result.RemoveAt(result.Count-1);continue;}
            if(part.Contains('/')||part.Contains('\\')||!CommanderFileOperations.ValidName(part))throw new InvalidDataException("Invalid EPUB path segment.");
            result.Add(part);
        }
        return CommanderZip.SafeArchivePath(string.Join("/",result),false);
    }
    private static bool IsImage(string media)=>media is "image/png" or "image/jpeg";
    private static bool IsChapter(string media)=>media is "application/xhtml+xml" or "text/html";
    private static string? ImageExtension(string path)=>Path.GetExtension(path).ToLowerInvariant() switch {".png"=>".png",".jpg" or ".jpeg"=>".jpg",_=>null};
    public static EpubPackage Inspect(string path,CancellationToken cancel)
    {
        using var zip=new PackageZip(path,cancel);
        var container=Xml(zip.Read("META-INF/container.xml",MaxXml,cancel),false,cancel);
        string opf=Resolve("",Attr(Named(container,"rootfile").FirstOrDefault()??throw new InvalidDataException("EPUB rootfile missing."),"full-path")??"");
        var doc=Xml(zip.Read(opf,MaxXml,cancel),false,cancel);
        string title=Clean(Named(doc,"title").FirstOrDefault()?.Value,180);
        var manifest=Named(doc,"manifest").SingleOrDefault()??throw new InvalidDataException("EPUB manifest missing.");
        var byId=new Dictionary<string,(string Path,string Media,string Properties)>(StringComparer.Ordinal);
        foreach(var item in manifest.Elements().Where(x=>x.Name.LocalName=="item"))
        {
            cancel.ThrowIfCancellationRequested();
            if(byId.Count>=MaxEntries)throw new InvalidDataException("Manifest limit.");
            string id=Attr(item,"id")??"",href=Attr(item,"href")??"",media=Attr(item,"media-type")??"";
            if(id.Length==0||id.Length>256||byId.ContainsKey(id))throw new InvalidDataException("EPUB manifest ID.");
            // Ignore non-rendered types completely; no font/SVG/script downloads.
            if(!IsImage(media)&&!IsChapter(media)){byId.Add(id,("",media,""));continue;}
            string local=Resolve(opf,href);
            if(!zip.Contains(local))throw new InvalidDataException("EPUB manifest resource missing.");
            byId.Add(id,(local,media,Attr(item,"properties")??""));
        }
        var spine=Named(doc,"spine").SingleOrDefault()??throw new InvalidDataException("EPUB spine missing.");
        var chapters=new List<string>();
        foreach(var item in spine.Elements().Where(x=>x.Name.LocalName=="itemref"))
        {
            cancel.ThrowIfCancellationRequested();
            if(chapters.Count>=MaxChapters||!byId.TryGetValue(Attr(item,"idref")??"",out var entry)||!IsChapter(entry.Media)||entry.Path=="")
                throw new InvalidDataException("Unsupported or missing EPUB spine item.");
            if(!chapters.Contains(entry.Path,StringComparer.Ordinal))chapters.Add(entry.Path);
        }
        if(chapters.Count==0)throw new InvalidDataException("No readable EPUB chapters.");
        var images=byId.Values.Where(v=>IsImage(v.Media)&&ImageExtension(v.Path)!=null).Select(v=>v.Path).Distinct(StringComparer.Ordinal).ToArray();
        string? cover=byId.Values.FirstOrDefault(v=>IsImage(v.Media)&&v.Properties.Split(' ',StringSplitOptions.RemoveEmptyEntries).Contains("cover-image",StringComparer.Ordinal)).Path;
        if(string.IsNullOrEmpty(cover))
        {
            var id=Named(doc,"meta").FirstOrDefault(x=>Attr(x,"name")=="cover");
            if(id!=null&&byId.TryGetValue(Attr(id,"content")??"",out var candidate)&&IsImage(candidate.Media))cover=candidate.Path;
        }
        if(cover==null||!images.Contains(cover,StringComparer.Ordinal))cover=null;
        return new(title,chapters.ToArray(),images,cover);
    }
    private static EpubImage ReadImage(PackageZip zip,string entry,string alt,CancellationToken cancel)
    {
        string extension=ImageExtension(entry)??throw new InvalidDataException("Unsupported EPUB image.");
        byte[] bytes=zip.Read(entry,MaxImage,cancel);
        if(!ValidImage(bytes,extension))throw new InvalidDataException("Invalid EPUB image.");
        return new(bytes,extension,Clean(alt,512));
    }
    public static bool ValidImage(byte[] b,string extension)=>extension==".png"&&b.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10})||
        extension==".jpg"&&b.AsSpan().StartsWith(new byte[]{255,216,255});
    public static EpubImage? Cover(string path,EpubPackage package,CancellationToken cancel)
    {
        if(package.Cover==null||!package.Images.Contains(package.Cover,StringComparer.Ordinal))return null;
        using var zip=new PackageZip(path,cancel);return ReadImage(zip,package.Cover,"",cancel);
    }
    public static EpubChapter Chapter(string path,EpubPackage package,int position,CancellationToken cancel)
    {
        if(position<0||position>=package.Chapters.Length)throw new ArgumentOutOfRangeException(nameof(position));
        using var zip=new PackageZip(path,cancel);string chapter=package.Chapters[position];
        var doc=Xml(zip.Read(chapter,MaxXml,cancel),true,cancel);
        var body=Named(doc,"body").FirstOrDefault()??throw new InvalidDataException("Chapter body missing.");
        string title=Clean(Named(doc,"title").FirstOrDefault()?.Value,180);
        var blocks=new List<EpubBlock>();var spans=new List<EpubSpan>();
        int heading=0,textCount=0,spanCount=0,imageCount=0,imageBytes=0;
        var knownImages=new HashSet<string>(package.Images,StringComparer.Ordinal);
        void Add(EpubBlock block){if(blocks.Count>=MaxBlocks)throw new InvalidDataException("Chapter block limit.");blocks.Add(block);}
        void Flush()
        {
            if(spans.Count>0&&spans.Any(s=>!string.IsNullOrWhiteSpace(s.Text)))Add(new(heading,spans.ToArray(),null));
            spans.Clear();
        }
        void Text(string content,bool bold,bool italic)
        {
            string normalized=Regex.Replace(content,@"\s+"," ");
            if(spans.Count==0||spans[^1].Text.EndsWith(' '))normalized=normalized.TrimStart();
            if(normalized.Length==0)return;
            textCount+=normalized.Length;
            if(textCount>MaxText||++spanCount>MaxSpans)throw new InvalidDataException("Chapter text limit.");
            spans.Add(new(normalized,bold,italic));
        }
        void Walk(XNode node,bool bold,bool italic,int depth)
        {
            cancel.ThrowIfCancellationRequested();
            if(depth>64)throw new InvalidDataException("EPUB nesting limit.");
            if(node is XText raw){Text(raw.Value,bold,italic);return;}
            if(node is not XElement element)return;
            string tag=element.Name.LocalName.ToLowerInvariant();
            if(Ignore.Contains(tag))return;
            if(tag=="br"){Flush();return;}
            if(tag=="img")
            {
                Flush();
                string alt=Attr(element,"alt")??"";
                if(imageCount<MaxImages)
                {
                    string? resolved=null;
                    try{resolved=Resolve(chapter,Attr(element,"src")??"");}catch(InvalidDataException){}
                    if(resolved!=null&&knownImages.Contains(resolved))
                    {
                        imageCount++;
                        var image=ReadImage(zip,resolved,alt,cancel);
                        if(imageBytes+image.Bytes.Length<=MaxImageTotal)
                        {imageBytes+=image.Bytes.Length;Add(new(0,[],image));return;}
                    }
                }
                Text(Clean(alt,512),bold,italic);Flush();return;
            }
            bool paragraph=Paragraphs.Contains(tag);
            int old=heading;
            if(paragraph){Flush();heading=tag.Length==2&&tag[0]=='h'&&tag[1]>='1'&&tag[1]<='6'?tag[1]-'0':0;if(tag=="li")Text("• ",bold,italic);}
            foreach(var child in element.Nodes())Walk(child,bold||tag is "strong" or "b",italic||tag is "em" or "i",depth+1);
            if(paragraph){Flush();heading=old;}
        }
        Walk(body,false,false,0);Flush();
        if(blocks.Count==0)throw new InvalidDataException("Chapter contains no supported content.");
        return new(title,blocks.ToArray());
    }
}

public sealed record EpubSettings(double Size=19,string Family="Serif",double Spacing=1.65,double Margin=7,string Theme="Sepia")
{
    public EpubSettings Normalize()=>new(
        double.IsFinite(Size)?Math.Clamp(Size,14,30):19,Family is "Serif" or "Sans" or "Monospace"?Family:"Serif",
        double.IsFinite(Spacing)?Math.Clamp(Spacing,1.2,2.2):1.65,double.IsFinite(Margin)?Math.Clamp(Margin,3,14):7,
        Theme is "Light" or "Dark" or "Sepia"?Theme:"Sepia");
}
