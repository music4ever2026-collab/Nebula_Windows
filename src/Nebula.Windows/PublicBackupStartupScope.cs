using System.Security.Cryptography;
using System.Text;

namespace Nebula.Windows;

// All current versions keep a shared read handle for the life of each app window.
// Restore needs the exclusive handle, before any public module preferences load.
// A short startup gate serializes exclusive-to-shared handover across instances.
internal sealed class PublicBackupStartupScope:IDisposable
{
    private FileStream? _running;
    internal PublicRestoreResult Result{get;}
    internal static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NEBULA","Windows");
    private PublicBackupStartupScope(FileStream running,PublicRestoreResult result)
    {_running=running;Result=result;}

    internal static PublicBackupStartupScope Open(string root)
    {
        string full=Path.GetFullPath(root);
        Directory.CreateDirectory(full);
        string name="Local\\NEBULA_PublicBackup_"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(full.ToUpperInvariant())))[..24];
        using var gate=new Mutex(false,name);
        bool acquired=false;
        try
        {
            try{acquired=gate.WaitOne(TimeSpan.FromSeconds(30));}
            catch(AbandonedMutexException){acquired=true;}
            if(!acquired)throw new IOException("Backup startup gate unavailable.");
            string lockFile=Path.Combine(full,"public-app-running.lock");
            if(!File.Exists(lockFile))
            {
                using var created=new FileStream(lockFile,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            }
            if((File.GetAttributes(lockFile)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Invalid backup lock.");
            var result=PublicRestoreResult.None;
            if(PublicBackupStore.HasPending(full))
            {
                try
                {
                    using var exclusive=new FileStream(lockFile,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
                    result=PublicBackupStore.ApplyPending(full);
                }
                catch(IOException)
                {
                    // Another new-version instance is using the public settings.
                    // Never start ordinary modules over an interrupted recovery.
                    result=PublicBackupStore.CanCancelPending(full)?PublicRestoreResult.Deferred:PublicRestoreResult.RecoveryRequired;
                }
            }
            var running=new FileStream(lockFile,FileMode.Open,FileAccess.Read,FileShare.Read);
            return new(running,result);
        }
        finally{if(acquired)gate.ReleaseMutex();}
    }
    public void Dispose()
    {
        _running?.Dispose();_running=null;
    }
}
