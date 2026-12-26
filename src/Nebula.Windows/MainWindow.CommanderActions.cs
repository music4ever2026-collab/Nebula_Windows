using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private CancellationTokenSource? _commanderOperationCancel;
    private static CommanderEntry[] Chosen(CommanderPane pane)=>pane.Files.SelectedItems.OfType<CommanderEntry>().ToArray();
    private static bool MutableSelection(CommanderEntry[] selection)=>selection.Length>0&&selection.Length<=CommanderLibrary.OperationSelectionLimit&&selection.All(CommanderLibrary.BulkSelectable);
    private void UpdateCommanderActions(CommanderPane pane,bool ready)
    {
        if(pane.Index!=_commanderActive)return;
        var selected=Chosen(pane);
        bool hasSource=ready&&pane.Listing!=null;
        bool hasTarget=_commander[1-pane.Index].Listing!=null&&_commander[1-pane.Index].Load==null&&
            !string.Equals(pane.Path,_commander[1-pane.Index].Path,StringComparison.OrdinalIgnoreCase);
        CommanderRenameAction.IsEnabled=hasSource&&selected.Length==1&&MutableSelection(selected);
        CommanderCopyAction.IsEnabled=hasSource&&hasTarget&&MutableSelection(selected);
        CommanderMoveAction.IsEnabled=CommanderCopyAction.IsEnabled;
        bool needTarget=hasSource&&MutableSelection(selected)&&!hasTarget;
        bool tooMany=hasSource&&selected.Length>CommanderLibrary.OperationSelectionLimit;
        CommanderTransferHint.Text=tooMany?_resources.GetString("CommanderSelectionLimit"):needTarget?_resources.GetString("CommanderTargetHint"):string.Empty;
        CommanderTransferHint.Visibility=needTarget||tooMany?Visibility.Visible:Visibility.Collapsed;
        CommanderRecycleAction.IsEnabled=hasSource&&MutableSelection(selected);
        CommanderNewFolderAction.IsEnabled=hasSource;
        // ZIP creation/extraction may safely target the same directory if the chosen name is new.
        UpdateCommanderArchiveButtons(selected,hasSource,_commander[1-pane.Index].Listing!=null&&_commander[1-pane.Index].Load==null);
        CommanderCancelAction.IsEnabled=_commanderOperationCancel!=null&&!_commanderOperationCancel.IsCancellationRequested;
    }
    private void CommanderCancelAction_Click(object sender,RoutedEventArgs e)
    {
        _commanderOperationCancel?.Cancel();
        CommanderCancelAction.IsEnabled=false;
        CommanderOperationStatus.Text=_resources.GetString("CommanderCancelPending");
    }
    private async void CommanderRenameAction_Click(object sender,RoutedEventArgs e)=>await CommanderNameAction(true);
    private async void CommanderNewFolderAction_Click(object sender,RoutedEventArgs e)=>await CommanderNameAction(false);
    private async Task CommanderNameAction(bool rename)
    {
        if(!_commanderPage||_commanderClosing||_commanderDialog)return;
        var source=_commander[_commanderActive];var items=Chosen(source);string folder=source.Path;
        if(source.Load!=null||source.Listing==null||(rename&&(items.Length!=1||!MutableSelection(items))))return;
        var session=_commanderSession;
        _commanderDialog=true;UpdateAllCommanderButtons();
        try
        {
            var input=new TextBox{Text=rename?items[0].Name:"",PlaceholderText=_resources.GetString("CommanderName")};
            var panel=new StackPanel{Spacing=8};
            panel.Children.Add(new TextBlock{Text=folder,TextWrapping=TextWrapping.Wrap,FlowDirection=FlowDirection.LeftToRight});
            panel.Children.Add(input);
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString(rename?"CommanderRenameTitle":"CommanderFolderTitle"),
                Content=BoundedDialogContent(panel),PrimaryButtonText=_resources.GetString("CommanderConfirm"),CloseButtonText=_resources.GetString("GuideClose"),DefaultButton=ContentDialogButton.Close};
            StyleRmcDialog(dialog);
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||!SameCommanderSession(session))return;
            string name=input.Text;
            if(!CommanderFileOperations.ValidName(name))
            {CommanderOperationStatus.Text=_resources.GetString("CommanderInvalidName");return;}
            string doneLabel=_resources.GetString("CommanderOperationDone");
            await RunCommanderAction(cancel=>
            {
                if(rename)CommanderFileOperations.Rename(folder,items[0],name,cancel);
                else CommanderFileOperations.CreateFolder(folder,name,cancel);
                return doneLabel;
            });
        }
        catch(Exception ex){if(SameCommanderSession(session))CommanderOperationStatus.Text=_resources.GetString("CommanderOperationError")+" "+ex.Message;}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
    private bool SameCommanderSession(long session)=>_commanderPage&&!_commanderClosing&&session==_commanderSession;
    private async void CommanderCopyAction_Click(object sender,RoutedEventArgs e)=>await CommanderTransfer(false);
    private async void CommanderMoveAction_Click(object sender,RoutedEventArgs e)=>await CommanderTransfer(true);
    private async Task CommanderTransfer(bool move)
    {
        if(!_commanderPage||_commanderClosing||_commanderDialog)return;
        var source=_commander[_commanderActive];var target=_commander[1-_commanderActive];
        var selected=Chosen(source);string from=source.Path,to=target.Path;
        if(source.Load!=null||target.Load!=null||source.Listing==null||target.Listing==null||!MutableSelection(selected)||
           string.Equals(from,to,StringComparison.OrdinalIgnoreCase))return;
        long session=_commanderSession;
        _commanderDialog=true;UpdateAllCommanderButtons();
        try
        {
            var summary=_resources.GetString("CommanderSource")+": "+from+"\n"+_resources.GetString("CommanderTarget")+": "+to+
                "\n"+_resources.GetString("CommanderSelected")+": "+selected.Length+"\n"+string.Join("\n",selected.Take(12).Select(x=>x.Name))+
                (selected.Length>12?"\n…":"")+"\n\n"+_resources.GetString(move?"CommanderMoveConfirm":"CommanderCopyConfirm");
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString(move?"CommanderMoveTitle":"CommanderCopyTitle"),
                Content=new ScrollViewer{MaxHeight=Math.Min(380,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),Content=new TextBlock{Text=summary,TextWrapping=TextWrapping.Wrap}},
                PrimaryButtonText=_resources.GetString("CommanderConfirm"),CloseButtonText=_resources.GetString("GuideClose"),DefaultButton=ContentDialogButton.Close};
            StyleRmcDialog(dialog);
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||!SameCommanderSession(session))return;
            string doneLabel=_resources.GetString("CommanderCopyDone"),workingLabel=_resources.GetString("CommanderWorking");
            string kept=_resources.GetString("CommanderSourceKept"),unknown=_resources.GetString("CommanderRemovalUnknown");
            var labels=RemovalLabels();
            var owner=WinRT.Interop.WindowNative.GetWindowHandle(this);
            await RunCommanderAction(cancel=>
            {
                var removal=move?CommanderFileOperations.PrepareRemoval(from,selected,cancel):null;
                var plan=CommanderFileOperations.Prepare(from,to,selected,cancel);
                var count=CommanderFileOperations.Copy(plan,cancel,(done,total)=>
                {
                    if(done!=total&&done%10!=0)return;
                    DispatcherQueue.TryEnqueue(()=>{if(SameCommanderSession(session)&&!cancel.IsCancellationRequested)
                        CommanderOperationStatus.Text=workingLabel+" "+done+" / "+total;});
                });
                string result=doneLabel+" "+count;
                if(removal==null)return result;
                bool shellStarted=false;
                try
                {
                    var recycled=CommanderFileOperations.CompleteMove(plan,removal,cancel,(r,copy,ct)=>
                    {
                        shellStarted=true;
                        return CommanderRecycle.Run(r,copy,owner,ct);
                    });
                    return result+" · "+FormatRemoval(recycled,labels);
                }
                catch(Exception ex)
                {
                    // Verification failure is before the shell is called. A shell
                    // exception, on the other hand, must not be reported as 'all kept'.
                    return result+" · "+(shellStarted?unknown:kept)+" "+ex.Message;
                }
            });
        }
        catch(Exception ex){if(SameCommanderSession(session))CommanderOperationStatus.Text=_resources.GetString("CommanderOperationError")+" "+ex.Message;}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
    private sealed record CommanderRemovalLabels(string Recycled,string Removed,string Remaining,string Unknown);
    private CommanderRemovalLabels RemovalLabels()=>new(_resources.GetString("CommanderRecycled"),_resources.GetString("CommanderRemoved"),_resources.GetString("CommanderRemaining"),_resources.GetString("CommanderRemovalUnknown"));
    private static string FormatRemoval(CommanderRemovalOutcome result,CommanderRemovalLabels labels)
        =>labels.Recycled+" "+result.Recycled+" · "+labels.Removed+" "+result.Removed+" · "+labels.Remaining+" "+result.Remaining+
            (result.Error==null?"":" · "+result.Error)+(result.Removed!=result.Recycled?" · "+labels.Unknown:"");
    private async void CommanderRecycleAction_Click(object sender,RoutedEventArgs e)
    {
        if(!_commanderPage||_commanderClosing||_commanderDialog)return;
        var source=_commander[_commanderActive];var selected=Chosen(source);string folder=source.Path;
        if(source.Load!=null||source.Listing==null||!MutableSelection(selected))return;
        long session=_commanderSession;
        _commanderDialog=true;UpdateAllCommanderButtons();
        try
        {
            var summary=_resources.GetString("CommanderSource")+": "+folder+"\n"+_resources.GetString("CommanderSelected")+": "+selected.Length+
                "\n"+string.Join("\n",selected.Take(12).Select(x=>x.Name))+(selected.Length>12?"\n…":"")+
                "\n\n"+_resources.GetString("CommanderRecycleConfirm");
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("CommanderRecycleTitle"),
                Content=new ScrollViewer{MaxHeight=Math.Min(380,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),Content=new TextBlock{Text=summary,TextWrapping=TextWrapping.Wrap}},
                PrimaryButtonText=_resources.GetString("CommanderConfirm"),CloseButtonText=_resources.GetString("GuideClose"),DefaultButton=ContentDialogButton.Close};
            StyleRmcDialog(dialog);
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||!SameCommanderSession(session))return;
            var labels=RemovalLabels();
            var owner=WinRT.Interop.WindowNative.GetWindowHandle(this);
            await RunCommanderAction(cancel=>
            {
                var plan=CommanderFileOperations.PrepareRemoval(folder,selected,cancel);
                try{return FormatRemoval(CommanderRecycle.Run(plan,null,owner,cancel),labels);}
                catch(Exception ex){return labels.Unknown+" "+ex.Message;}
            });
        }
        catch(Exception ex){if(SameCommanderSession(session))CommanderOperationStatus.Text=_resources.GetString("CommanderOperationError")+" "+ex.Message;}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
    private async Task RunCommanderAction(Func<CancellationToken,string> action)
    {
        var session=_commanderSession;
        var cancel=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        _commanderOperationCancel=cancel;
        LogDiagnostic(DiagnosticModule.Commander,DiagnosticCode.Started);
        CommanderCancelAction.Visibility=Visibility.Visible;CommanderOperationStatus.Text=_resources.GetString("CommanderWorking");
        UpdateAllCommanderButtons();
        string result;
        try{result=await Task.Run(()=>action(cancel.Token),cancel.Token);}
        catch(CommanderCopyException ex)
        {
            LogDiagnostic(DiagnosticModule.Commander,ex.InnerException is OperationCanceledException?DiagnosticCode.Cancelled:DiagnosticCode.Failed);
            result=(ex.InnerException is OperationCanceledException?_resources.GetString("CommanderCancelled"):_resources.GetString("CommanderOperationError")+" "+ex.Message)
                +" "+_resources.GetString("CommanderCopyDone")+" "+ex.Published+". "+_resources.GetString("CommanderSourceKept")
                +(ex.Leftover==null?"":" "+_resources.GetString("CommanderTemporary")+" "+ex.Leftover);
        }
        catch(CommanderArchiveException ex)
        {
            LogDiagnostic(DiagnosticModule.Commander,ex.InnerException is OperationCanceledException?DiagnosticCode.Cancelled:DiagnosticCode.Failed);
            result=(ex.InnerException is OperationCanceledException?_resources.GetString("CommanderCancelled"):_resources.GetString("CommanderOperationError")+" "+ex.Message)
                +" "+_resources.GetString("CommanderSourceKept")+(ex.Temporary==null?"":" "+_resources.GetString("CommanderTemporary")+" "+ex.Temporary);
        }
        catch(OperationCanceledException){LogDiagnostic(DiagnosticModule.Commander,DiagnosticCode.Cancelled);result=_resources.GetString("CommanderCancelled");}
        catch(Exception ex){LogDiagnostic(DiagnosticModule.Commander,DiagnosticCode.Failed);result=_resources.GetString("CommanderOperationError")+" "+ex.Message;}
        finally
        {
            LogDiagnostic(DiagnosticModule.Commander,DiagnosticCode.Stopped);
            _commanderOperationCancel=null;cancel.Dispose();
            if(!_commanderClosing){CommanderCancelAction.Visibility=Visibility.Collapsed;UpdateAllCommanderButtons();}
        }
        if(!SameCommanderSession(session))return;
        CommanderOperationStatus.Text=result;
        // A failed operation may have created completed targets, so refresh both panes.
        await Task.WhenAll(_commander.Select(p=>LoadCommanderAsync(p,p.Path,false)));
        if(SameCommanderSession(session))CommanderOperationStatus.Text=result;
    }
}
