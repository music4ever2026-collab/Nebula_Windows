using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.Windows.Globalization;
namespace Nebula.Windows;
public partial class App : Application
{
    private Window? _window;
    private PublicBackupStartupScope? _backupScope;
    private PublicDiagnosticService? _diagnostics;
    public App()
    {
        var savedLanguage = LanguagePreferenceStore.Load();
        if (savedLanguage is not null)
        {
            ApplicationLanguages.PrimaryLanguageOverride = savedLanguage;
            var culture = CultureInfo.GetCultureInfo(savedLanguage);
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
        InitializeComponent();
        UnhandledException+=(_,_)=>_diagnostics?.Emergency(DiagnosticModule.App,DiagnosticCode.Unhandled);
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if(_window!=null){_window.Activate();return;}
        var restore=PublicRestoreResult.None;
        try
        {
            _backupScope=PublicBackupStartupScope.Open(PublicBackupStartupScope.Root);
            restore=_backupScope.Result;
        }
        catch(Exception)
        {
            restore=PublicBackupStore.HasPending(PublicBackupStartupScope.Root)
                ?PublicRestoreResult.RecoveryRequired:PublicRestoreResult.PendingFailed;
        }
        if(restore==PublicRestoreResult.RecoveryRequired)
        {
            var resources=new Microsoft.Windows.ApplicationModel.Resources.ResourceLoader();
            var window=new Window{Title=resources.GetString("PageDefault")};
            var panel=new Microsoft.UI.Xaml.Controls.StackPanel {Spacing=12,Padding=new Thickness(24)};
            panel.Children.Add(new Microsoft.UI.Xaml.Controls.TextBlock{FontSize=22,Text=resources.GetString("BackupRecoveryRequired"),TextWrapping=TextWrapping.Wrap});
            var close=new Microsoft.UI.Xaml.Controls.Button{Content=resources.GetString("GuideClose")};
            close.Click+=(_,_)=>window.Close();panel.Children.Add(close);
            window.Content=panel;_window=window;
        }
        else
        {
            try
            {
                _diagnostics=new PublicDiagnosticService(new PublicDiagnosticLog(PublicBackupStartupScope.Root));
                _diagnostics.Record(DiagnosticModule.App,DiagnosticCode.Started);
                if(restore==PublicRestoreResult.Applied)_diagnostics.Record(DiagnosticModule.Backup,DiagnosticCode.Restored);
                else if(restore is PublicRestoreResult.FailedRolledBack or PublicRestoreResult.PendingFailed)
                    _diagnostics.Record(DiagnosticModule.Backup,DiagnosticCode.Failed);
            }
            catch(Exception){_diagnostics=null;}
            var main=new MainWindow();
            main.InitializePublicBackup(restore,_backupScope!=null);
            main.InitializeDiagnostics(_diagnostics);
            _window=main;
        }
        _window.Closed+=(_,_)=>{_diagnostics?.Emergency(DiagnosticModule.App,DiagnosticCode.Closed);_diagnostics?.Dispose();_diagnostics=null;_backupScope?.Dispose();_backupScope=null;_window=null;};
        AppBrand.TryApply(_window);
        _window.Activate();
    }
}