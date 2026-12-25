using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Nebula.Windows;

[Flags]
internal enum DiagnosticModule
{
    App=1,Radio=2,LiveTv=4,Music=8,Divx=16,Browser=32,Commander=64,Ebook=128,
    Discovery=256,Backup=512,All=1023
}
internal enum DiagnosticCode
{
    Started,Stopped,Opened,Closed,Search,Ready,Failed,Fallback,Cancelled,Saved,Restored,Unhandled
}
internal sealed record DiagnosticOptions(bool Enabled,DiagnosticModule Modules)
{
    internal static DiagnosticOptions Default=>new(false,DiagnosticModule.All);
    internal bool Accepts(DiagnosticModule module)=>Enabled&&PublicDiagnosticLog.ValidModule(module)&&(Modules&module)!=0;
}
internal readonly record struct DiagnosticEntry(DateTimeOffset Utc,DiagnosticModule Module,DiagnosticCode Code);

internal sealed class PublicDiagnosticLog
{
    internal const int FileLimit=1024*1024;
    internal const int PreviewLimit=200;
    internal const string CurrentFile="diagnostics-current.log";
    internal const string PreviousFile="diagnostics-previous.log";
    internal const string OptionsFile="diagnostics-options.json";
    private const string TimeFormat="yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
    private readonly string _root,_gateName;
    private readonly int _limit;

