using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private bool _backupAvailable,_backupBusy;
    private static string BackupRoot=>PublicBackupStartupScope.Root;
    private string BackupPreviousPath=>Path.Combine(BackupRoot,PublicBackupStore.PreviousFile);

    internal void InitializePublicBackup(PublicRestoreResult result,bool available)
    {
        _backupAvailable=available;
        BackupStatus.Text=result switch
        {
            PublicRestoreResult.Applied=>_resources.GetString("BackupApplied"),
            PublicRestoreResult.FailedRolledBack=>_resources.GetString("BackupRolledBack"),
            PublicRestoreResult.Deferred=>_resources.GetString("BackupQueued"),
            PublicRestoreResult.PendingFailed=>_resources.GetString("BackupFailed"),
            _=>PublicBackupStore.HasPending(BackupRoot)?_resources.GetString("BackupQueued"):""
        };
        RefreshBackupControls();
    }
    private void RefreshBackupControls()
    {
        bool ready=_backupAvailable&&!_backupBusy;
        bool pending=PublicBackupStore.HasPending(BackupRoot);
        BackupExportButton.IsEnabled=ready;
        BackupRestoreButton.IsEnabled=ready&&!pending;
        BackupPreviousButton.IsEnabled=ready&&!pending&&File.Exists(BackupPreviousPath);
        BackupCancelButton.IsEnabled=ready&&pending;
    }
    private bool BeginBackup()
    {
        if(!_backupAvailable||_backupBusy||_liveClosing)return false;
        _backupBusy=true;
        BackupExportButton.IsEnabled=BackupRestoreButton.IsEnabled=BackupPreviousButton.IsEnabled=BackupCancelButton.IsEnabled=false;
        return true;
    }
    private void EndBackup()
    {
        _backupBusy=false;
        if(!_liveClosing)RefreshBackupControls();
    }
    private async void BackupExport_Click(object sender,RoutedEventArgs e)
    {
        if(!BeginBackup())return;
        try
        {
            var picker=new FileSavePicker{SuggestedFileName="Rocky-Media-Center-Windows-Backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")};
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeChoices.Add("JSON",new List<string>{".json"});
            var selected=await picker.PickSaveFileAsync();
            if(selected==null||_liveClosing)return;
            BackupStatus.Text=_resources.GetString("LiveLoading");
            await Task.Run(()=>PublicBackupStore.Export(BackupRoot,selected.Path));
            LogDiagnostic(DiagnosticModule.Backup,DiagnosticCode.Saved);
            if(!_liveClosing)BackupStatus.Text=_resources.GetString("BackupExported");
        }
        catch(Exception){LogDiagnostic(DiagnosticModule.Backup,DiagnosticCode.Failed);if(!_liveClosing)BackupStatus.Text=_resources.GetString("BackupFailed");}
        finally{EndBackup();}
    }
    private async void BackupRestore_Click(object sender,RoutedEventArgs e)
    {
        if(!BeginBackup())return;
        try
        {
            var picker=new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add(".json");
            var selected=await picker.PickSingleFileAsync();
            if(selected==null||_liveClosing)return;
            await PreviewAndQueueBackup(selected.Path);
        }
        catch(Exception){LogDiagnostic(DiagnosticModule.Backup,DiagnosticCode.Failed);if(!_liveClosing)BackupStatus.Text=_resources.GetString("BackupFailed");}
        finally{EndBackup();}
    }
    private async void BackupPrevious_Click(object sender,RoutedEventArgs e)
    {
        if(!BeginBackup())return;
        try{await PreviewAndQueueBackup(BackupPreviousPath);}
        catch(Exception){LogDiagnostic(DiagnosticModule.Backup,DiagnosticCode.Failed);if(!_liveClosing)BackupStatus.Text=_resources.GetString("BackupFailed");}
        finally{EndBackup();}
    }
    private async Task PreviewAndQueueBackup(string file)
    {
        if(PublicBackupStore.HasPending(BackupRoot))throw new InvalidOperationException();
        BackupStatus.Text=_resources.GetString("LiveLoading");
        var backup=await Task.Run(()=>PublicBackupStore.Open(file));
        if(_liveClosing)return;
        var d=backup.Data;
        string summary=string.Format(_resources.GetString("BackupCounts"),d.Playlists.Lists.Count,
            d.Playlists.Lists.Sum(p=>p.Channels.Count),d.GuideOrder.Count,d.TvLogos.Count,d.RadioFavorites.Count,d.BrowserFavorites.Count);
        var body=new TextBlock{Text=_resources.GetString("BackupConfirm")+"\n\n"+summary,TextWrapping=TextWrapping.Wrap};
        var dialog=new ContentDialog
        {
            XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("BackupDialogTitle"),
            Content=new ScrollViewer{MaxHeight=Math.Min(380,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),Content=body},PrimaryButtonText=_resources.GetString("BackupQueueAction"),
            CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close
        };
        if(await dialog.ShowAsync()!=ContentDialogResult.Primary||_liveClosing)
        {
            if(!_liveClosing)BackupStatus.Text=_resources.GetString("RadioDialogCancel");
            return;
        }
        await Task.Run(()=>PublicBackupStore.Queue(BackupRoot,backup));
        LogDiagnostic(DiagnosticModule.Backup,DiagnosticCode.Saved);
        if(!_liveClosing)BackupStatus.Text=_resources.GetString("BackupQueued");
    }

    private async void BackupCancel_Click(object sender,RoutedEventArgs e)
    {
        if(!BeginBackup())return;
        try
        {
            var dialog=new ContentDialog
            {
                XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("BackupCancelActionLabel"),
                Content=_resources.GetString("BackupCancelConfirm"),PrimaryButtonText=_resources.GetString("BackupCancelActionLabel"),
                CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close
            };
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||_liveClosing)return;
            bool cancelled=await Task.Run(()=>PublicBackupStore.CancelPending(BackupRoot));
            if(!_liveClosing)BackupStatus.Text=_resources.GetString(cancelled?"BackupCancelled":"BackupFailed");
        }
        catch(Exception){LogDiagnostic(DiagnosticModule.Backup,DiagnosticCode.Failed);if(!_liveClosing)BackupStatus.Text=_resources.GetString("BackupFailed");}
        finally{EndBackup();}
    }
}
