namespace Nebula.Windows;

internal static class LanguagePreferenceStore
{
    internal static readonly string[] SupportedLanguages=
        ["de-DE","en-US","ar","fr","tr","am","ru","ce","fa","lv"];
    private static readonly string PreferencePath=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NEBULA","Windows","language.txt");

    internal static string? Normalize(string? value)=>SupportedLanguages.FirstOrDefault(
        lang=>string.Equals(lang,value?.Trim(),StringComparison.OrdinalIgnoreCase));
    internal static bool IsRtl(string? language)=>Normalize(language) is "ar" or "fa";
    internal static string SystemLanguage(string twoLetters)=>twoLetters.ToLowerInvariant() switch
    {
        "de"=>"de-DE","en"=>"en-US",
        "ar" or "fr" or "tr" or "am" or "ru" or "ce" or "fa" or "lv"=>twoLetters.ToLowerInvariant(),
        _=>"de-DE"
    };
    public static string GetSystemLanguage()=>SystemLanguage(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    public static string? Load()=>Read(PreferencePath);
    public static bool Save(string language)=>Write(PreferencePath,language);

    internal static string? Read(string path)
    {
        try
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
            using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(file.Length<=0||file.Length>64)return null;
            using var reader=new StreamReader(file);
            return Normalize(reader.ReadToEnd());
        }
        catch(IOException){return null;}
        catch(UnauthorizedAccessException){return null;}
    }
    internal static bool Write(string path,string language)
    {
        string? normalized=Normalize(language);
        if(normalized==null)return false;
        string? temporary=null;
        try
        {
            var directory=Path.GetDirectoryName(Path.GetFullPath(path))!;
            Directory.CreateDirectory(directory);
            try{if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;}
            catch(FileNotFoundException){}
            temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temporary,normalized);
            File.Move(temporary,path,true);return true;
        }
        catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
        finally
        {
            if(temporary!=null)try{File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
