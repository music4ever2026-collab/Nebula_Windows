using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private PublicDiagnosticService? _diagnostics;
    private readonly Dictionary<DiagnosticModule,CheckBox> _diagnosticChecks=new();
    private bool _diagnosticBusy;

    private void LogDiagnostic(DiagnosticModule module,DiagnosticCode code)=>_diagnostics?.Record(module,code);

    internal void InitializeDiagnostics(PublicDiagnosticService? service)
    {
        _diagnostics=service;
        if(service==null)
        {
            DiagnosticStatus.Text=_resources.GetString("DiagnosticFailed");return;
        }
        var modules=new (DiagnosticModule Module,string Key)[]
        {
            (DiagnosticModule.App,"DiagnosticApp"),(DiagnosticModule.LiveTv,"PageLive"),
            (DiagnosticModule.Radio,"PageRadio"),(DiagnosticModule.Music,"PageMusic"),
            (DiagnosticModule.Divx,"PageDivx"),(DiagnosticModule.Browser,"PageBrowser"),
            (DiagnosticModule.Commander,"PageCommander"),(DiagnosticModule.Ebook,"PageEbook"),
            (DiagnosticModule.Discovery,"PageDiscovery"),(DiagnosticModule.Backup,"DiagnosticBackup")
        };
        DiagnosticModules.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        DiagnosticModules.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        for(int i=0;i<5;i++)DiagnosticModules.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        for(int i=0;i<modules.Length;i++)
        {
            var module=modules[i];
            var checkbox=new CheckBox{Content=new TextBlock{Text=_resources.GetString(module.Key),TextWrapping=TextWrapping.Wrap}};
            checkbox.Click+=DiagnosticSettings_Click;
            Grid.SetRow(checkbox,i/2);Grid.SetColumn(checkbox,i%2);
            DiagnosticModules.Children.Add(checkbox);_diagnosticChecks[module.Module]=checkbox;
        }
        RefreshDiagnosticOptions();
    }
    private void RefreshDiagnosticOptions()
    {
        if(_diagnostics==null||_liveClosing)return;
        var current=_diagnostics.Options;
        DiagnosticEnabled.IsChecked=current.Enabled;
        foreach(var pair in _diagnosticChecks)pair.Value.IsChecked=(current.Modules&pair.Key)!=0;
        SetDiagnosticControls(!_diagnosticBusy);
    }
    private void SetDiagnosticControls(bool enabled)
    {
        DiagnosticEnabled.IsEnabled=DiagnosticPreviewButton.IsEnabled=DiagnosticExportButton.IsEnabled=DiagnosticClearButton.IsEnabled=enabled;
        foreach(var checkbox in _diagnosticChecks.Values)checkbox.IsEnabled=enabled;
    }
    private bool BeginDiagnostic()
    {
        if(_diagnostics==null||_diagnosticBusy||_liveClosing)return false;
        _diagnosticBusy=true;SetDiagnosticControls(false);return true;
    }
    private void EndDiagnostic()
    {
        _diagnosticBusy=false;RefreshDiagnosticOptions();
    }
    private async void DiagnosticSettings_Click(object sender,RoutedEventArgs e)
    {
        if(!BeginDiagnostic())return;
        try
        {
            var flags=(DiagnosticModule)0;
            foreach(var pair in _diagnosticChecks)if(pair.Value.IsChecked==true)flags|=pair.Key;
            var options=new DiagnosticOptions(DiagnosticEnabled.IsChecked==true,flags);
            var service=_diagnostics!;
            await Task.Run(()=>service.SetOptions(options));
            if(!_liveClosing)
            {
                if(options.Enabled)LogDiagnostic(DiagnosticModule.App,DiagnosticCode.Ready);
                DiagnosticStatus.Text=_resources.GetString(options.Enabled?"DiagnosticOn":"DiagnosticOff");
            }
        }
        catch(Exception){if(!_liveClosing)DiagnosticStatus.Text=_resources.GetString("DiagnosticFailed");}
        finally{EndDiagnostic();}
    }
    private async void DiagnosticPreview_Click(object sender,RoutedEventArgs e)
    {
        if(!BeginDiagnostic())return;
        try
        {
            var service=_diagnostics!;
            var preview=await Task.Run(service.Preview);
            if(_liveClosing)return;
            var body=new TextBlock{Text=preview.Length==0?_resources.GetString("DiagnosticEmpty"):preview,
                TextWrapping=TextWrapping.Wrap,IsTextSelectionEnabled=true,FlowDirection=FlowDirection.LeftToRight};
            var dialog=new ContentDialog
            {
                XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("DiagnosticPreviewTitle"),
                Content=new ScrollViewer{MaxHeight=Math.Min(400,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),Content=body},CloseButtonText=_resources.GetString("GuideClose")
            };
            await dialog.ShowAsync();
        }
        catch(Exception){if(!_liveClosing)DiagnosticStatus.Text=_resources.GetString("DiagnosticFailed");}
        finally{EndDiagnostic();}
    }
    private async void DiagnosticExport_Click(object sender,RoutedEventArgs e)
    {
        if(!BeginDiagnostic())return;
        try
        {
            var picker=new FileSavePicker{SuggestedFileName="Rocky-Media-Center-Diagnostics-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")};
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeChoices.Add("TXT",new List<string>{".txt"});
            var file=await picker.PickSaveFileAsync();
            if(file==null||_liveClosing)return;
            var service=_diagnostics!;
            await Task.Run(()=>service.Export(file.Path));
            if(!_liveClosing)DiagnosticStatus.Text=_resources.GetString("DiagnosticExported");
        }
        catch(Exception){if(!_liveClosing)DiagnosticStatus.Text=_resources.GetString("DiagnosticFailed");}
        finally{EndDiagnostic();}
    }
    private async void DiagnosticClear_Click(object sender,RoutedEventArgs e)
    {
        if(!BeginDiagnostic())return;
        try
        {
            var dialog=new ContentDialog
            {
                XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("DiagnosticClearTitle"),
                Content=_resources.GetString("DiagnosticConfirmClear"),PrimaryButtonText=_resources.GetString("DiagnosticClearTitle"),
                CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close
            };
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||_liveClosing)return;
            var service=_diagnostics!;
            await Task.Run(service.Clear);
            if(!_liveClosing)DiagnosticStatus.Text=_resources.GetString("DiagnosticCleared");
        }
        catch(Exception){if(!_liveClosing)DiagnosticStatus.Text=_resources.GetString("DiagnosticFailed");}
        finally{EndDiagnostic();}
    }
}
