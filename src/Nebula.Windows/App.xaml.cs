using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.Windows.Globalization;
namespace Nebula.Windows;
public partial class App : Application
{
    private Window? _window;
    private PublicBackupStartupScope? _backupScope;
    private PublicDiagnosticService? _diagnostics;
    internal static string EffectiveLanguage {get;private set;}="de-DE";
    private static string _startupStage="App.Initialize";
    internal static string StartupStage
    {
        get=>_startupStage;
        set { _startupStage=value; StartupTrace.Step(value); }
    }
    internal static Microsoft.Windows.ApplicationModel.Resources.ResourceLoader OpenResources()
    {
        var path=Path.Combine(AppContext.BaseDirectory,"resources.pri");
        if(!File.Exists(path))path=Path.Combine(AppContext.BaseDirectory,typeof(App).Assembly.GetName().Name+".pri");
        return new Microsoft.Windows.ApplicationModel.Resources.ResourceLoader(path);
    }
    public App()
    {
        StartupStage="App.Initialize";
        try { InitializeApplication(); }
        catch(Exception ex) { WriteStartupFailure(StartupStage,ex); throw; }
    }

    private void InitializeApplication()
    {
        string selected=LanguagePreferenceStore.Load()??LanguagePreferenceStore.GetSystemLanguage();
        try{ApplicationLanguages.PrimaryLanguageOverride=selected;EffectiveLanguage=selected;}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            try{ApplicationLanguages.PrimaryLanguageOverride="de-DE";}catch(Exception){}
            EffectiveLanguage="de-DE";
        }
        // Some Windows installations may not provide every neutral formatting
        // culture. Keep the requested resource language available even if
        // the OS cannot provide its date/number culture.
        try
        {
            var culture=CultureInfo.GetCultureInfo(EffectiveLanguage);
            CultureInfo.DefaultThreadCurrentCulture=culture;
            CultureInfo.DefaultThreadCurrentUICulture=culture;
            CultureInfo.CurrentCulture=culture;CultureInfo.CurrentUICulture=culture;
        }
        catch(CultureNotFoundException){}
        StartupStage="App.InitializeComponent";
        InitializeComponent();
        StartupTrace.Step("App.InitializeComponent returned");
        // Diagnostics must not force lazy native resource access before the
        // WinUI application has finished activating.
        StartupStage="App.RegisterUnhandledException";
        UnhandledException+=(_,args)=>
        {
            _diagnostics?.Emergency(DiagnosticModule.App,DiagnosticCode.Unhandled);
            if(StartupTrace.IsInStartup)WriteStartupFailure(StartupStage,args.Exception);
        };
        StartupTrace.Step("App.Initialize returned");
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        StartupStage="App.LaunchWindow";
        try { LaunchWindow(); }
        catch(Exception ex) { WriteStartupFailure(StartupStage,ex); throw; }
    }

    // Only a startup stage, exception type and HRESULT; no user content,
    // paths, URLs, credentials or message/stack text. Never swallow a crash.
    private static void WriteStartupFailure(string stage,Exception error)
    {
        StartupTrace.Failure(stage,error);
        try
        {
            var directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NEBULA",
#if NEBULA_PERSONAL
                "PersonalWindows"
#else
                "Windows"
#endif
            );
            Directory.CreateDirectory(directory);
            var frames=new System.Diagnostics.StackTrace(error,false).GetFrames()
                .Take(8).Select(f=>f.GetMethod()).Where(m=>m!=null)
                .Select(m=>$"{m!.DeclaringType?.FullName}.{m.Name}");
            File.WriteAllText(Path.Combine(directory,"startup-error.txt"),
                $"{DateTimeOffset.UtcNow:O}\n{stage}\n{error.GetType().FullName}\nHRESULT=0x{error.HResult:X8}\n"+
                $"App PRI present={File.Exists(Path.Combine(AppContext.BaseDirectory,"resources.pri"))}\n"+
                string.Join("\n",frames)+"\n"+StartupTrace.StaticMarkupMessage(stage,error)+"\n");
        }
        catch(Exception){}
    }

    private void LaunchWindow()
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
            StartupStage="App.RecoveryResources";
            var resources=OpenResources();
            var window=new Window{Title=resources.GetString("PageDefault")};
            var panel=new Microsoft.UI.Xaml.Controls.StackPanel {Spacing=12,Padding=new Thickness(24),FlowDirection=LanguagePreferenceStore.IsRtl(EffectiveLanguage)?FlowDirection.RightToLeft:FlowDirection.LeftToRight};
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
            StartupStage="App.MainWindow";
            var main=new MainWindow();
            StartupStage="App.InitializePublicBackup";
            main.InitializePublicBackup(restore,_backupScope!=null);
            main.InitializeDiagnostics(_diagnostics);
            _window=main;
        }
        _window.Closed+=(_,_)=>{_diagnostics?.Emergency(DiagnosticModule.App,DiagnosticCode.Closed);_diagnostics?.Dispose();_diagnostics=null;_backupScope?.Dispose();_backupScope=null;_window=null;};
        StartupStage="App.Activate";
        AppBrand.TryApply(_window);
        _window.Activate();
        StartupTrace.Step("App.Activate returned");
    }
}