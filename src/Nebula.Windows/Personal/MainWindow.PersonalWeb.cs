using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Nebula.Windows.Personal;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private Grid? _personalWebPane,_personalWebHost;
    private WebView2? _personalWeb;
    private Button? _personalWebBack,_personalWebReload,_personalWebClose,_personalWebSound;
    private TextBlock? _personalWebStatus;
    private ContentDialog? _personalWebDialog;
    private PersonalWebProvider? _personalWebProvider;
    private long _personalWebRevision;
    private bool _personalWebBusy,_personalWebSoundBusy;
    private readonly PersonalAudioGate _personalWebGate=new();
    private bool PersonalWebMode=>_personalCategory?.SelectedIndex==4;

    private FrameworkElement BuildPersonalWebPane()
    {
        var pane=new Grid{RowSpacing=8,Visibility=Visibility.Collapsed};_personalWebPane=pane;
        pane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        pane.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        pane.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var tools=new StackPanel{Spacing=8,Orientation=Orientation.Horizontal};
        foreach(var provider in Enum.GetValues<PersonalWebProvider>())
        {
            var button=new Button{Content=provider.ToString(),MinHeight=44,MinWidth=58};
            button.Click+=async(_,_)=>await OpenPersonalWebsiteAsync(provider);tools.Children.Add(button);
        }
        _personalWebBack=PersonalButton(PersonalLabel.WebBack);_personalWebBack.Click+=(_,_)=>{try{if(_personalWeb?.CoreWebView2 is {} core&&core.CanGoBack)core.GoBack();}catch(Exception){}};
        _personalWebReload=PersonalButton(PersonalLabel.WebReload);_personalWebReload.Click+=(_,_)=>{try{_personalWeb?.CoreWebView2?.Reload();}catch(Exception){}};
        _personalWebClose=PersonalButton(PersonalLabel.WebClose);_personalWebClose.Click+=(_,_)=>ClosePersonalWeb();
        _personalWebSound=PersonalButton(PersonalLabel.AudioUnlock);_personalWebSound.Click+=async(_,_)=>await TogglePersonalWebSoundAsync();
        foreach(var button in new[]{_personalWebBack,_personalWebReload,_personalWebClose,_personalWebSound})tools.Children.Add(button);
        pane.Children.Add(new ScrollViewer{HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=tools});
        _personalWebStatus=PersonalTextBlock(PersonalLabel.WebHint);Grid.SetRow(_personalWebStatus,1);pane.Children.Add(_personalWebStatus);
        _personalWebHost=new Grid();Grid.SetRow(_personalWebHost,2);pane.Children.Add(_personalWebHost);
        UpdatePersonalWebButtons();return pane;
    }

    private bool PersonalWebCurrent(long revision,long view)=>revision==_personalWebRevision&&PersonalWebMode&&PersonalCurrent(view)&&!_personalClosing;
    private bool PersonalWebActive=>PersonalWebMode&&PersonalCurrent(_personalViewRevision)&&_personalWeb?.CoreWebView2!=null;
    private void UpdatePersonalWebButtons()
    {
        if(_personalWebBack==null)return;
        bool active=PersonalWebActive;
        _personalWebBack.IsEnabled=active&&_personalWeb?.CoreWebView2?.CanGoBack==true;
        _personalWebReload!.IsEnabled=active;
        _personalWebClose!.IsEnabled=_personalWeb!=null||_personalWebBusy;
        _personalWebSound!.IsEnabled=active&&!_personalWebSoundBusy;
        _personalWebSound.Content=PT(_personalWebGate.Allowed?PersonalLabel.AudioMute:PersonalLabel.AudioUnlock);
    }

    private async Task<bool> PersonalWebConfirmAsync(PersonalLabel title,PersonalLabel message,PersonalLabel primary,long revision,long view)
    {
        if(!PersonalWebCurrent(revision,view))return false;
        var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=PT(title),
            Content=PersonalTextBlock(message),PrimaryButtonText=PT(primary),CloseButtonText=PT(PersonalLabel.Cancel),
            DefaultButton=ContentDialogButton.Close};
        _personalWebDialog=dialog;
        try{return await dialog.ShowAsync()==ContentDialogResult.Primary&&PersonalWebCurrent(revision,view);}
        finally{if(ReferenceEquals(_personalWebDialog,dialog))_personalWebDialog=null;}
    }

    private async Task OpenPersonalWebsiteAsync(PersonalWebProvider provider)
    {
        if(!PersonalWebMode||!PersonalCurrent(_personalViewRevision)||_personalWebBusy||_personalWebSoundBusy||_personalWebHost==null)return;
        ClosePersonalWeb();_personalWebBusy=true;UpdatePersonalWebButtons();
        long revision=_personalWebRevision,view=_personalViewRevision;
        WebView2? web=null;CoreWebView2Environment? environment=null;string? directory=null;
        try
        {
            if(!await PersonalWebConfirmAsync(PersonalLabel.WebAdultTitle,PersonalLabel.WebAdultConsent,PersonalLabel.WebOpen,revision,view))return;
            if(!PersonalWebCurrent(revision,view))return;
            directory=PersonalWebWorkspace.Create(PersonalFileStore.DefaultRoot);
            string ownedDirectory=directory;
            _personalWebStatus!.Text=PT(PersonalLabel.Working);
            environment=await CoreWebView2Environment.CreateWithOptionsAsync(null,ownedDirectory,new CoreWebView2EnvironmentOptions());
            // Only this isolated process's own disposable data directory.
            environment.BrowserProcessExited+=(_,_)=>_=Task.Run(()=>PersonalWebWorkspace.Cleanup(PersonalFileStore.DefaultRoot,ownedDirectory));
            if(!PersonalWebCurrent(revision,view)){PersonalWebWorkspace.Cleanup(PersonalFileStore.DefaultRoot,ownedDirectory);return;}
            var options=environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName="PersonalSession";options.IsInPrivateModeEnabled=true;
            web=new WebView2();_personalWeb=web;_personalWebProvider=provider;
            _personalWebHost.Children.Add(web);
            await web.EnsureCoreWebView2Async(environment,options);
            if(!PersonalWebCurrent(revision,view)||!ReferenceEquals(_personalWeb,web))return;
            var core=web.CoreWebView2;
            if(core==null||!core.Profile.IsInPrivateModeEnabled)throw new InvalidOperationException();
            // The original site remains responsible for all age/access/payment,
            // consent and playback checks. No request interception or spoofing.
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsWebMessageEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.IsMuted=true;
            core.NavigationStarting+=(_,args)=>
            {
                _personalWebGate.Mute();core.IsMuted=true;
                if(!PersonalWebCurrent(revision,view)||!PersonalWebPolicy.Allowed(provider,args.Uri))args.Cancel=true;
                if(ReferenceEquals(web,_personalWeb))UpdatePersonalWebButtons();
            };
            core.NavigationCompleted+=(_,args)=>
            {
                if(!PersonalWebCurrent(revision,view)||!ReferenceEquals(web,_personalWeb))return;
                _personalWebStatus!.Text=PT(args.IsSuccess?PersonalLabel.WebHint:PersonalLabel.WebUnavailable);
                UpdatePersonalWebButtons();
            };
            core.NewWindowRequested+=(_,args)=>args.Handled=true;
            core.DownloadStarting+=(_,args)=>{args.Cancel=true;args.Handled=true;};
            core.PermissionRequested+=(_,args)=>args.State=CoreWebView2PermissionState.Deny;
            core.LaunchingExternalUriScheme+=(_,args)=>args.Cancel=true;
            core.ProcessFailed+=(_,_)=>DispatcherQueue.TryEnqueue(()=>
            {
                if(ReferenceEquals(_personalWeb,web)){ClosePersonalWeb();if(PersonalWebMode)_personalWebStatus!.Text=PT(PersonalLabel.WebUnavailable);}
            });
            web.Visibility=Visibility.Visible;core.Navigate(PersonalWebPolicy.Home(provider));UpdatePersonalWebButtons();
        }
        catch(Exception)
        {
            if(ReferenceEquals(web,_personalWeb))ClosePersonalWeb();
            else try{web?.Close();}catch(Exception){}
            if(directory!=null&&web==null)PersonalWebWorkspace.Cleanup(PersonalFileStore.DefaultRoot,directory);
            if(PersonalWebMode&&PersonalCurrent(view))_personalWebStatus!.Text=PT(PersonalLabel.WebUnavailable);
        }
        finally
        {
            if(web!=null&&!ReferenceEquals(web,_personalWeb))try{web.Close();}catch(Exception){}
            _personalWebBusy=false;UpdatePersonalWebButtons();
        }
    }

    private void ClosePersonalWeb()
    {
        ++_personalWebRevision;_personalWebGate.Mute();_personalWebProvider=null;
        try{_personalWebDialog?.Hide();}catch(Exception){}
        var web=_personalWeb;_personalWeb=null;
        try{if(web?.CoreWebView2 is {} c){c.IsMuted=true;c.Stop();}}catch(Exception){}
        try{web?.Close();}catch(Exception){}
        _personalWebHost?.Children.Clear();
        if(_personalWebStatus!=null)_personalWebStatus.Text=PT(PersonalLabel.WebHint);
        UpdatePersonalWebButtons();
    }

    private async Task TogglePersonalWebSoundAsync()
    {
        if(!PersonalWebActive||_personalWebSoundBusy||_personalWeb?.CoreWebView2 is not {} core)return;
        if(_personalWebGate.Allowed){_personalWebGate.Mute();core.IsMuted=true;UpdatePersonalWebButtons();return;}
        long revision=_personalWebRevision,view=_personalViewRevision;
        _personalWebGate.Begin();_personalWebSoundBusy=true;UpdatePersonalWebButtons();
        try
        {
            for(int step=1;step<=PersonalAudioGate.Required;step++)
            {
                var message=step switch{1=>PersonalLabel.AudioConfirm1,2=>PersonalLabel.AudioConfirm2,_=>PersonalLabel.AudioConfirm3};
                if(!await PersonalWebConfirmAsync(PersonalLabel.AudioUnlock,message,step==PersonalAudioGate.Required?PersonalLabel.AudioUnlock:PersonalLabel.AudioContinue,revision,view)||
                    _personalWebGate.Step!=step||!ReferenceEquals(core,_personalWeb?.CoreWebView2))return;
                _personalWebGate.Confirm(true);
            }
            if(_personalWebGate.Allowed&&PersonalWebCurrent(revision,view))core.IsMuted=false;
        }
        catch(Exception){_personalWebGate.Mute();}
        finally
        {
            if(!_personalWebGate.Allowed){_personalWebGate.Mute();try{core.IsMuted=true;}catch(Exception){}}
            _personalWebSoundBusy=false;UpdatePersonalWebButtons();
        }
    }
}
