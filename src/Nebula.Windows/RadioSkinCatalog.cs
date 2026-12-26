namespace Nebula.Windows;

public sealed record RadioSkinChoice(string Key,string Label)
{
    public override string ToString()=>Label;
}

// Persisted public edition allowlist. No Personal identifiers/assets accepted.
public static class RadioSkinCatalog
{
    public static IReadOnlyList<string> Names {get;}=Array.AsReadOnly(new[]{"NEON BARS","NEBULA MUSIC","NEBULA PULSE","NEBULA SKULL BASS","NEBULA VIKING","RETRO LCD","ANALOG RMS","CRT SCOPE"});
    public static IReadOnlyList<RadioSkinChoice> Choices {get;}=Array.AsReadOnly(Names.Select(key=>new RadioSkinChoice(key,key switch
    {
        "NEBULA MUSIC"=>"ROCKY MUSIC",
        "NEBULA PULSE"=>"ROCKY PULSE",
        "NEBULA SKULL BASS"=>"SKULL BASS",
        "NEBULA VIKING"=>"VIKING",
        "RETRO LCD"=>"RMC FLOW",
        _=>key
    })).ToArray());
    public static string Normalize(string? name)=>name=="NEBULA_VIKING"?"NEBULA VIKING":name=="RMC FLOW"?"RETRO LCD":Names.FirstOrDefault(x=>string.Equals(x,name,StringComparison.Ordinal))??Names[0];
    public static bool UsesRetro(string? name)=>Normalize(name) is "RETRO LCD" or "ANALOG RMS" or "CRT SCOPE";
    public static bool UsesSpectrum(string? name)=>Normalize(name)!="NEBULA VIKING";
    public static string Read(string path)
    {
        if(!File.Exists(path))return Names[0];
        var info=new FileInfo(path);
        if(info.Length>128)return Names[0];
        return Normalize(File.ReadAllText(path).Trim());
    }
    public static void Save(string path,string? name)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool owned=false;
        try
        {
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {owned=true;byte[] content=System.Text.Encoding.UTF8.GetBytes(Normalize(name));output.Write(content);output.Flush(true);}
            File.Move(temporary,path,true);owned=false;
        }
        finally{if(owned)File.Delete(temporary);}
    }
}
