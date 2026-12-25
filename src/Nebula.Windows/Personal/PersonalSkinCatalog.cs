namespace Nebula.Windows.Personal;

// Compiled only in Personal. The normal allowlist continues to reject this
// selection and never reads the Personal preference file.
internal static class PersonalSkinCatalog
{
    internal const string Djane="NEBULA DJANE";
    internal static IReadOnlyList<string> Names {get;}=Array.AsReadOnly(
        RadioSkinCatalog.Names.Take(RadioSkinCatalog.Names.Count-1).Append(Djane).Append(RadioSkinCatalog.Names[^1]).ToArray());
    internal static string Normalize(string? name)=>name==Djane?Djane:RadioSkinCatalog.Normalize(name);
    internal static bool UsesSpectrum(string? name)=>Normalize(name)==Djane||RadioSkinCatalog.UsesSpectrum(name);
    internal static string PreferencePath(string standard)=>standard+".personal";
    internal static string Read(string standard)
    {
        string path=PreferencePath(standard);
        if(!File.Exists(path))return RadioSkinCatalog.Read(standard);
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||new FileInfo(path).Length>128)return Names[0];
        return Normalize(File.ReadAllText(path).Trim());
    }
    internal static void Save(string standard,string? name)
    {
        string path=PreferencePath(standard);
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
    internal static float Band(ReadOnlySpan<float> bands,int i)=>i>=0&&i<bands.Length&&float.IsFinite(bands[i])?Math.Clamp(bands[i],0,1):0;
    internal static float Mean(ReadOnlySpan<float> bands,int first,int count)
    {
        float total=0;for(int n=0;n<count;n++)total+=Band(bands,first+n);return count>0?total/count:0;
    }
}
