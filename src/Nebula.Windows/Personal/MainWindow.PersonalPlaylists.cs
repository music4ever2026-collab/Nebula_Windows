using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nebula.Windows.Personal;
using global::Windows.Media.Core;
using global::Windows.Storage;
using global::Windows.Storage.Pickers;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private FrameworkElement? _personalFileActions,_personalPlaylistActions;
    private Button? _playlistFile,_playlistUrl,_playlistOpen,_playlistRename,_playlistDelete,_playlistBack,_playlistCancel;
    private PersonalPlaylistInfo? _personalOpenPlaylist;
    private List<PersonalStream>? _personalOpenStreams;
    private bool PersonalPlaylistMode=>_personalCategory?.SelectedIndex==3;
    private PersonalPlaylistStore PersonalPlaylists()=>new(PersonalFileStore.DefaultRoot,_personalSession!);

    private FrameworkElement BuildPersonalPlaylistActions()
    {
        var tools=new StackPanel{Spacing=6,Orientation=Orientation.Horizontal};
        _playlistFile=PersonalActionButton(PersonalLabel.PlaylistImport,"\uE8B7",()=>_=ImportPersonalPlaylistAsync(false));
        _playlistUrl=PersonalActionButton(PersonalLabel.PlaylistUrl,"\uE71B",()=>_=ImportPersonalPlaylistAsync(true));
        _playlistOpen=PersonalActionButton(PersonalLabel.PlaylistOpen,"\uE8A7",()=>_=OpenPersonalPlaylistAsync());
        _playlistRename=PersonalActionButton(PersonalLabel.Rename,"\uE70F",()=>_=RenamePersonalPlaylistAsync());
        _playlistDelete=PersonalActionButton(PersonalLabel.Delete,"\uE74D",()=>_=DeletePersonalPlaylistAsync());
        _playlistBack=PersonalButton(PersonalLabel.PlaylistBack);_playlistBack.Click+=async(_,_)=>{ClearPersonalPlaylistNavigation();await RefreshPersonalPlaylistListAsync();};
        _playlistCancel=PersonalActionButton(PersonalLabel.Cancel,"\uE711",()=>_personalOperation?.Cancel());
        foreach(var button in new[]{_playlistFile,_playlistUrl,_playlistOpen,_playlistRename,_playlistDelete,_playlistBack,_playlistCancel})tools.Children.Add(button);
        return new ScrollViewer{Visibility=Visibility.Collapsed,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=tools};
    }

    private void ClearPersonalPlaylistNavigation()
    {
        _personalOpenPlaylist=null;_personalOpenStreams=null;
        if(_personalFiles!=null&&PersonalPlaylistMode){_personalFiles.SelectedItem=null;_personalFiles.ItemsSource=null;}
        ClearPersonalPreview();
    }

    private void ConfigurePersonalPlaylistMode()
    {
        if(_personalFiles==null)return;
        _personalFiles.ItemsSource=null;
        _personalFiles.SelectionMode=PersonalPlaylistMode||PersonalCbMode||PersonalWebMode?ListViewSelectionMode.Single:ListViewSelectionMode.Multiple;
        _personalFiles.IsMultiSelectCheckBoxEnabled=!PersonalPlaylistMode&&!PersonalCbMode&&!PersonalWebMode;
        _personalFiles.DisplayMemberPath=PersonalCbMode?"DisplayName":"Name";
        if(_personalFileActions!=null)_personalFileActions.Visibility=PersonalPlaylistMode||PersonalWebMode||PersonalCbMode?Visibility.Collapsed:Visibility.Visible;
        if(_personalPlaylistActions!=null)_personalPlaylistActions.Visibility=PersonalPlaylistMode?Visibility.Visible:Visibility.Collapsed;
        if(_personalCbActions!=null)_personalCbActions.Visibility=PersonalCbMode?Visibility.Visible:Visibility.Collapsed;
        if(_personalManagerActions!=null)_personalManagerActions.Visibility=PersonalWebMode?Visibility.Collapsed:Visibility.Visible;
        if(_personalPreviewLayout!=null)_personalPreviewLayout.Visibility=PersonalWebMode?Visibility.Collapsed:Visibility.Visible;
        if(_personalListStatus!=null)_personalListStatus.Visibility=PersonalWebMode?Visibility.Collapsed:Visibility.Visible;
        if(_personalWebPane!=null)_personalWebPane.Visibility=PersonalWebMode?Visibility.Visible:Visibility.Collapsed;
        UpdatePersonalActions();
    }

    private void UpdatePersonalPlaylistActions(bool ready)
    {
        if(_playlistFile==null)return;
        bool atRoot=_personalOpenPlaylist==null,selected=_personalFiles?.SelectedItem is PersonalPlaylistInfo;
        bool active=PersonalPlaylistMode&&ready;
        _playlistFile.IsEnabled=_playlistUrl!.IsEnabled=active&&atRoot;
        _playlistOpen!.IsEnabled=_playlistRename!.IsEnabled=_playlistDelete!.IsEnabled=active&&atRoot&&selected;
        _playlistBack!.IsEnabled=active&&!atRoot;
        _playlistCancel!.IsEnabled=PersonalPlaylistMode&&_personalOperationBusy&&_personalOperation?.IsCancellationRequested==false;
        foreach(var button in new[]{_playlistFile,_playlistUrl,_playlistOpen,_playlistRename,_playlistDelete})
            button!.Visibility=atRoot?Visibility.Visible:Visibility.Collapsed;
        _playlistBack.Visibility=atRoot?Visibility.Collapsed:Visibility.Visible;
    }

    private async Task RefreshPersonalPlaylistListAsync()
    {
        if(!PersonalPlaylistMode||!PersonalCurrent(_personalViewRevision)||_personalFiles==null)return;
        long view=_personalViewRevision,revision=++_personalListRevision;
        ClearPersonalPreview();_personalFiles.ItemsSource=null;
        _personalListStatus!.Text=PT(PersonalLabel.Working);UpdatePersonalActions();
        try
        {
            if(_personalOpenPlaylist!=null&&_personalOpenStreams!=null)
            {
                _personalFiles.ItemsSource=_personalOpenStreams;
                _personalListStatus.Text=$"{_personalOpenPlaylist.Name} · {_personalOpenStreams.Count}";return;
            }
            var entries=await Task.Run(()=>PersonalPlaylists().List(_liveLifetime.Token));
            if(!PersonalCurrent(view)||revision!=_personalListRevision||!PersonalPlaylistMode)return;
            _personalFiles.ItemsSource=entries;_personalListStatus.Text=entries.Count==0?PT(PersonalLabel.Empty):entries.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        }
        catch(Exception){if(PersonalCurrent(view)&&revision==_personalListRevision&&PersonalPlaylistMode)_personalListStatus.Text=PT(PersonalLabel.ListError);}
        finally{UpdatePersonalActions();}
    }

    private Task OpenPersonalPlaylistAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        if(!PersonalPlaylistMode||_personalFiles?.SelectedItem is not PersonalPlaylistInfo item)return new(0,1);
        var streams=await PersonalPlaylists().ReadAsync(item,cancel);
        if(!PersonalCurrent(revision)||cancel.IsCancellationRequested)return new(0,0,true);
        _personalOpenPlaylist=item;_personalOpenStreams=streams;return new(streams.Count,0);
    });

    private Task ImportPersonalPlaylistAsync(bool remote)=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        if(!PersonalPlaylistMode||_personalOpenPlaylist!=null)return new(0,1);
        StorageFile? file=null;
        if(!remote)
        {
            var picker=new FileOpenPicker();picker.FileTypeFilter.Add(".m3u");picker.FileTypeFilter.Add(".m3u8");
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            file=await PersonalPickerAsync<StorageFile>(async()=>await picker.PickSingleFileAsync(),revision,cancel);
            if(file==null||string.IsNullOrEmpty(file.Path)||!PersonalCurrent(revision))return new(0,0,true);
        }
        var nameBox=new TextBox{Header=PT(PersonalLabel.PlaylistName),MaxLength=120,IsSpellCheckEnabled=false,
            Text=file==null?"":Path.GetFileNameWithoutExtension(file.Name)};
        var addressBox=new TextBox{Header=PT(PersonalLabel.PlaylistUrl),MaxLength=8192,IsSpellCheckEnabled=false,IsTextPredictionEnabled=false};
        var panel=new StackPanel{Spacing=8};panel.Children.Add(nameBox);if(remote)panel.Children.Add(addressBox);
        panel.Children.Add(PersonalTextBlock(PersonalLabel.PlaylistHint));
        try
        {
            if(!await PersonalConfirmAsync(remote?PersonalLabel.PlaylistUrl:PersonalLabel.PlaylistImport,panel,revision,cancel))return new(0,0,true);
            string name=nameBox.Text.Trim(),address=addressBox.Text.Trim();
            if(!PersonalPlaylistStore.ValidName(name)||remote&&!PersonalPlaylistStore.WebUri(address,out _))return new(0,1);
            var store=PersonalPlaylists();
            await (remote?store.ImportUrlAsync(address,name,cancel):store.ImportFileAsync(file!.Path,name,cancel));
            return new(1,0);
        }
        finally{nameBox.Text="";addressBox.Text="";}
    });

    private Task RenamePersonalPlaylistAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        if(!PersonalPlaylistMode||_personalFiles?.SelectedItem is not PersonalPlaylistInfo item)return new(0,1);
        var name=new TextBox{Header=PT(PersonalLabel.PlaylistName),Text=item.Name,MaxLength=120};
        if(!await PersonalConfirmAsync(PersonalLabel.Rename,name,revision,cancel))return new(0,0,true);
        string title=name.Text.Trim();
        if(title==item.Name)return new(0,0);
        await Task.Run(()=>PersonalPlaylists().Rename(item,title,cancel),cancel);return new(1,0);
    });
    private Task DeletePersonalPlaylistAsync()=>RunPersonalOperationAsync(async(revision,cancel)=>
    {
        if(!PersonalPlaylistMode||_personalFiles?.SelectedItem is not PersonalPlaylistInfo item)return new(0,1);
        if(!await PersonalConfirmAsync(PersonalLabel.Delete,new TextBlock{Text=PT(PersonalLabel.PlaylistDelete),TextWrapping=TextWrapping.Wrap},revision,cancel))return new(0,0,true);
        await Task.Run(()=>PersonalPlaylists().DeleteConfirmed(item,cancel),cancel);return new(1,0);
    });

    private void RefreshPersonalStreamSelection()
    {
        if(!PersonalCurrent(_personalViewRevision)||_personalOperationBusy||_personalPreviewName==null)return;
        if(_personalOpenPlaylist!=null&&_personalFiles?.SelectedItem is PersonalStream stream)
        {
            _personalPreviewName.Text=stream.Name;_personalPreviewStatus!.Text=PT(PersonalLabel.PlaylistPlayHint);
            UpdatePersonalPreviewControls(true,false);
        }
        else if(_personalFiles?.SelectedItem is PersonalPlaylistInfo list)
        {_personalPreviewName.Text=list.Name;_personalPreviewStatus!.Text=PT(PersonalLabel.PlaylistOpen);}
        else _personalPreviewStatus!.Text=PT(PersonalLabel.PlaylistSelect);
    }

    private void PlayPersonalStream()
    {
        if(!PersonalPlaylistMode||!PersonalCurrent(_personalViewRevision)||_personalOperationBusy||_personalOpenStreams==null||
            _personalFiles?.SelectedItem is not PersonalStream stream||!_personalOpenStreams.Contains(stream)||
            !PersonalPlaylistStore.WebUri(stream.Url,out var uri))return;
        ClearPersonalPreview();_personalPreviewName!.Text=stream.Name;
        try
        {
            // Same private video surface and manual controls as local videos.
            // Only the user's chosen HTTP(S) source is passed to the native player.
            var source=MediaSource.CreateFromUri(uri);
            StartPersonalPlayback(source,null,_personalPreviewRevision);
        }
        catch(Exception)
        {ReleasePersonalPlayer();UpdatePersonalPreviewControls(true,false);_personalPreviewStatus!.Text=PT(PersonalLabel.PreviewUnavailable);}
    }
}
