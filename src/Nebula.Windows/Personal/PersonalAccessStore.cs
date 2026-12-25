using System.Security.Cryptography;
using System.Text.Json;

namespace Nebula.Windows.Personal;

internal enum PersonalCredentialState { New,Configured,Unavailable }

// Convenience gate for the app UI, not encryption of the files. A separate
// salt+PBKDF2 verifier is stored; no plaintext credential or access history.
internal sealed class PersonalAccessStore(string directory)
{
    internal const int Iterations=180000;
    private const int SaltLength=16,HashLength=32,MaxBytes=4096;
    private string PathName=>Path.Combine(directory,"access.json");
    private sealed record Credential(int Version,byte[] Salt,byte[] Hash);

    internal static bool ValidNewPassword(string? value)
    {
        if(value==null||value.Length>128||string.IsNullOrWhiteSpace(value))return false;
        return value.All(c=>c is >= '0' and <= '9')?value.Length>=6:value.Length>=8;
    }

    private Credential? Read()
    {
        try
        {
            if((File.GetAttributes(PathName)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Personal gate reparse point.");
            using var stream=new FileStream(PathName,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(stream.Length<=0||stream.Length>MaxBytes)throw new InvalidDataException("Personal gate size.");
            var value=JsonSerializer.Deserialize<Credential>(stream,new JsonSerializerOptions{MaxDepth=8});
            if(value?.Version!=1||value.Salt?.Length!=SaltLength||value.Hash?.Length!=HashLength)
                throw new InvalidDataException("Personal gate unavailable.");
            return value;
        }
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }

    internal PersonalCredentialState State()
    {
        try
        {
            PersonalFileStore.CheckDirectory(directory);
            return Read()!=null?PersonalCredentialState.Configured:PersonalCredentialState.New;
        }
        catch(FileNotFoundException){return PersonalCredentialState.New;}
        catch(DirectoryNotFoundException){return PersonalCredentialState.New;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {return PersonalCredentialState.Unavailable;}
    }

    internal bool TryCreate(string password)
    {
        if(!ValidNewPassword(password))return false;
        PersonalFileStore.EnsureDirectory(directory,true);
        if(State()!=PersonalCredentialState.New)return false;
        // A missing gate must not silently unlock existing personal files.
        foreach(var name in new[]{"files","playlists"})
        {
            var files=Path.Combine(directory,name);
            if(Directory.Exists(files))
            {
                PersonalFileStore.CheckDirectory(files);
                if(Directory.EnumerateFileSystemEntries(files,"*",SearchOption.TopDirectoryOnly).Any())return false;
            }
        }
        var salt=RandomNumberGenerator.GetBytes(SaltLength);
        var hash=Rfc2898DeriveBytes.Pbkdf2(password,salt,Iterations,HashAlgorithmName.SHA256,HashLength);
        var temporary=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var target=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(target,new Credential(1,salt,hash));
                target.Flush(true);
            }
            File.Move(temporary,PathName,false);return true;
        }
        catch(IOException){return false;}
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
            try{File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    internal bool Verify(string password)
    {
        if(!ValidNewPassword(password))return false;
        try
        {
            PersonalFileStore.CheckDirectory(directory);
            var value=Read();
            if(value==null)return false;
            var actual=Rfc2898DeriveBytes.Pbkdf2(password,value.Salt,Iterations,HashAlgorithmName.SHA256,HashLength);
            try{return CryptographicOperations.FixedTimeEquals(actual,value.Hash);}
            finally{CryptographicOperations.ZeroMemory(actual);}
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {return false;}
    }
}

internal sealed class PersonalSession
{
    private readonly object _gate=new();
    private readonly PersonalAccessStore _access;
    private bool _unlocked;
    private long _generation;
    private int _failed;
    private DateTimeOffset _retryAfter;
    internal PersonalSession(PersonalAccessStore access)=>_access=access;
    internal bool IsUnlocked{get{lock(_gate)return _unlocked;}}
    internal bool SetupOrUnlock(string password,bool create=false,DateTimeOffset? now=null)
    {
        var time=now??DateTimeOffset.UtcNow;
        long attempt;
        lock(_gate)
        {
            if(time<_retryAfter)return false;
            _unlocked=false;attempt=++_generation;
        }
        // PBKDF2 and disk I/O do not block Lock() on the UI thread.
        bool ok=create?_access.TryCreate(password):_access.Verify(password);
        lock(_gate)
        {
            if(_generation!=attempt)return false; // lock or newer attempt won
            if(!ok)
            {
                _unlocked=false;++_generation;
                if(++_failed>=3){_failed=0;_retryAfter=time.AddSeconds(15);}
                return false;
            }
            _failed=0;_retryAfter=default;_unlocked=true;++_generation;return true;
        }
    }
    internal void Lock(){lock(_gate){_unlocked=false;++_generation;}}
    internal long Lease(){lock(_gate){if(!_unlocked)throw new InvalidOperationException("Personal area locked.");return _generation;}}
    internal bool Current(long generation){lock(_gate)return _unlocked&&_generation==generation;}
    internal void Commit(long generation,Action action)
    {
        lock(_gate)
        {
            if(!_unlocked||_generation!=generation)throw new OperationCanceledException("Personal area locked.");
            action();
        }
    }
}
