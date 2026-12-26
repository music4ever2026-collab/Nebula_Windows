using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Nebula.Windows.Personal;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private CancellationTokenSource? _personalOperation;
    private ContentDialog? _personalActionDialog;
    private bool _personalOperationBusy,_personalOwnedPicker,_personalWindowActive=true;
    private Button? _personalImportAction,_personalExportAction,_personalRenameAction,_personalDeleteAction,_personalSelectAction,_personalCancelAction,_personalBackupAction,_personalRestoreAction;

    private sealed record PersonalActionResult(int Done,int Failed,bool Canceled=false);

    private bool PersonalCurrent(long revision)=>!_personalClosing&&_personalActive&&
        _personalSession?.IsUnlocked==true&&revision==_personalViewRevision;

    private Button PersonalActionButton(PersonalLabel label,string glyph,Action action)
    {
        var panel=new StackPanel{Spacing=5,Orientation=Orientation.Horizontal};
        panel.Children.Add(new FontIcon{Glyph=glyph,FontSize=18});
        panel.Children.Add(new TextBlock{Text=PT(label),VerticalAlignment=VerticalAlignment.Center});
        var button=new Button{Content=panel,MinHeight=44};
        AutomationProperties.SetName(button,PT(label));ToolTipService.SetToolTip(button,PT(label));
        button.Click+=(_,_)=>action();return button;
    }

    private FrameworkElement BuildPersonalActions()
    {
        var panel=new StackPanel{Spacing=6,Orientation=Orientation.Horizontal};
        _personalImportAction=PersonalActionButton(PersonalLabel.Import,"\uE710",()=>_=ImportPersonalAsync());
        _personalExportAction=PersonalActionButton(PersonalLabel.Export,"\uE74E",()=>_=ExportPersonalAsync());
        _personalRenameAction=PersonalActionButton(PersonalLabel.Rename,"\uE70F",()=>_=RenamePersonalAsync());
        _personalDeleteAction=PersonalActionButton(PersonalLabel.Delete,"\uE74D",()=>_=DeletePersonalAsync());
        _personalSelectAction=PersonalButton(PersonalLabel.SelectAll);
        _personalSelectAction.Click+=(_,_)=>TogglePersonalSelection();
        _personalCancelAction=PersonalActionButton(PersonalLabel.Cancel,"\uE711",()=>_personalOperation?.Cancel());
        _personalBackupAction=PersonalActionButton(PersonalLabel.BackupCreate,"\uE74E",()=>_=CreatePersonalBackupAsync());
        _personalRestoreAction=PersonalActionButton(PersonalLabel.BackupRestore,"\uE777",()=>_=RestorePersonalBackupAsync());
        foreach(var button in new[]{_personalImportAction,_personalExportAction,_personalRenameAction,_personalDeleteAction,_personalSelectAction,_personalBackupAction,_personalRestoreAction,_personalCancelAction})panel.Children.Add(button);
        return new ScrollViewer{HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=panel};
    }

    private PersonalItem[] PersonalSelection()=>_personalFiles?.SelectedItems.OfType<PersonalItem>().ToArray()??[];

    private void TogglePersonalSelection()
    {
        if(_personalFiles==null||PersonalPlaylistMode||PersonalCbMode||_personalOperationBusy||_personalSession?.IsUnlocked!=true)return;
        if(_personalFiles.SelectedItems.Count==_personalFiles.Items.Count)_personalFiles.SelectedItems.Clear();
        else _personalFiles.SelectAll();
        UpdatePersonalActions();
    }

    private void UpdatePersonalActions()
    {
        if(_personalImportAction==null||_personalCategory==null||_personalFiles==null)return;
        bool ready=_personalActive&&!_personalClosing&&_personalSession?.IsUnlocked==true&&!_personalOperationBusy;
        int selected=PersonalPlaylistMode||PersonalCbMode||PersonalWebMode?(_personalFiles.SelectedItem==null?0:1):_personalFiles.SelectedItems.Count;
        _personalCategory.IsEnabled=ready;_personalFiles.IsEnabled=ready;
        _personalImportAction.IsEnabled=ready;
        _personalBackupAction!.IsEnabled=_personalRestoreAction!.IsEnabled=ready;
        _personalExportAction!.IsEnabled=_personalDeleteAction!.IsEnabled=ready&&selected>0;
        _personalRenameAction!.IsEnabled=ready&&selected==1;
        _personalSelectAction!.IsEnabled=ready&&_personalFiles.Items.Count>0;
        _personalSelectAction.Content=PT(selected>0&&selected==_personalFiles.Items.Count?PersonalLabel.ClearSelection:PersonalLabel.SelectAll);
        _personalCancelAction!.IsEnabled=_personalOperationBusy&&_personalOperation?.IsCancellationRequested==false;
        UpdatePersonalPlaylistActions(ready);UpdatePersonalCbButtons();
    }

    private void CancelPersonalOperations()
    {
        try{_personalOperation?.Cancel();}catch(ObjectDisposedException){}
        try{_personalActionDialog?.Hide();}catch(Exception){}
    }

    private async Task RunPersonalOperationAsync(Func<long,CancellationToken,Task<PersonalActionResult>> operation)
    {
        if(_personalOperationBusy||!PersonalCurrent(_personalViewRevision))return;
        long revision=_personalViewRevision;
        using var cancel=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        _personalOperation=cancel;_personalOperationBusy=true;SetPersonalExpanded(false);ClearPersonalPreview();UpdatePersonalActions();
        _personalListStatus!.Text=PT(PersonalLabel.Working);
        try
        {
            PersonalActionResult result;
            try{result=await operation(revision,cancel.Token);}
            catch(OperationCanceledException){result=new(0,0,true);}
            catch(Exception){result=new(0,1);}
            if(!PersonalCurrent(revision))return;
            await RefreshPersonalListAsync();
            if(!PersonalCurrent(revision))return;
            _personalListStatus!.Text=$"{PT(PersonalLabel.Done)}: {result.Done} · {PT(PersonalLabel.ActionFailed)}: {result.Failed}"+
                (result.Canceled?" · "+PT(PersonalLabel.ActionCanceled):"");
        }
        finally
        {
            if(ReferenceEquals(_personalOperation,cancel))_personalOperation=null;
            _personalOperationBusy=false;UpdatePersonalActions();
        }
    }

    // Only the OS picker itself temporarily suppresses automatic deactivation
    // lock; obscure the private list while it is open. If the app is not
    // active when it returns, lock instead of acting on stale selection.
    private async Task<T?> PersonalPickerAsync<T>(Func<Task<T?>> pick,long revision,CancellationToken cancel) where T:class
    {
        if(!PersonalCurrent(revision)||cancel.IsCancellationRequested)return null;
        _personalOwnedPicker=true;
        if(_personalManager!=null)_personalManager.Visibility=Visibility.Collapsed;
        try{return await pick();}
        finally
        {
            if(!_personalWindowActive&&PersonalCurrent(revision)&&!_personalClosing)
                await Task.Delay(150);
            _personalOwnedPicker=false;
            if(PersonalCurrent(revision)&&_personalWindowActive)
            {
                if(_personalManager!=null)_personalManager.Visibility=Visibility.Visible;
            }
            else if(_personalActive&&!_personalClosing)LockPersonalView();
        }
    }

    private async Task<PersonalActionResult> PersonalBatchAsync<T>(IEnumerable<T> items,Func<T,Task> handler,long revision,CancellationToken cancel)
    {
        int done=0,failed=0;
        foreach(var item in items)
        {
            if(cancel.IsCancellationRequested||!PersonalCurrent(revision))return new(done,failed,true);
            try{await handler(item);done++;}
            catch(OperationCanceledException){return new(done,failed,true);}
            catch(Exception){failed++;}
            if(PersonalCurrent(revision))_personalListStatus!.Text=$"{PT(PersonalLabel.Done)}: {done} · {PT(PersonalLabel.ActionFailed)}: {failed}";
        }
        return new(done,failed);
    }

    private Task ImportPersonalAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        if(_personalCategory?.SelectedIndex is not (>=0 and <=2))return new(0,1);
        var category=(PersonalCategory)_personalCategory.SelectedIndex;
        var picker=new FileOpenPicker();
        picker.FileTypeFilter.Add("*");WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
        var files=await PersonalPickerAsync<IReadOnlyList<global::Windows.Storage.StorageFile>>(async()=>await picker.PickMultipleFilesAsync(),revision,cancel);
        if(files==null||files.Count==0||!PersonalCurrent(revision)||cancel.IsCancellationRequested)return new(0,0,true);
        return await PersonalBatchAsync(files,async file=>
        {
            if(string.IsNullOrEmpty(file.Path))throw new IOException();
            await _personalStore!.ImportCopyAsync(category,file.Path,cancel);
        },revision,cancel);
    });

    private Task ExportPersonalAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        var selected=PersonalSelection();if(selected.Length==0)return new(0,1);
        var picker=new FolderPicker();
        picker.FileTypeFilter.Add("*");WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
        var folder=await PersonalPickerAsync<global::Windows.Storage.StorageFolder>(async()=>await picker.PickSingleFolderAsync(),revision,cancel);
        if(folder==null||string.IsNullOrEmpty(folder.Path)||!PersonalCurrent(revision)||cancel.IsCancellationRequested)return new(0,0,true);
        return await PersonalBatchAsync(selected,async item=>await _personalStore!.ExportAsync(item,Path.Combine(folder.Path,item.Name),cancel),revision,cancel);
    });

    private async Task<bool> PersonalConfirmAsync(PersonalLabel title,object content,long revision,CancellationToken cancel)
    {
        if(!PersonalCurrent(revision)||cancel.IsCancellationRequested)return false;
        var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=PT(title),
            Content=content is UIElement element?BoundedDialogContent(element):content,PrimaryButtonText=PT(title),CloseButtonText=PT(PersonalLabel.Cancel),DefaultButton=ContentDialogButton.Close};
        _personalActionDialog=dialog;
        try{return await dialog.ShowAsync()==ContentDialogResult.Primary&&PersonalCurrent(revision)&&!cancel.IsCancellationRequested;}
        finally{if(ReferenceEquals(_personalActionDialog,dialog))_personalActionDialog=null;}
    }

    private Task RenamePersonalAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        var selected=PersonalSelection();if(selected.Length!=1)return new(0,1);
        var item=selected[0];
        var input=new TextBox{Header=PT(PersonalLabel.NewName),Text=item.Name,MaxLength=200};
        if(!await PersonalConfirmAsync(PersonalLabel.Rename,input,revision,cancel))return new(0,0,true);
        string name=input.Text.Trim();
        if(name==item.Name)return new(0,0);
        return await PersonalBatchAsync(selected,entry=>Task.Run(()=>{cancel.ThrowIfCancellationRequested();_personalStore!.Rename(entry,name);},cancel),revision,cancel);
    });

    private Task DeletePersonalAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        var selected=PersonalSelection();if(selected.Length==0)return new(0,1);
        var content=new TextBlock{Text=$"{PT(PersonalLabel.ConfirmDeleteHint)}\n{PT(PersonalLabel.FileCount)}: {selected.Length}",TextWrapping=TextWrapping.Wrap};
        if(!await PersonalConfirmAsync(PersonalLabel.ConfirmDelete,content,revision,cancel))return new(0,0,true);
        return await PersonalBatchAsync(selected,entry=>Task.Run(()=>{cancel.ThrowIfCancellationRequested();_personalStore!.DeleteConfirmed(entry);},cancel),revision,cancel);
    });
}
