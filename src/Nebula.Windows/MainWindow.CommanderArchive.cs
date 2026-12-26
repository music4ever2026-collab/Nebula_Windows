using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private void UpdateCommanderArchiveButtons(CommanderEntry[] selection,bool hasSource,bool hasTarget)
    {
        CommanderPackAction.IsEnabled=hasSource&&hasTarget&&MutableSelection(selection);
        CommanderUnpackAction.IsEnabled=hasSource&&hasTarget&&selection.Length==1&&MutableSelection(selection)&&!selection[0].IsFolder&&
            SupportedArchive(selection[0].Name);
    }
    private static bool SupportedArchive(string name)=>string.Equals(Path.GetExtension(name),".zip",StringComparison.OrdinalIgnoreCase)||CommanderOtherArchives.IsSupported(name);
    private static bool IsZip(string name)=>string.Equals(Path.GetExtension(name),".zip",StringComparison.OrdinalIgnoreCase);
    private static bool IsRar(string name)=>string.Equals(Path.GetExtension(name),".rar",StringComparison.OrdinalIgnoreCase);
    private async void CommanderPackAction_Click(object sender,RoutedEventArgs e)=>await CommanderArchiveAction(false);
    private async void CommanderUnpackAction_Click(object sender,RoutedEventArgs e)=>await CommanderArchiveAction(true);
    private async Task CommanderArchiveAction(bool unpack)
    {
        if(!_commanderPage||_commanderClosing||_commanderDialog)return;
        var source=_commander[_commanderActive];var target=_commander[1-_commanderActive];
        var selected=Chosen(source);string from=source.Path,to=target.Path;
        if(source.Load!=null||target.Load!=null||source.Listing==null||target.Listing==null||!MutableSelection(selected)||
           (unpack&&(selected.Length!=1||selected[0].IsFolder||!SupportedArchive(selected[0].Name))))return;
        long session=_commanderSession;
        _commanderDialog=true;UpdateAllCommanderButtons();
        try
        {
            string suggestion=selected.Length==1?(unpack?Path.GetFileNameWithoutExtension(selected[0].Name):selected[0].Name+".zip"):"Archive.zip";
            var input=new TextBox{Text=suggestion,Header=_resources.GetString(unpack?"CommanderArchiveFolder":"CommanderArchiveName")};
            var level=new Slider{Minimum=0,Maximum=9,StepFrequency=1,Value=5,Header=_resources.GetString("CommanderArchiveLevel")};
            var format=new ComboBox{ItemsSource=new[]{"ZIP","7z"},SelectedIndex=0,Header=_resources.GetString("CommanderArchiveFormat"),HorizontalAlignment=HorizontalAlignment.Stretch};
            var passwordBox=new PasswordBox{Header=_resources.GetString("CommanderZipPassword"),MaxLength=256};
            var confirmationBox=new PasswordBox{Header=_resources.GetString("CommanderZipPasswordRepeat"),MaxLength=256};
            var panel=new StackPanel{Spacing=8};
            var description=_resources.GetString("CommanderSource")+": "+from+"\n"+_resources.GetString("CommanderTarget")+": "+to+
                "\n"+_resources.GetString("CommanderSelected")+": "+selected.Length+"\n"+string.Join("\n",selected.Take(10).Select(e=>e.Name))+
                (selected.Length>10?"\n…":"")+"\n\n"+_resources.GetString(unpack?"CommanderUnpackConfirm":"CommanderPackConfirm");
            panel.Children.Add(new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap});
            if(!unpack)
            {
                panel.Children.Add(format);
                format.SelectionChanged+=(_,_)=>{
                    bool seven=format.SelectedIndex==1;
                    level.Minimum=seven?1:0;level.Header=_resources.GetString(seven?"Commander7zLevel":"CommanderArchiveLevel");
                    string oldExt=seven?".zip":".7z",newExt=seven?".7z":".zip";
                    if(input.Text.EndsWith(oldExt,StringComparison.OrdinalIgnoreCase))input.Text=input.Text[..^oldExt.Length]+newExt;
                };
            }
            panel.Children.Add(input);if(!unpack)panel.Children.Add(level);
            panel.Children.Add(passwordBox);if(!unpack)panel.Children.Add(confirmationBox);
            panel.Children.Add(new TextBlock{Text=_resources.GetString("CommanderZipPasswordHint")+"\n"+_resources.GetString("CommanderOtherArchiveHint"),TextWrapping=TextWrapping.Wrap});
            var modal=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString(unpack?"CommanderUnpackTitle":"CommanderPackTitle"),
                Content=new ScrollViewer{MaxHeight=Math.Min(420,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),Content=panel},PrimaryButtonText=_resources.GetString("CommanderConfirm"),
                CloseButtonText=_resources.GetString("GuideClose"),DefaultButton=ContentDialogButton.Close};
            var choice=await modal.ShowAsync();
            string password=passwordBox.Password;
            bool matches=unpack||password==confirmationBox.Password;
            passwordBox.Password="";confirmationBox.Password="";
            if(choice!=ContentDialogResult.Primary||!SameCommanderSession(session))return;
            if(!matches){CommanderOperationStatus.Text=_resources.GetString("CommanderZipPasswordMismatch");return;}
            string name=input.Text;int compression=(int)level.Value;bool sevenFormat=!unpack&&format.SelectedIndex==1;
            if(password.Length>0&&(sevenFormat||unpack&&IsRar(selected[0].Name))){CommanderOperationStatus.Text=_resources.GetString("CommanderArchiveEncryptionUnsupported");return;}
            if(!CommanderFileOperations.ValidName(name))
            {CommanderOperationStatus.Text=_resources.GetString("CommanderInvalidName");return;}
            string doneLabel=_resources.GetString("CommanderArchiveDone"),workingLabel=_resources.GetString("CommanderWorking");
            await RunCommanderAction(cancel=>
            {
                void Progress(int done,int total)
                {
                    if(done!=total&&done%10!=0)return;
                    DispatcherQueue.TryEnqueue(()=>{if(SameCommanderSession(session)&&!cancel.IsCancellationRequested)
                        CommanderOperationStatus.Text=workingLabel+" "+done+" / "+total;});
                }
                int count;
                if(unpack)count=!IsZip(selected[0].Name)?CommanderOtherArchives.Extract(from,selected[0],to,name,password,cancel,Progress):
                    password.Length==0?CommanderZip.Extract(from,selected[0],to,name,cancel,Progress):
                    CommanderAesZip.Extract(from,selected[0],to,name,password,cancel,Progress);
                else
                {
                    var plan=CommanderFileOperations.PrepareArchive(from,selected,cancel);
                    count=sevenFormat?CommanderOtherArchives.CreateSevenZip(plan,to,name,compression,cancel,Progress):
                        password.Length==0?CommanderZip.Create(plan,to,name,compression,cancel,Progress):
                        CommanderAesZip.Create(plan,to,name,compression,password,cancel,Progress);
                }
                return doneLabel+" "+count;
            });
        }
        catch(Exception ex){if(SameCommanderSession(session))CommanderOperationStatus.Text=_resources.GetString("CommanderOperationError")+" "+ex.Message;}
        finally{_commanderDialog=false;if(!_commanderClosing)UpdateAllCommanderButtons();}
    }
}
