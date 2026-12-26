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
    private string MusicCoverRoot=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"music-covers");
    private void ClearMusicCover()
    {
        ++_musicCoverVersion;_musicCoverPending=null;_musicCoverFile=null;
        if(_musicClosing||MusicCoverImage==null)return;
        MusicCoverImage.Source=null;MusicCoverImage.Visibility=Visibility.Collapsed;
        MusicCoverFallback.Visibility=Visibility.Visible;MusicCoverFrame.IsEnabled=false;
    }
    private void RequestMusicCover(Song song)
    {
        if(!ShowMusicArtwork||_musicClosing)return;
        if(string.Equals(_musicCoverFile,song.File,StringComparison.OrdinalIgnoreCase))return;
        ClearMusicCover();_musicCoverFile=song.File;_musicCoverPending=song;MusicCoverFrame.IsEnabled=true;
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
    private static async Task<BitmapImage?> DecodeMusicCoverFileAsync(string path)
    {
        try
        {
            var file=await StorageFile.GetFileFromPathAsync(path);
            using var stream=await file.OpenReadAsync();
            return await DecodeMusicCoverAsync(stream);
        }
        catch(Exception){return null;}
    }

    private async Task<BitmapImage?> ReadLocalMusicCoverAsync(Song song)
    {
        if(!await Task.Run(()=>MusicArtworkPath.SafeLocalSong(song.File)))return null;
        // A manually selected per-track image takes precedence; MP3 tags,
        // Windows local thumbnails and conventional album-folder art follow.
        var manual=await Task.Run(()=>MusicManualCoverStore.Find(MusicCoverRoot,song.File));
        if(manual!=null&&await DecodeMusicCoverFileAsync(manual) is {} chosen)return chosen;
        try
        {
            if(await Task.Run(()=>MusicEmbeddedArtwork.ReadLocal(song.File)) is {} bytes)
            {
                using var stream=new InMemoryRandomAccessStream();
                using(var writer=new DataWriter(stream)){writer.WriteBytes(bytes);await writer.StoreAsync();writer.DetachStream();}
                stream.Seek(0);
                if(await DecodeMusicCoverAsync(stream) is {} embedded)return embedded;
            }
        }
        catch(Exception){}
        try
        {
            var storage=await StorageFile.GetFileFromPathAsync(song.File);
            using var thumbnail=await storage.GetThumbnailAsync(ThumbnailMode.MusicView,320,ThumbnailOptions.None);
            if(thumbnail!=null&&thumbnail.Type==ThumbnailType.Image&&await DecodeMusicCoverAsync(thumbnail) is {} localThumbnail)
                return localThumbnail;
        }
        catch(Exception){}
        var path=await Task.Run(()=>MusicArtworkPath.FolderCover(song.File));
        return path==null?null:await DecodeMusicCoverFileAsync(path);
    }

    private static async Task<byte[]?> NormalizeMusicCoverAsync(string path,CancellationToken cancel)
    {
        if(!await Task.Run(()=>MusicManualCoverStore.IsSelectable(path),cancel))return null;
        var file=await StorageFile.GetFileFromPathAsync(path).AsTask(cancel);
        using var input=await file.OpenReadAsync().AsTask(cancel);
        if(input.Size==0||input.Size>MusicArtworkPath.MaxCoverBytes)return null;
        var decoder=await BitmapDecoder.CreateAsync(input).AsTask(cancel);
        if(decoder.PixelWidth==0||decoder.PixelHeight==0||decoder.PixelWidth>4096||decoder.PixelHeight>4096)return null;
        double scale=Math.Min(1,320d/Math.Max(decoder.PixelWidth,decoder.PixelHeight));
        var transform=new BitmapTransform{ScaledWidth=(uint)Math.Max(1,Math.Round(decoder.PixelWidth*scale)),
            ScaledHeight=(uint)Math.Max(1,Math.Round(decoder.PixelHeight*scale))};
        using var bitmap=await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,transform,
            ExifOrientationMode.RespectExifOrientation,ColorManagementMode.DoNotColorManage).AsTask(cancel);
        using var output=new InMemoryRandomAccessStream();
        var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,output).AsTask(cancel);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync().AsTask(cancel);
        if(output.Size==0||output.Size>MusicManualCoverStore.MaxStoredBytes)return null;
        using var reader=new DataReader(output.GetInputStreamAt(0));
        uint size=(uint)output.Size;if(await reader.LoadAsync(size).AsTask(cancel)!=size)return null;
        var bytes=new byte[(int)size];reader.ReadBytes(bytes);return bytes;
    }

    private async void MusicCover_Click(object sender,RoutedEventArgs args)
    {
        if(!_musicPage||_musicClosing||_musicPickerBusy||_musicCommitBusy||_musicScan!=null||_musicPlaylistPicking||_queue.Current is not {} song)return;
        _musicPickerBusy=true;
        var cancel=_liveLifetime.Token;string root=MusicCoverRoot;
        try
        {
            if(!await Task.Run(()=>MusicArtworkPath.SafeLocalSong(song.File),cancel)){MusicMessage.Text=_resources.GetString("MusicCoverError");return;}
            var paths=await Task.Run(()=>MusicManualCoverStore.FolderImages(song.File),cancel);
            bool overridden=await Task.Run(()=>MusicManualCoverStore.Find(root,song.File)!=null,cancel);
            if(!_musicPage||_musicClosing)return;
            var details=new StackPanel{Spacing=8};
            details.Children.Add(new TextBlock{Text=song.Title,TextWrapping=TextWrapping.Wrap,FontSize=18});
            details.Children.Add(new TextBlock{Text=_resources.GetString("MusicCoverFolder")+":\n"+Path.GetDirectoryName(song.File),TextWrapping=TextWrapping.Wrap,FlowDirection=FlowDirection.LeftToRight});
            var choices=new ComboBox{ItemsSource=paths.Select(path=>Path.GetFileName(path)).ToArray(),HorizontalAlignment=HorizontalAlignment.Stretch,MinHeight=44};
            if(paths.Length>0)details.Children.Add(choices);
            else details.Children.Add(new TextBlock{Text=_resources.GetString("MusicCoverNone"),TextWrapping=TextWrapping.Wrap});
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("MusicCoverChoose"),
                Content=BoundedDialogContent(details),PrimaryButtonText=_resources.GetString("GuideSave"),SecondaryButtonText=_resources.GetString("MusicCoverBrowse"),
                CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close,IsPrimaryButtonEnabled=false};
            choices.SelectionChanged+=(_,_)=>dialog.IsPrimaryButtonEnabled=choices.SelectedIndex>=0;
            bool reset=false;
            if(overridden)
            {
                var clear=new Button{Content=_resources.GetString("MusicCoverReset"),MinHeight=44};
                clear.Click+=(_,_)=>{reset=true;dialog.Hide();};details.Children.Add(clear);
            }
            StyleRmcDialog(dialog);
            var result=await dialog.ShowAsync();
            if(!_musicPage||_musicClosing||cancel.IsCancellationRequested)return;
            bool saved;
            if(reset)saved=await Task.Run(()=>MusicManualCoverStore.Clear(root,song.File),cancel);
            else
            {
                string? path=null;
                if(result==ContentDialogResult.Primary&&choices.SelectedIndex>=0&&choices.SelectedIndex<paths.Length)
                    path=paths[choices.SelectedIndex];
                else if(result==ContentDialogResult.Secondary)
                {
                    var picker=new FileOpenPicker{SuggestedStartLocation=PickerLocationId.MusicLibrary,SettingsIdentifier="RmcMusicCover"};
                    WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
                    foreach(string ext in new[]{".jpg",".jpeg",".png"})picker.FileTypeFilter.Add(ext);
                    path=(await picker.PickSingleFileAsync())?.Path;
                }
                if(path==null||!_musicPage||_musicClosing)return;
                var png=await NormalizeMusicCoverAsync(path,cancel);
                if(!_musicPage||_musicClosing)return;
                saved=png!=null&&await Task.Run(()=>MusicManualCoverStore.Save(root,song.File,png,cancel),cancel);
            }
            if(_musicClosing||!_musicPage)return;
            if(!saved){MusicMessage.Text=_resources.GetString("MusicCoverError");return;}
            MusicMessage.Text=_resources.GetString(reset?"MusicCoverResetDone":"MusicCoverSaved");
            if(_queue.Current is {} current&&string.Equals(current.File,song.File,StringComparison.OrdinalIgnoreCase))
            {ClearMusicCover();RequestMusicCover(current);}
        }
        catch(OperationCanceledException){}
        catch(Exception){if(!_musicClosing&&_musicPage)MusicMessage.Text=_resources.GetString("MusicCoverError");}
        finally{_musicPickerBusy=false;}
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
