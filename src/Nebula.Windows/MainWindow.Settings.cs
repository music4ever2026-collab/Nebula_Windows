using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    // One source of truth: the existing editor is moved, not copied. The
    // Settings rubric opens the saved local library without fetching TV feeds.
    private void MovePlaylistEditorToSettings(bool settings)
    {
        if(PlaylistEditorPanel==null||LivePlaylistHost==null||SettingsPlaylistHost==null)return;
        var target=settings?SettingsPlaylistHost:LivePlaylistHost;
        if(!ReferenceEquals(PlaylistEditorPanel.Parent,target))
        {
            if(PlaylistEditorPanel.Parent is Panel old)old.Children.Remove(PlaylistEditorPanel);
            target.Children.Add(PlaylistEditorPanel);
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
