using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private long _browserSourceRevision;
    private ulong _browserSourceNavigationId;
    private bool _browserDocumentReady,_browserSourceBusy;
    private ContentDialog? _browserSourceDialog;
    private CancellationTokenSource? _browserSourceCancel;

    private void InvalidateBrowserSource()
    {
        ++_browserSourceRevision;
        try{_browserSourceCancel?.Cancel();}catch(ObjectDisposedException){}
        try{_browserSourceDialog?.Hide();}catch(Exception){}
    }

    private bool SourceCurrent(CoreWebView2 core,long revision,string address)=>
        !_liveClosing&&_browserDocumentReady&&_web?.CoreWebView2==core&&
        _browserSourceRevision==revision&&string.Equals(core.Source,address,StringComparison.Ordinal);

    private async void WebSource_Click(object sender,RoutedEventArgs e)
    {
        if(_browserBusy||_browserSourceBusy||_liveClosing)return;
        if(!_browserDocumentReady||_web?.CoreWebView2 is not {} core||!BrowserLibrary.WebUrl(core.Source))
        {WebStatus.Text=_resources.GetString("WebSourceUnavailable");return;}
        _browserSourceBusy=true;
        var address=core.Source;
        long revision=_browserSourceRevision;
        using var cancel=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        _browserSourceCancel=cancel;
        try
        {
            async Task<string> ReadDomAsync()=>await core.ExecuteScriptAsync(BrowserSourceSnapshot.DomScript);
            var json=await ReadDomAsync().WaitAsync(TimeSpan.FromSeconds(10),cancel.Token);
            if(!SourceCurrent(core,revision,address)||cancel.IsCancellationRequested)return;
            var snapshot=BrowserSourceSnapshot.DecodeDom(json);
            if(await ShowBrowserSourceAsync(snapshot,core,revision,address,cancel.Token))
            {
                if(!SourceCurrent(core,revision,address)||cancel.IsCancellationRequested)return;
                await ExportBrowserSourceAsync(snapshot,core,revision,address,cancel.Token);
            }
        }
        catch(OperationCanceledException) when(cancel.IsCancellationRequested){}
        catch(Exception){if(SourceCurrent(core,revision,address))WebStatus.Text=_resources.GetString("WebSourceUnavailable");}
        finally
        {
            if(ReferenceEquals(_browserSourceCancel,cancel))_browserSourceCancel=null;
            _browserSourceDialog=null;_browserSourceBusy=false;
        }
    }

    private async Task<bool> ShowBrowserSourceAsync(BrowserSourceSnapshot snapshot,CoreWebView2 core,long revision,string address,CancellationToken cancel)
    {
        string T(string key)=>_resources.GetString(key);
        var content=new StackPanel{Spacing=8};
        content.Children.Add(new TextBlock{Text=T("WebSourceDom"),FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        content.Children.Add(new TextBlock{Text=T("WebSourceNote"),TextWrapping=TextWrapping.Wrap});
        if(snapshot.Truncated)content.Children.Add(new TextBlock{Text=T("WebSourceTruncated"),TextWrapping=TextWrapping.Wrap});
        var controls=new ScrollViewer{HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var toolbar=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
        var previous=new Button{Content="‹",MinWidth=44,MinHeight=44};
        var next=new Button{Content="›",MinWidth=44,MinHeight=44};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(previous,T("WebSourcePrevious"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(next,T("WebSourceNext"));
        var pageNumber=new TextBlock{VerticalAlignment=VerticalAlignment.Center,FlowDirection=FlowDirection.LeftToRight};
        var copy=new Button{Content=T("WebSourceCopy"),MinHeight=44};
        var save=new Button{Content=T("WebSourceSave"),MinHeight=44};
        toolbar.Children.Add(previous);toolbar.Children.Add(pageNumber);toolbar.Children.Add(next);toolbar.Children.Add(copy);toolbar.Children.Add(save);
        controls.Content=toolbar;content.Children.Add(controls);
        var code=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.NoWrap,
            FontFamily=new FontFamily("Consolas"),FontSize=14,Height=300,FlowDirection=FlowDirection.LeftToRight};
        ScrollViewer.SetHorizontalScrollBarVisibility(code,ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(code,ScrollBarVisibility.Auto);
        content.Children.Add(code);
        var feedback=new TextBlock{TextWrapping=TextWrapping.Wrap};
        content.Children.Add(feedback);
        int page=0;
        void Render()
        {
            code.Text=snapshot.Page(page);
            pageNumber.Text=$"{page+1} / {snapshot.PageCount}";
            previous.IsEnabled=page>0;next.IsEnabled=page+1<snapshot.PageCount;
        }
        previous.Click+=(_,_)=>{if(page>0){page--;Render();}};
        next.Click+=(_,_)=>{if(page+1<snapshot.PageCount){page++;Render();}};
        copy.Click+=(_,_)=>{
            if(cancel.IsCancellationRequested||!SourceCurrent(core,revision,address))return;
            try
            {
                var data=new DataPackage();data.SetText(snapshot.Text);Clipboard.SetContent(data);
                feedback.Text=T("WebSourceCopied");
            }
            catch(Exception){feedback.Text=T("WebSourceSaveError");}
        };
        bool export=false;
        var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,Title=T("WebSourceTitle"),
            CloseButtonText=T("GuideClose"),DefaultButton=ContentDialogButton.Close,
            Content=new ScrollViewer{MaxHeight=520,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=content}};
        save.Click+=(_,_)=>{if(!cancel.IsCancellationRequested&&SourceCurrent(core,revision,address)){export=true;dialog.Hide();}};
        Render();
        _browserSourceDialog=dialog;
        try{await dialog.ShowAsync();}
        finally{if(ReferenceEquals(_browserSourceDialog,dialog))_browserSourceDialog=null;code.Text="";}
        return export&&!cancel.IsCancellationRequested&&SourceCurrent(core,revision,address);
    }

    private async Task ExportBrowserSourceAsync(BrowserSourceSnapshot snapshot,CoreWebView2 core,long revision,string address,CancellationToken cancel)
    {
        try
        {
            var picker=new FileSavePicker{SuggestedFileName="page_source"};
            picker.FileTypeChoices.Add("TXT",new List<string>{".txt"});
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file=await picker.PickSaveFileAsync();
            if(file==null||cancel.IsCancellationRequested||!SourceCurrent(core,revision,address))return;
            await snapshot.SaveTxtAsync(file.Path,cancel);
            if(SourceCurrent(core,revision,address))WebStatus.Text=_resources.GetString("WebSourceSaved");
        }
        catch(OperationCanceledException) when(cancel.IsCancellationRequested){}
        catch(Exception){if(SourceCurrent(core,revision,address))WebStatus.Text=_resources.GetString("WebSourceSaveError");}
    }
}
