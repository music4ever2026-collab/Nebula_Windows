using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    // The XAML declaration already owns the editor in LivePlaylistHost.
    // Parent can be null before attachment, or a different WinRT projection;
    // never use reference equality on that property to decide to add again.
    private bool _playlistEditorInSettings;
    private void MovePlaylistEditorToSettings(bool settings)
    {
        if(PlaylistEditorPanel==null||LivePlaylistHost==null||SettingsPlaylistHost==null)return;
        if(settings!=_playlistEditorInSettings)
        {
            var source=settings?LivePlaylistHost:SettingsPlaylistHost;
            var target=settings?SettingsPlaylistHost:LivePlaylistHost;
            try
            {
                if(target.Children.IndexOf(PlaylistEditorPanel)<0)
                {
                    int oldIndex=source.Children.IndexOf(PlaylistEditorPanel);
                    if(oldIndex<0)return; // Never attach an element of unknown ownership.
                    source.Children.RemoveAt(oldIndex);
                    try { target.Children.Add(PlaylistEditorPanel); }
                    catch(System.Runtime.InteropServices.COMException)
                    {
                        // Restore the original collection if native attachment
                        // is rejected; no copy or playlist data change.
                        if(target.Children.IndexOf(PlaylistEditorPanel)>=0)
                            target.Children.Remove(PlaylistEditorPanel);
                        if(source.Children.IndexOf(PlaylistEditorPanel)<0)
                            source.Children.Insert(Math.Min(oldIndex,source.Children.Count),PlaylistEditorPanel);
                        throw;
                    }
                }
                _playlistEditorInSettings=settings;
            }
            catch(System.Runtime.InteropServices.COMException)
            {
                // A failed navigation must not close the whole application.
                StartupTrace.Step("Playlist editor UI move rejected");
                LibraryError.Text=_resources.GetString("LiveLoadError");
                return;
            }
        }
        if(settings&&SettingsPlaylistExpander.IsExpanded)_=EnsurePlaylistLibraryAsync();
    }

    private async void SettingsPlaylist_Expanding(Expander sender,ExpanderExpandingEventArgs args)
    {if(SettingsContent.Visibility==Visibility.Visible)await EnsurePlaylistLibraryAsync();}

    private void NavigateSettingsLink(string page)
    {
        foreach(var item in AppNavigation.MenuItems.OfType<NavigationViewItem>())
            if(item.Tag as string==page){AppNavigation.SelectedItem=item;return;}
        ShowPage(page);
    }
    private void SettingsBooks_Click(object sender,RoutedEventArgs e)=>NavigateSettingsLink("ebook");
    private void SettingsGuide_Click(object sender,RoutedEventArgs e)
    {
        NavigateSettingsLink("live");DispatcherQueue.TryEnqueue(()=>{if(LiveContent.Visibility==Visibility.Visible)LiveGuide_Click(sender,e);});
    }
    private void SettingsSleep_Click(object sender,RoutedEventArgs e)
    {if(sender is FrameworkElement anchor)SleepButton.Flyout?.ShowAt(anchor);}
}
