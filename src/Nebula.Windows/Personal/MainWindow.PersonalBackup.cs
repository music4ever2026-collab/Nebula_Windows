using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nebula.Windows.Personal;
using global::Windows.Storage;
using global::Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private async Task<string?> AskPersonalBackupPasswordAsync(bool creating,long revision,CancellationToken cancel)
    {
        var input=new PasswordBox{Header=PT(PersonalLabel.BackupPassword),MaxLength=256,MinHeight=44};
        var repeat=new PasswordBox{Header=PT(PersonalLabel.Confirm),MaxLength=256,MinHeight=44};
        var form=new StackPanel{Spacing=8};
        form.Children.Add(input);if(creating)form.Children.Add(repeat);
        form.Children.Add(PersonalTextBlock(creating?PersonalLabel.BackupPasswordHint:PersonalLabel.BackupRestoreHint));
        if(!PersonalCurrent(revision)||cancel.IsCancellationRequested)return null;
        var label=creating?PersonalLabel.BackupCreate:PersonalLabel.BackupRestore;
        var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=PT(label),Content=BoundedDialogContent(form),
            PrimaryButtonText=PT(label),CloseButtonText=PT(PersonalLabel.Cancel),DefaultButton=ContentDialogButton.Close,IsPrimaryButtonEnabled=false};
        bool valid()=>PersonalBackupArchive.ValidPassword(input.Password,creating)&&(!creating||input.Password==repeat.Password);
        input.PasswordChanged+=(_,_)=>dialog.IsPrimaryButtonEnabled=valid();
        repeat.PasswordChanged+=(_,_)=>dialog.IsPrimaryButtonEnabled=valid();
        _personalActionDialog=dialog;
        try
        {
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||!PersonalCurrent(revision)||cancel.IsCancellationRequested||!valid())return null;
            return input.Password;
        }
        finally
        {
            input.Password="";repeat.Password="";
            if(ReferenceEquals(_personalActionDialog,dialog))_personalActionDialog=null;
        }
    }

    private Task CreatePersonalBackupAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        // Only a manually chosen external folder receives an encrypted backup.
        var picker=new FolderPicker();picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
        var folder=await PersonalPickerAsync<StorageFolder>(async()=>await picker.PickSingleFolderAsync(),revision,cancel);
        if(folder==null||string.IsNullOrEmpty(folder.Path)||!PersonalCurrent(revision))return new(0,0,true);
        string? password=await AskPersonalBackupPasswordAsync(true,revision,cancel);
        if(password==null||!PersonalCurrent(revision))return new(0,0,true);
        try
        {
            string target="NEBULA_Backup_"+DateTime.Now.ToString("yyyyMMdd-HHmmss",System.Globalization.CultureInfo.InvariantCulture)+
                "-"+Guid.NewGuid().ToString("N")[..8]+".NFC";
            var archive=new PersonalBackupArchive(_personalStore!,_personalSession!);
            int done=await Task.Run(()=>archive.Create(folder.Path,target,password,cancel),cancel);
            return new(done,0);
        }
        finally{password=null;}
    });

    private Task RestorePersonalBackupAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        var picker=new FileOpenPicker();picker.FileTypeFilter.Add(".nfc");picker.FileTypeFilter.Add(".zip");
        WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file=await PersonalPickerAsync<StorageFile>(async()=>await picker.PickSingleFileAsync(),revision,cancel);
        if(file==null||string.IsNullOrEmpty(file.Path)||!PersonalCurrent(revision))return new(0,0,true);
        string? password=await AskPersonalBackupPasswordAsync(false,revision,cancel);
        if(password==null||!PersonalCurrent(revision))return new(0,0,true);
        var archive=new PersonalBackupArchive(_personalStore!,_personalSession!);
        PersonalBackupArchive.Validated? plan=null;
        try
        {
            plan=await Task.Run(()=>archive.OpenValidated(file.Path,password,cancel),cancel);
            password=null;
            if(!PersonalCurrent(revision)||cancel.IsCancellationRequested)return new(0,0,true);
            var prompt=new TextBlock{Text=$"{PT(PersonalLabel.BackupRestoreHint)}\n{PT(PersonalLabel.FileCount)}: {plan.Count}\n"+
                $"{plan.Bytes/1048576d:N1} MiB",TextWrapping=TextWrapping.Wrap};
            if(!await PersonalConfirmAsync(PersonalLabel.BackupApply,prompt,revision,cancel))return new(0,0,true);
            var result=await Task.Run(()=>plan.Restore(cancel),cancel);
            return new(result.Done,result.Failed,result.Canceled);
        }
        finally{password=null;plan?.Dispose();}
    });
}
