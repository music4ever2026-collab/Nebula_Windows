using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private Song? _musicCoverPending;
    private string? _musicCoverFile;
    private bool ShowMusicArtwork=>_musicPage||MusicMiniVisible;
    private long _musicCoverVersion;
    private bool _musicCoverLoading;
    private void ClearMusicCover()
    {
        ++_musicCoverVersion;_musicCoverPending=null;_musicCoverFile=null;
        if(_musicClosing||MusicCoverImage==null)return;
        MusicCoverImage.Source=null;MusicCoverImage.Visibility=Visibility.Collapsed;
        MusicCoverFallback.Visibility=Visibility.Visible;
    }
    private void RequestMusicCover(Song song)
    {
        if(!ShowMusicArtwork||_musicClosing)return;
        if(string.Equals(_musicCoverFile,song.File,StringComparison.OrdinalIgnoreCase))return;
        ClearMusicCover();_musicCoverFile=song.File;_musicCoverPending=song;
        if(!_musicCoverLoading)_=LoadPendingMusicCoverAsync();
    }
    private async Task LoadPendingMusicCoverAsync()
    {
        _musicCoverLoading=true;
        try
        {
            while(!_musicClosing&&ShowMusicArtwork&&_musicCoverPending is {} song)
            {
                _musicCoverPending=null;long version=_musicCoverVersion;
                BitmapImage? picture=null;
                try{picture=await ReadLocalMusicCoverAsync(song);}
                catch(Exception){}
                if(_musicClosing||!ShowMusicArtwork||version!=_musicCoverVersion)continue;
                if(picture!=null)
                {
                    MusicCoverImage.Source=picture;MusicCoverImage.Visibility=Visibility.Visible;
                    MusicCoverFallback.Visibility=Visibility.Collapsed;
                }
            }
        }
        finally
        {
            _musicCoverLoading=false;
            if(!_musicClosing&&ShowMusicArtwork&&_musicCoverPending!=null)_=LoadPendingMusicCoverAsync();
        }
    }
    private static async Task<BitmapImage?> DecodeMusicCoverAsync(IRandomAccessStream stream)
    {
        if(stream.Size==0||stream.Size>MusicArtworkPath.MaxCoverBytes)return null;
        stream.Seek(0);var decoder=await BitmapDecoder.CreateAsync(stream);
        if(decoder.PixelWidth==0||decoder.PixelHeight==0||decoder.PixelWidth>4096||decoder.PixelHeight>4096)return null;
        stream.Seek(0);var image=new BitmapImage();
        if(decoder.PixelWidth>=decoder.PixelHeight)image.DecodePixelWidth=(int)Math.Min(320u,decoder.PixelWidth);
        else image.DecodePixelHeight=(int)Math.Min(320u,decoder.PixelHeight);
        await image.SetSourceAsync(stream);return image;
    }
    private static async Task<BitmapImage?> ReadLocalMusicCoverAsync(Song song)
    {
        if(!await Task.Run(()=>MusicArtworkPath.SafeLocalSong(song.File)))return null;
        // Ask Windows for a local file thumbnail first. The generic file icon
        // is not album art. No external cover-lookup service is called.
        try
        {
            var storage=await StorageFile.GetFileFromPathAsync(song.File);
            using var thumbnail=await storage.GetThumbnailAsync(ThumbnailMode.MusicView,320,ThumbnailOptions.None);
            if(thumbnail!=null&&thumbnail.Type==ThumbnailType.Image&&await DecodeMusicCoverAsync(thumbnail) is {} embedded)
                return embedded;
        }
        catch(Exception){}
        // Only conventional names from the same existing local album folder.
        string? path=await Task.Run(()=>MusicArtworkPath.FolderCover(song.File));
        if(path==null)return null;
        try
        {
            var file=await StorageFile.GetFileFromPathAsync(path);
            using var stream=await file.OpenReadAsync();
            return await DecodeMusicCoverAsync(stream);
        }
        catch(Exception){return null;}
    }
    private async void MusicImport_Click(object sender,RoutedEventArgs e)
    {
        if(!_musicLoaded||_musicPickerBusy||_musicCommitBusy||_musicScan!=null||!_musicCanSave||!_musicPage||_musicClosing)return;
        _musicPickerBusy=true;MusicActions.IsHitTestVisible=false;
        try
        {
            var picker=new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add(".json");
            if(await picker.PickSingleFileAsync() is not {} file||!_musicPage||_musicClosing)return;
            string json;
            await using(var stream=new FileStream(file.Path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length<=0||stream.Length>MusicLibrary.MaxImportBytes)throw new InvalidDataException("Playlist backup size limit.");
                using var reader=new StreamReader(stream);
                json=await reader.ReadToEndAsync(_liveLifetime.Token);
            }
            var plan=await Task.Run(()=>MusicPlaylistImport.Parse(json,_music),_liveLifetime.Token);
            if(!_musicPage||_musicClosing)return;
            var details=new TextBlock{TextWrapping=TextWrapping.Wrap,Text=
                $"{_resources.GetString("MusicImportMatched")} {plan.Matched}\n"+
                $"{_resources.GetString("MusicImportMissing")} {plan.Missing}\n"+
                $"{_resources.GetString("MusicImportSkipped")} {plan.Skipped}\n"+
                $"{_resources.GetString("MusicImportReplaced")} {plan.Replaced}\n\n"+
                _resources.GetString("MusicImportConfirm")};
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("MusicImportTitle"),Content=BoundedDialogContent(details),
                PrimaryButtonText=_resources.GetString("MusicImportApply"),CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close};
            if(await dialog.ShowAsync()==ContentDialogResult.Primary&&_musicPage&&!_musicClosing&&await CommitMusicAsync(_music with{Lists=plan.Lists},0))
                MusicMessage.Text=$"{_resources.GetString("MusicImportMatched")} {plan.Matched} · {_resources.GetString("MusicImportMissing")} {plan.Missing}";
        }
        catch(OperationCanceledException){}
        catch(Exception){if(!_musicClosing)MusicMessage.Text=_resources.GetString("MusicImportError");}
        finally{_musicPickerBusy=false;if(!_musicClosing)MusicActions.IsHitTestVisible=true;}
    }
}
