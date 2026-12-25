namespace Nebula.Windows.Personal;

internal enum PersonalWebProvider { CB,SC,VS }

// The existing Android routes are entry points to provider sites. Windows
// opens the provider's original page, without scraping URLs, spoofing clients
// or bypassing the provider's age, login, payment or media controls.
internal static class PersonalWebPolicy
{
    internal static string Host(PersonalWebProvider provider)=>provider switch
    {
        PersonalWebProvider.CB=>"chaturbate.com",
        PersonalWebProvider.SC=>"stripchat.com",
        PersonalWebProvider.VS=>"xnxx.com",
        _=>throw new ArgumentOutOfRangeException(nameof(provider))
    };
    internal static string Home(PersonalWebProvider provider)=>"https://www."+Host(provider)+"/";
    internal static bool Allowed(PersonalWebProvider provider,string? address)
    {
        if(address=="about:blank")return true;
        if(address==null||address.Length>8192||address.Any(char.IsControl)||
            !Uri.TryCreate(address,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!uri.IsDefaultPort||
            !string.IsNullOrEmpty(uri.UserInfo))return false;
        string host=Host(provider);
        return uri.IdnHost.Equals(host,StringComparison.OrdinalIgnoreCase)||uri.IdnHost.EndsWith("."+host,StringComparison.OrdinalIgnoreCase);
    }
}

// Only fresh app-owned disposable WebView2 directories, not the public
// browser profile or system histories. InPrivate is additionally required.
internal static class PersonalWebWorkspace
{
    internal static string Create(string root)
    {
        PersonalFileStore.CheckDirectory(root);
        string parent=Path.Combine(root,"web-sessions");PersonalFileStore.EnsureDirectory(parent,true);
        string candidate=Path.Combine(parent,Guid.NewGuid().ToString("N"));
        if(Directory.Exists(candidate)||File.Exists(candidate))throw new IOException();
        PersonalFileStore.EnsureDirectory(candidate,true);return candidate;
    }

    internal static bool IsOwned(string root,string path)
    {
        string full=Path.GetFullPath(path),parent=Path.Combine(Path.GetFullPath(root),"web-sessions");
        return string.Equals(Path.GetDirectoryName(full),parent,StringComparison.OrdinalIgnoreCase)&&
            Guid.TryParseExact(Path.GetFileName(full),"N",out _);
    }

    // Called only for a session path created by this instance, after its
    // isolated browser process exits. Fail closed if unexpected file links.
    internal static bool Cleanup(string root,string path)
    {
        try
        {
            if(!IsOwned(root,path))return false;
            if(!Directory.Exists(path))return true;
            PersonalFileStore.CheckDirectory(root);PersonalFileStore.CheckDirectory(Path.GetDirectoryName(path)!);
            PersonalFileStore.CheckDirectory(path);
            var pending=new Stack<string>();pending.Push(path);int count=0;
            while(pending.TryPop(out var folder))
            {
                foreach(string child in Directory.EnumerateFileSystemEntries(folder))
                {
                    if(++count>100000)return false;
                    var attrs=File.GetAttributes(child);
                    if((attrs&FileAttributes.ReparsePoint)!=0)return false;
                    if((attrs&FileAttributes.Directory)!=0)pending.Push(child);
                }
            }
            Directory.Delete(path,true);return true;
        }
        catch(Exception){return false;} // runtime may still hold own files; no global cleanup
    }
}