    internal PublicDiagnosticLog(string root,int limit=FileLimit)
    {
        _root=Path.GetFullPath(root);_limit=Math.Clamp(limit,128,FileLimit);
        _gateName="Local\\NEBULA_Diagnostic_"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_root.ToUpperInvariant())))[..24];
    }
    private string PathFor(string file)=>Path.Combine(_root,file);
    internal static bool ValidModule(DiagnosticModule module)
    {
        int value=(int)module;
        return value>0&&(value&(value-1))==0&&(module&DiagnosticModule.All)==module;
    }
    internal static bool ValidOptions(DiagnosticOptions? value)=>value!=null&&(value.Modules&~DiagnosticModule.All)==0;
    internal static bool ValidEntry(DiagnosticEntry entry)=>ValidModule(entry.Module)&&Enum.IsDefined(entry.Code);
    private static bool SafeFile(string path)=>!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;

    private T Locked<T>(Func<T> action,int wait=1500)
    {
        using var mutex=new Mutex(false,_gateName);
        bool acquired=false;
        try
        {
            try{acquired=mutex.WaitOne(wait);}
            catch(AbandonedMutexException){acquired=true;}
            if(!acquired)throw new IOException("Diagnostics store busy.");
            return action();
        }
        finally{if(acquired)mutex.ReleaseMutex();}
    }

    internal DiagnosticOptions LoadOptions()
    {
        try
        {
            return Locked(()=>
            {
                return ReadOptionsUnchecked();
            });
        }
        catch(Exception){return DiagnosticOptions.Default;}
    }
    private DiagnosticOptions ReadOptionsUnchecked()
    {
        var path=PathFor(OptionsFile);
        if(!File.Exists(path))return DiagnosticOptions.Default;
        if(!SafeFile(path)||new FileInfo(path).Length>4096)return DiagnosticOptions.Default;
        var value=JsonSerializer.Deserialize<DiagnosticOptions>(File.ReadAllBytes(path));
        return ValidOptions(value)?value!:DiagnosticOptions.Default;
    }
    internal void SaveOptions(DiagnosticOptions value)
    {
        if(!ValidOptions(value))throw new InvalidDataException();
        Locked(()=>
        {
            AtomicWrite(PathFor(OptionsFile),JsonSerializer.SerializeToUtf8Bytes(value));
            return true;
        });
    }

    // No free text, exception messages, stack traces, filenames, URLs, titles,
    // station names, user IDs or other source data can enter this interface.
    internal static string Format(DiagnosticEntry entry)
    {
        if(!ValidEntry(entry))throw new InvalidDataException();
        return entry.Utc.ToUniversalTime().ToString(TimeFormat,CultureInfo.InvariantCulture)+" | "+entry.Module+" | "+entry.Code;
    }
    internal static bool SafeLine(string line)
    {
        if(line.Length>100)return false;
        var parts=line.Split(" | ",StringSplitOptions.None);
        if(parts.Length!=3||!DateTimeOffset.TryParseExact(parts[0],TimeFormat,CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out _)||
            !Enum.TryParse<DiagnosticModule>(parts[1],out var module)||!ValidModule(module)||module.ToString()!=parts[1]||
            !Enum.TryParse<DiagnosticCode>(parts[2],out var code)||!Enum.IsDefined(code)||code.ToString()!=parts[2])return false;
        return true;
    }

    internal bool Append(DiagnosticEntry entry,CancellationToken cancel=default,bool requireOptIn=false)
    {
        if(!ValidEntry(entry)||cancel.IsCancellationRequested)return false;
        try
        {
            return Locked(()=>
            {
                if(cancel.IsCancellationRequested||requireOptIn&&!ReadOptionsUnchecked().Accepts(entry.Module))return false;
                string path=PathFor(CurrentFile),old=PathFor(PreviousFile);
                if(!SafeFile(path)||!SafeFile(old))return false;
                byte[] row=Encoding.UTF8.GetBytes(Format(entry)+"\n");
                Directory.CreateDirectory(_root);
                if(File.Exists(path))
                {
                    long size=new FileInfo(path).Length;
                    if(size>_limit)return false; // unexpected external file is never silently truncated
                    if(size+row.Length>_limit)File.Move(path,old,true);
                }
                using var output=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read);
                if(output.Position+row.Length>_limit)return false;
                output.Write(row);
                return true;
            },wait:200);
        }
        catch(Exception){return false;}
    }

    private IEnumerable<string> Lines()
    {
        foreach(string name in new[]{PreviousFile,CurrentFile})
        {
            var path=PathFor(name);
            if(!File.Exists(path))continue;
            if(!SafeFile(path)||new FileInfo(path).Length>_limit)throw new InvalidDataException("Invalid diagnostics file.");
            using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(file.Length>_limit)throw new InvalidDataException("Invalid diagnostics file.");
            using var reader=new StreamReader(file,Encoding.UTF8);
            while(reader.ReadLine() is {} line)
                if(SafeLine(line))yield return line;
        }
    }
    internal string Preview()=>Locked(()=>string.Join("\n",Lines().TakeLast(PreviewLimit)));
    internal void Export(string destination)
    {
        string relative=Path.GetRelativePath(_root,Path.GetFullPath(destination));
        if(relative=="."||!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal))
            throw new InvalidDataException("Diagnostics export must be outside the app store.");
        Locked(()=>
        {
            string value=string.Join("\n",Lines());
            if(value.Length==0)throw new InvalidDataException("No diagnostics.");
            byte[] bytes=Encoding.UTF8.GetBytes(value+"\n");
            if(bytes.Length>2*_limit)throw new InvalidDataException("Diagnostics export too large.");
            AtomicWrite(destination,bytes);return true;
        });
    }
    internal void Clear()
    {
        Locked(()=>
        {
            foreach(string name in new[]{PreviousFile,CurrentFile})
            {
                string path=PathFor(name);
                if(!SafeFile(path))throw new InvalidDataException("Invalid diagnostics file.");
                if(File.Exists(path))File.Delete(path);
            }
            return true;
        });
    }
    private static void AtomicWrite(string path,byte[] bytes)
    {
        string directory=Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        if(!SafeFile(path))throw new InvalidDataException("Invalid diagnostics destination.");
        string tmp=Path.Combine(directory,".nebula-diagnostic-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {file.Write(bytes);file.Flush(true);}
            File.Move(tmp,path,true);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
