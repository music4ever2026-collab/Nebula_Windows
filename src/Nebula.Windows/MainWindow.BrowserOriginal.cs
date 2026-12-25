using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.Storage.Streams;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private OriginalRequest? _browserOriginal;

    private sealed class OriginalRequest(string target,CancellationToken cancel)
    {
        internal readonly BrowserOriginalLease Lease=new(target);
        private readonly CancellationTokenSource _budget=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        internal readonly TaskCompletionSource<(byte[] Bytes,string Type)> Body=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<bool> Navigation=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal CancellationToken Token{get;private set;}
        internal void StartBudget(){Token=_budget.Token;_budget.CancelAfter(TimeSpan.FromSeconds(25));}
        internal void Cancel(){try{_budget.Cancel();}catch(ObjectDisposedException){}Body.TrySetCanceled(Token);Navigation.TrySetCanceled(Token);}
        internal void Dispose(){Cancel();_budget.Dispose();}
    }

    private void BrowserSourceNavigationStarted(ulong id,string address)
    {
        InvalidateBrowserSource(cancelOriginal:false);
        if(_browserOriginal is {} original&&!original.Lease.ObserveNavigation(id,address))original.Cancel();
    }

    private void BrowserSourceAddressChanged(CoreWebView2 core)
    {
        InvalidateBrowserSource(cancelOriginal:false);
        if(_browserOriginal is {} original&&!BrowserOriginalSource.SameDocument(original.Lease.Target,core.Source))original.Cancel();
    }

    private void BrowserSourceNavigationCompleted(ulong id,bool success,string address)
    {
        if(_browserOriginal is not {} original)return;
        if(success&&original.Lease.IsCurrent(id,address))original.Navigation.TrySetResult(true);
        else original.Cancel();
    }

    private async Task<bool> ConfirmOriginalSourceAsync(CoreWebView2 core,long revision,string address,CancellationToken cancel)
    {
        if(cancel.IsCancellationRequested||!SourceCurrent(core,revision,address))return false;
        var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("WebSourceOriginalLoad"),
            Content=new TextBlock{Text=_resources.GetString("WebSourceOriginalConfirm"),TextWrapping=TextWrapping.Wrap},
            PrimaryButtonText=_resources.GetString("WebSourceOriginalLoad"),
            CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close};
        _browserSourceDialog=dialog;
        try{return await dialog.ShowAsync()==ContentDialogResult.Primary&&!cancel.IsCancellationRequested&&SourceCurrent(core,revision,address);}
        finally{if(ReferenceEquals(_browserSourceDialog,dialog))_browserSourceDialog=null;}
    }

    // Only armed by a separate explicit confirmation. Use the existing
    // WebView2 navigation (GET), not a second HttpClient request or POST replay.
    private async Task<BrowserSourceSnapshot?> CaptureOriginalSourceAsync(CoreWebView2 core,string address)
    {
        var request=new OriginalRequest(address,_liveLifetime.Token);
        request.StartBudget();
        var token=request.Token;
        _browserOriginal=request;
        async void ResponseReceived(object sender,CoreWebView2WebResourceResponseReceivedEventArgs args)
        {
            bool claimed=false;
            try
            {
                if(token.IsCancellationRequested||!ReferenceEquals(_browserOriginal,request)||_web?.CoreWebView2!=core)return;
                var incoming=args.Request;var response=args.Response;
                if(!BrowserOriginalSource.SameDocument(address,incoming.Uri)||!incoming.Headers.Contains("Sec-Fetch-Dest")||
                    !response.Headers.Contains("Content-Type"))return;
                string destination=incoming.Headers.GetHeader("Sec-Fetch-Dest");
                string type=response.Headers.GetHeader("Content-Type");
                if(!request.Lease.TryClaim(_browserSourceNavigationId,incoming.Uri,incoming.Method,destination,response.StatusCode,type))return;
                claimed=true;
                if(response.Headers.Contains("Content-Length")&&long.TryParse(response.Headers.GetHeader("Content-Length"),out long known)&&known>BrowserOriginalSource.MaxBytes)
                    throw new InvalidDataException("Original source size limit.");
                using var stream=await response.GetContentAsync();
                token.ThrowIfCancellationRequested();
                if(stream==null||stream.Size>BrowserOriginalSource.MaxBytes)throw new InvalidDataException("Original response unavailable or too large.");
                using var reader=new DataReader(stream.GetInputStreamAt(0)){InputStreamOptions=InputStreamOptions.Partial};
                using var buffer=new MemoryStream();
                while(true)
                {
                    token.ThrowIfCancellationRequested();
                    uint loaded=await reader.LoadAsync(16384);
                    token.ThrowIfCancellationRequested();
                    if(loaded==0)break;
                    if(loaded>BrowserOriginalSource.MaxBytes-buffer.Length)throw new InvalidDataException("Original source size limit.");
                    byte[] chunk=new byte[loaded];
                    reader.ReadBytes(chunk);buffer.Write(chunk,0,chunk.Length);
                }
                if(buffer.Length==0)throw new InvalidDataException("Original response unavailable.");
                if(ReferenceEquals(_browserOriginal,request)&&!token.IsCancellationRequested)
                    request.Body.TrySetResult((buffer.ToArray(),type));
            }
            catch(OperationCanceledException) when(token.IsCancellationRequested){}
            catch(Exception){if(claimed&&ReferenceEquals(_browserOriginal,request)&&!token.IsCancellationRequested)request.Body.TrySetException(new InvalidDataException("Original response unavailable."));}
        }

        try
        {
            core.WebResourceResponseReceived+=ResponseReceived;
            core.Navigate(address);
            // Both the correct main navigation and its one exact HTML body must
            // finish; timeout does not retry or navigate to another location.
            await Task.WhenAll(request.Navigation.Task,request.Body.Task).WaitAsync(token);
            token.ThrowIfCancellationRequested();
            if(_liveClosing||_web?.CoreWebView2!=core||!_browserDocumentReady||
                !request.Lease.IsCurrent(_browserSourceNavigationId,core.Source))return null;
            var (body,type)=await request.Body.Task;
            async Task<string> CharsetAsync()=>await core.ExecuteScriptAsync("document.characterSet");
            string? charset=null;
            try
            {
                string json=await CharsetAsync().WaitAsync(TimeSpan.FromSeconds(3),token);
                if(json.Length<=128)charset=System.Text.Json.JsonSerializer.Deserialize<string>(json);
            }
            catch(Exception) when(!token.IsCancellationRequested){}
            token.ThrowIfCancellationRequested();
            if(!request.Lease.IsCurrent(_browserSourceNavigationId,core.Source)||_web?.CoreWebView2!=core)return null;
            return BrowserOriginalSource.Decode(body,type,charset);
        }
        catch(Exception){return null;}
        finally
        {
            try{core.WebResourceResponseReceived-=ResponseReceived;}catch(Exception){}
            if(ReferenceEquals(_browserOriginal,request))_browserOriginal=null;
            request.Dispose();
        }
    }
}
