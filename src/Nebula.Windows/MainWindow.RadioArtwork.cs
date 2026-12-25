using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private string? _radioLogoKey;
    private BitmapImage? _radioLogo;
    private CancellationTokenSource? _radioLogoCancel;
    private Task _radioLogoTask=Task.CompletedTask;
    private long _radioLogoGeneration;

    private bool ShowRadioArtwork=>!_cockpitClosing&&!_miniClosing&&(RadioMiniVisible||(_cockpitMode=="radio"&&_cockpitSkin?.Skin=="DAB SPACE"));

    private void SyncRadioLogo()
    {
        var uri=ShowRadioArtwork?
            RadioLogoPolicy.Parse(_currentStation?.Favicon):null;
        string? key=uri?.AbsoluteUri;
        if(string.Equals(key,_radioLogoKey,StringComparison.Ordinal))return;
        ClearRadioLogo();
        if(uri==null)return;
        _radioLogoKey=key;long version=++_radioLogoGeneration;
        var cancel=new CancellationTokenSource();_radioLogoCancel=cancel;
        var previous=_radioLogoTask;
        _radioLogoTask=LoadRadioLogoAsync(previous,uri,version,cancel);
    }

    private void ClearRadioLogo()
    {
        ++_radioLogoGeneration;_radioLogoKey=null;_radioLogo=null;
        var cancel=_radioLogoCancel;_radioLogoCancel=null;
        try{cancel?.Cancel();}catch(ObjectDisposedException){}
    }
    private bool RadioLogoCurrent(long version,CancellationTokenSource cancel)=>
        !_cockpitClosing&&!cancel.IsCancellationRequested&&version==_radioLogoGeneration&&
        ShowRadioArtwork;

    private async Task LoadRadioLogoAsync(Task previous,Uri uri,long version,CancellationTokenSource cancel)
    {
        try
        {
            try{await previous;}catch(Exception){}
            if(!RadioLogoCurrent(version,cancel))return;
            var bytes=await RadioLogoClient.FetchAsync(uri,cancel.Token);
            if(bytes==null||!RadioLogoCurrent(version,cancel))return;
            using var stream=new InMemoryRandomAccessStream();
            using(var writer=new DataWriter(stream))
            {
                writer.WriteBytes(bytes);await writer.StoreAsync();writer.DetachStream();
            }
            stream.Seek(0);
            var decoder=await BitmapDecoder.CreateAsync(stream);
            if(!RadioLogoPolicy.AcceptDimensions(decoder.PixelWidth,decoder.PixelHeight)||!RadioLogoCurrent(version,cancel))return;
            stream.Seek(0);
            var bitmap=new BitmapImage();
            if(decoder.PixelWidth>=decoder.PixelHeight)bitmap.DecodePixelWidth=(int)Math.Min(decoder.PixelWidth,360u);
            else bitmap.DecodePixelHeight=(int)Math.Min(decoder.PixelHeight,360u);
            await bitmap.SetSourceAsync(stream);
            if(RadioLogoCurrent(version,cancel))
            {
                _radioLogo=bitmap;
                if(_cockpitMode=="radio"&&_cockpitSkin?.Skin=="DAB SPACE")_cockpitSkin.SetMetadata(CockpitTrackTitle(),CockpitTrackDetails(),bitmap);
            }
        }
        catch(Exception){/* an unavailable image is not a radio playback failure */}
        finally
        {
            if(ReferenceEquals(_radioLogoCancel,cancel))_radioLogoCancel=null;
            cancel.Dispose();
        }
    }
}
