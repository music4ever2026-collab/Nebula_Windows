using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Nebula.Windows;

public sealed record ShelfBook(Guid Id,string Title,string Extension,long Bytes,string Sha256,int Position,Guid? CoverId=null,string? CoverExtension=null,Guid? EmbeddedCoverId=null,string? EmbeddedCoverExtension=null)
{
    public string Format=>Extension.TrimStart('.').ToUpperInvariant();
}

public sealed class EbookLibrary
{
    public const int MaxBooks=200;
    public const long MaxBookBytes=512L*1024*1024;
    public const long MaxCoverBytes=8L*1024*1024;
    private const int MaxIndexBytes=1024*1024;
    private readonly string root,index;
    private List<ShelfBook> books;
    public IReadOnlyList<ShelfBook> Books=>books.AsReadOnly();
    public EbookLibrary(string directory)
    {
        root=Path.GetFullPath(directory);
        SafeDirectoryTree(root,true);
        index=Path.Combine(root,"library.json");
        if(!File.Exists(index)){books=[];return;}
        using var input=OpenRegular(index,MaxIndexBytes);
        books=JsonSerializer.Deserialize<List<ShelfBook>>(input)??throw new InvalidDataException("Invalid bookshelf index.");
        if(books.Count>MaxBooks||books.Any(b=>b==null||!Valid(b))||
           books.Select(b=>b.Id).Distinct().Count()!=books.Count||
           books.Select(b=>b.Sha256).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=books.Count||
           books.SelectMany(b=>new[]{b.CoverId,b.EmbeddedCoverId}).OfType<Guid>().Distinct().Count()!=books.Sum(b=>(b.CoverId.HasValue?1:0)+(b.EmbeddedCoverId.HasValue?1:0)))
            throw new InvalidDataException("Invalid bookshelf index.");
    }
    private static bool Valid(ShelfBook b)=>b.Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(b.Title)&&b.Title.Length<=180&&
        b.Extension is (".pdf" or ".epub")&&b.Bytes>0&&b.Bytes<=MaxBookBytes&&b.Position>=0&&
        b.Sha256!=null&&b.Sha256.Length==64&&b.Sha256.All(Uri.IsHexDigit)&&
        ValidCover(b.CoverId,b.CoverExtension)&&ValidCover(b.EmbeddedCoverId,b.EmbeddedCoverExtension);
    private static bool ValidCover(Guid? id,string? ext)=>id==null&&ext==null||id.HasValue&&id!=Guid.Empty&&ext is (".jpg" or ".png");
    private static void SafeDirectoryTree(string path,bool create)
    {
        var parent=Path.GetDirectoryName(path);
        if(parent!=null&&!string.Equals(parent,path,StringComparison.OrdinalIgnoreCase))SafeDirectoryTree(parent,create);
        if(!Directory.Exists(path)&&create)Directory.CreateDirectory(path);
        if((File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=FileAttributes.Directory)
            throw new IOException("Unsafe directory.");
    }
    private static FileStream OpenRegular(string path,long cap)
    {
        if((File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)throw new IOException("Unsafe file.");
        var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(file.Length<=0||file.Length>cap){file.Dispose();throw new InvalidDataException("File size limit.");}
        return file;
    }
    private ShelfBook Find(Guid id)=>books.Single(b=>b.Id==id);
    private string BookFile(ShelfBook b)=>Path.Combine(root,b.Id.ToString("N")+b.Extension);
    private string? CoverFile(ShelfBook b)=>b.CoverId is Guid id?Path.Combine(root,"cover-"+id.ToString("N")+b.CoverExtension):null;
    private string? EmbeddedFile(ShelfBook b)=>b.EmbeddedCoverId is Guid id?Path.Combine(root,"embedded-"+id.ToString("N")+b.EmbeddedCoverExtension):null;
    public string PathFor(Guid id)
    {
        var b=Find(id);SafeDirectoryTree(root,false);
        string path=BookFile(b);using var input=OpenRegular(path,MaxBookBytes);
        if(input.Length!=b.Bytes)throw new IOException("Book file has changed.");
        return path;
    }
    public string? CoverFor(Guid id)
    {
        SafeDirectoryTree(root,false);var book=Find(id);var path=CoverFile(book);
        if(path==null||!File.Exists(path))path=EmbeddedFile(book);
        if(path==null||!File.Exists(path))return null;
        using var input=OpenRegular(path,MaxCoverBytes);return path;
    }
    public static int ClampPosition(int position,int pageCount)=>Math.Clamp(position,0,Math.Max(0,pageCount-1));
    private static string Title(string path)
    {
        var s=new string(Path.GetFileNameWithoutExtension(path).Where(ch=>!char.IsControl(ch)).Take(180).ToArray()).Trim();
        return s.Length==0?"—":s;
    }
    private void Save(List<ShelfBook> proposed){WriteJson(index,proposed);books=proposed;}
    private void WriteJson<T>(string destination,T proposed)
    {
        SafeDirectoryTree(root,false);
        if(File.Exists(destination))using(OpenRegular(destination,MaxIndexBytes)){}
        string temporary=Path.Combine(root,"index-"+Guid.NewGuid().ToString("N")+".tmp");
        bool owned=false;
        try
        {
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;JsonSerializer.Serialize(output,proposed);output.Flush(true);}
            File.Move(temporary,destination,true);owned=false;
        }
        finally{if(owned)File.Delete(temporary);}
    }
    private static string CopyToNew(string source,string destination,long cap,CancellationToken cancel)
    {
        using var input=OpenRegular(source,cap);
        long length=input.Length,written=0;bool owned=false;
        try
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                owned=true;byte[] buffer=new byte[128*1024];int read;
                while((read=input.Read(buffer,0,buffer.Length))>0)
                {
                    cancel.ThrowIfCancellationRequested();written+=read;
                    if(written>length)throw new IOException("Source file changed.");
                    hash.AppendData(buffer,0,read);output.Write(buffer,0,read);
                }
                if(written!=length)throw new IOException("Source file changed.");
                cancel.ThrowIfCancellationRequested();output.Flush(true);
            }
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        catch{if(owned)File.Delete(destination);throw;}
    }
    private static void VerifyBook(string path,string extension,CancellationToken cancel)
    {
        using var f=OpenRegular(path,MaxBookBytes);
        if(extension==".pdf")
        {
            byte[] magic=new byte[5];f.ReadExactly(magic);
            if(!magic.AsSpan().SequenceEqual("%PDF-"u8))throw new InvalidDataException("Expected PDF.");
            return;
        }
        CommanderZip.CheckCentralDirectory(f,cancel);
        f.Position=0;using var zip=new ZipArchive(f,ZipArchiveMode.Read);
        var mimetype=zip.GetEntry("mimetype");
        if(mimetype==null||mimetype.Length!=20||zip.GetEntry("META-INF/container.xml")==null)
            throw new InvalidDataException("Expected EPUB package.");
        using var mime=mimetype.Open();byte[] value=new byte[20];mime.ReadExactly(value);
        if(!value.AsSpan().SequenceEqual("application/epub+zip"u8)||mime.ReadByte()!=-1)throw new InvalidDataException("Expected EPUB mimetype.");
    }
    public ShelfBook Import(string source,CancellationToken cancel,string? catalogTitle=null)
    {
        SafeDirectoryTree(root,false);
        if(books.Count>=MaxBooks)throw new InvalidOperationException("Bookshelf limit.");
        var extension=Path.GetExtension(source).ToLowerInvariant();
        if(extension is not (".pdf" or ".epub"))throw new InvalidDataException("Unsupported book.");
        string tmp=Path.Combine(root,"book-"+Guid.NewGuid().ToString("N")+".tmp");
        bool temp=false,published=false;
        var id=Guid.NewGuid();string target=Path.Combine(root,id.ToString("N")+extension);
        try
        {
            string sha=CopyToNew(source,tmp,MaxBookBytes,cancel);temp=true;
            VerifyBook(tmp,extension,cancel);
            if(books.FirstOrDefault(b=>string.Equals(b.Sha256,sha,StringComparison.OrdinalIgnoreCase)) is {} duplicate)return duplicate;
            string displayTitle=new string((catalogTitle??Title(source)).Where(ch=>!char.IsControl(ch)).Take(180).ToArray()).Trim();
            if(displayTitle.Length==0)displayTitle=Title(source);
            var book=new ShelfBook(id,displayTitle,extension,new FileInfo(tmp).Length,sha,0);
            cancel.ThrowIfCancellationRequested();
            File.Move(tmp,target,false);temp=false;published=true;
            Save([..books,book]);published=false;return book;
        }
        finally{if(temp)File.Delete(tmp);if(published)File.Delete(target);}
    }
    public void SetPosition(Guid id,int position,int pageCount)
    {
        ShelfBook old=Find(id);int clamped=ClampPosition(position,pageCount);
        if(old.Position!=clamped)Save(books.Select(b=>b.Id==id?b with{Position=clamped}:b).ToList());
    }
    public void SetCover(Guid id,string source,CancellationToken cancel)
    {
        SafeDirectoryTree(root,false);
        ShelfBook old=Find(id);string extension=Path.GetExtension(source).ToLowerInvariant();
        if(extension==".jpeg")extension=".jpg";
        if(extension is not (".png" or ".jpg"))throw new InvalidDataException("Unsupported cover.");
        var updated=old with{CoverId=Guid.NewGuid(),CoverExtension=extension};
        string path=CoverFile(updated)!;bool owned=false;
        try
        {
            CopyToNew(source,path,MaxCoverBytes,cancel);owned=true;
            using(var stream=OpenRegular(path,MaxCoverBytes))
            {
                byte[] magic=new byte[8];stream.ReadExactly(magic);
                if(extension==".png"&&!magic.AsSpan().SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||
                    extension==".jpg"&&!(magic[0]==255&&magic[1]==216&&magic[2]==255))
                    throw new InvalidDataException("Invalid cover image.");
            }
            cancel.ThrowIfCancellationRequested();Save(books.Select(b=>b.Id==id?updated:b).ToList());owned=false;
        }
        finally{if(owned)File.Delete(path);}
        DeleteOwned(CoverFile(old));
    }
    private void DeleteOwned(string? path)
    {
        if(path==null||!File.Exists(path))return;
        SafeDirectoryTree(root,false);
        if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new IOException("Unsafe library file.");
        File.Delete(path);
    }
    public void ClearCover(Guid id)
    {
        var old=Find(id);if(old.CoverId==null)return;
        Save(books.Select(b=>b.Id==id?b with{CoverId=null,CoverExtension=null}:b).ToList());DeleteOwned(CoverFile(old));
    }
    public void Remove(Guid id)
    {
        var old=Find(id);Save(books.Where(b=>b.Id!=id).ToList());DeleteOwned(BookFile(old));DeleteOwned(CoverFile(old));DeleteOwned(EmbeddedFile(old));
    }
    internal string CatalogDownloadPath()
    {
        SafeDirectoryTree(root,false);
        return Path.Combine(root,"catalog-"+Guid.NewGuid().ToString("N")+".epub");
    }
    internal void DeleteCatalogDownload(string path)
    {
        SafeDirectoryTree(root,false);
        if(!string.Equals(Path.GetDirectoryName(path),root,StringComparison.OrdinalIgnoreCase)||
            !Path.GetFileName(path).StartsWith("catalog-",StringComparison.Ordinal)||
            Path.GetExtension(path)!=".epub"||!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path)["catalog-".Length..],"N",out _))
            throw new IOException("Unexpected catalog temporary path.");
        DeleteOwned(path);
    }
    public EpubSettings ReaderSettings()
    {
        SafeDirectoryTree(root,false);
        string file=Path.Combine(root,"reader-settings.json");
        if(!File.Exists(file))return new();
        using var input=OpenRegular(file,MaxIndexBytes);
        return (JsonSerializer.Deserialize<EpubSettings>(input)??new()).Normalize();
    }
    public void SaveReaderSettings(EpubSettings settings)=>WriteJson(Path.Combine(root,"reader-settings.json"),settings.Normalize());
    public ShelfBook ApplyEpubMetadata(Guid id,string title,EpubImage? cover,CancellationToken cancel)
    {
        var old=Find(id);if(old.Extension!=".epub")return old;
        title=new string(title.Where(ch=>!char.IsControl(ch)).Take(180).ToArray()).Trim();
        var updated=string.IsNullOrWhiteSpace(title)?old:old with{Title=title};
        bool owned=false;string? newFile=null;
        try
        {
            if(cover!=null&&old.EmbeddedCoverId==null)
            {
                if(cover.Bytes.Length>MaxCoverBytes||!EpubReader.ValidImage(cover.Bytes,cover.Extension))throw new InvalidDataException("Invalid EPUB cover.");
                updated=updated with{EmbeddedCoverId=Guid.NewGuid(),EmbeddedCoverExtension=cover.Extension};
                SafeDirectoryTree(root,false);newFile=EmbeddedFile(updated)!;
                using(var output=new FileStream(newFile,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {owned=true;output.Write(cover.Bytes);output.Flush(true);}
            }
            cancel.ThrowIfCancellationRequested();
            if(updated!=old)Save(books.Select(b=>b.Id==id?updated:b).ToList());owned=false;return updated;
        }
        finally{if(owned&&newFile!=null)File.Delete(newFile);}
    }
}
