using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private sealed record DiscoveryTopic(string Label,string Query);
    private sealed record DiscoveryCard(DiscoveryEntry Entry,string Details,string SaveLabel,Visibility DokVisibility)
    {
        public string Title=>Entry.Title;
        public string Description=>Entry.Description;
        public string Source=>Entry.Source;
    }
    private DiscoveryRepository? _discoveryRepository;
    private IReadOnlyList<DiscoveryEntry> _discoveryResults=[];
    private List<DiscoveryEntry> _discoverySaved=[];
    private bool _discoveryPage,_discoveryBusy,_discoveryClosing,_discoveryShowingSaved,_discoveryChangingCategory,_discoverySaveAllowed=true;
    private CancellationTokenSource? _discoveryJob;
    private long _discoveryGeneration;
    private string DiscoverySavePath=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"discovery-saved.json");
    private readonly DeferredSetup _discoverySetup=new();
    private void InitializeDiscovery()
    {
        Closed+=(_,_)=>{_discoveryClosing=true;_discoveryPage=false;_discoveryJob?.Cancel();};
    }
    private void LoadDiscoveryOnDemand()
    {
        _discoveryRepository=new DiscoveryRepository(Path.Combine(Path.GetDirectoryName(_liveCache)!,"discovery-doksite.stamp"));
        try{_discoverySaved=DiscoveryCatalog.ReadSaved(DiscoverySavePath);}
        catch(Exception){_discoverySaveAllowed=false;}
        _discoveryChangingCategory=true;
        DiscoveryCategory.ItemsSource=new DiscoveryTopic[]{
            new(_resources.GetString("DiscoveryAll"),""),
            new(_resources.GetString("DiscoveryScience"),"Wissenschaft Forschung"),
            new(_resources.GetString("DiscoverySpace"),"Weltraum Universum Astronomie"),
            new(_resources.GetString("DiscoveryUfo"),"UFO UAP Aliens außerirdisches Leben"),
            new(_resources.GetString("DiscoveryMystery"),"Mystery Geister paranormal unerklärlich"),
            new(_resources.GetString("DiscoverySecret"),"Area 51 Geheimprojekte Militärbasis"),
            new(_resources.GetString("DiscoveryHistory"),"Geschichte Archäologie alte Zivilisationen"),
            new(_resources.GetString("DiscoveryNature"),"Natur Tierwelt Tiefsee Ozeane"),
            new(_resources.GetString("DiscoveryTechnology"),"Technik Forschung Zukunft"),
            new(_resources.GetString("DiscoveryReports"),"Reportage Hintergrund"),
            new(_resources.GetString("DiscoveryCrime"),"True Crime Kriminalfall")
        };
        DiscoveryCategory.SelectedIndex=0;_discoveryChangingCategory=false;
        DiscoveryStatus.Text=_resources.GetString("DiscoveryStartHint");
        RefreshDiscoveryControls();
    }
    private void OpenDiscoveryPage()
    {
        if(_discoveryClosing)return;
        try{if(!_discoverySetup.Ensure(LoadDiscoveryOnDemand))return;}
        catch(Exception){_discoveryRepository=null;_discoveryChangingCategory=false;DiscoveryStatus.Text=_resources.GetString("DiscoveryError");return;}
        _discoveryPage=true;RenderDiscoveryCards();RefreshDiscoveryControls();
        if(!_discoverySaveAllowed)DiscoveryStatus.Text=_resources.GetString("DiscoverySaveError");
    }
    private void LeaveDiscoveryPage()
    {
        if(!_discoveryPage)return;
        _discoveryPage=false;++_discoveryGeneration;_discoveryJob?.Cancel();
        if(_discoveryBusy&&!_discoveryClosing)DiscoveryStatus.Text=_resources.GetString("DiscoveryCancelled");
    }
    private void RefreshDiscoveryControls()
    {
        if(_discoveryClosing||DiscoverySearchButton==null||DiscoverySavedButton==null)return;
        DiscoverySearchButton.IsEnabled=!_discoveryBusy;
        DiscoveryCategory.IsEnabled=!_discoveryBusy;
        DiscoveryCancelButton.IsEnabled=_discoveryBusy;
        DiscoverySavedButton.IsEnabled=!_discoveryBusy;
        DiscoverySavedButton.Content=_resources.GetString(_discoveryShowingSaved?"DiscoveryShowSearch":"DiscoveryShowSaved");
    }
    private static string DiscoveryKey(DiscoveryEntry e)=>new Uri(e.Page).AbsoluteUri;
    private bool IsDiscoverySaved(DiscoveryEntry e)=>_discoverySaved.Any(s=>DiscoveryKey(s)==DiscoveryKey(e));
    private void RenderDiscoveryCards()
    {
        if(_discoveryClosing||DiscoveryResults==null)return;
        var entries=_discoveryShowingSaved?_discoverySaved:_discoveryResults;
        DiscoveryResults.ItemsSource=entries.Select(e=>
        {
            string duration=e.DurationSeconds>0?$"{e.DurationSeconds/60} min":_resources.GetString("DiscoveryUnknownDuration");
            string details=string.Join(" · ",new[]{e.Channel,e.Topic,duration}.Where(t=>!string.IsNullOrWhiteSpace(t)));
            return new DiscoveryCard(e,details,_resources.GetString(IsDiscoverySaved(e)?"DiscoveryRemove":"DiscoveryRemember"),
                e.Source==DiscoveryCatalog.DokName?Visibility.Visible:Visibility.Collapsed);
        }).ToArray();
    }
    private void DiscoveryHome_Click(object sender,RoutedEventArgs e)
    {
        foreach(var item in AppNavigation.MenuItems.OfType<NavigationViewItem>())if(item.Tag as string=="discovery"){AppNavigation.SelectedItem=item;break;}
    }
    private async void DiscoverySearch_Click(object sender,RoutedEventArgs e)=>await SearchDiscoveryAsync(DiscoverySearchBox.Text);
    private async void DiscoveryQuery_KeyDown(object sender,KeyRoutedEventArgs e)
    {if(e.Key==global::Windows.System.VirtualKey.Enter){e.Handled=true;await SearchDiscoveryAsync(DiscoverySearchBox.Text);}}
    private async void DiscoveryCategory_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(_discoveryChangingCategory||!_discoveryPage||_discoveryBusy||DiscoveryCategory.SelectedItem is not DiscoveryTopic topic)return;
        if(topic.Query.Length==0){DiscoverySearchBox.Text="";return;}
        DiscoverySearchBox.Text=topic.Query;await SearchDiscoveryAsync(topic.Query);
    }
    private void DiscoveryReset_Click(object sender,RoutedEventArgs e)
    {
        if(_discoveryClosing)return;
        ++_discoveryGeneration;_discoveryJob?.Cancel();_discoveryResults=[];_discoveryShowingSaved=false;
        _discoveryChangingCategory=true;DiscoveryCategory.SelectedIndex=0;_discoveryChangingCategory=false;
        DiscoverySearchBox.Text="";DiscoveryStatus.Text=_resources.GetString("DiscoveryStartHint");
        RenderDiscoveryCards();RefreshDiscoveryControls();
    }
    private void DiscoveryCancel_Click(object sender,RoutedEventArgs e)=>_discoveryJob?.Cancel();
    private void DiscoverySaved_Click(object sender,RoutedEventArgs e)
    {
        if(!_discoveryPage||_discoveryClosing)return;
        _discoveryShowingSaved=!_discoveryShowingSaved;
        RenderDiscoveryCards();RefreshDiscoveryControls();
        DiscoveryStatus.Text=_discoveryShowingSaved?$"{_resources.GetString("DiscoveryShowSaved")}: {_discoverySaved.Count}":$"{_resources.GetString("DiscoveryResultCount")} {_discoveryResults.Count}";
    }
    private async Task SearchDiscoveryAsync(string? input)
    {
        if(!_discoveryPage||_discoveryClosing||_discoveryBusy||_discoveryRepository==null)return;
        string query=(input??"").Trim();
        if(query.Length==0){DiscoveryStatus.Text=_resources.GetString("DiscoveryStartHint");return;}
        LogDiagnostic(DiagnosticModule.Discovery,DiagnosticCode.Search);
        _discoveryBusy=true;_discoveryShowingSaved=false;RefreshDiscoveryControls();
        _discoveryResults=[];RenderDiscoveryCards();
        DiscoveryStatus.Text=_resources.GetString("LiveLoading");
        var job=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);_discoveryJob=job;
        long generation=++_discoveryGeneration;
        try
        {
            var result=await _discoveryRepository.SearchAsync(query,job.Token);
            if(!_discoveryPage||_discoveryClosing||job.IsCancellationRequested||generation!=_discoveryGeneration)return;
            _discoveryResults=result.Results;
            string message=result.Results.Count==0?_resources.GetString("DiscoveryNoResults"):$"{_resources.GetString("DiscoveryResultCount")} {result.Results.Count}";
            if(result.MediathekFailed)message+=" · "+_resources.GetString("DiscoveryMediathekError");
            message+=result.DokStatus switch
            {
                DiscoveryDokStatus.Throttled=>" · "+_resources.GetString("DiscoveryDokWait"),
                DiscoveryDokStatus.Failed=>" · "+_resources.GetString("DiscoveryDokError"),
                DiscoveryDokStatus.Cached=>" · "+_resources.GetString("DiscoveryDokCached"),
                _=>""
            };
            DiscoveryStatus.Text=message;RenderDiscoveryCards();
        }
        catch(OperationCanceledException){if(_discoveryPage&&!_discoveryClosing&&generation==_discoveryGeneration)DiscoveryStatus.Text=_resources.GetString("DiscoveryCancelled");}
        catch(Exception){if(_discoveryPage&&!_discoveryClosing&&generation==_discoveryGeneration){LogDiagnostic(DiagnosticModule.Discovery,DiagnosticCode.Failed);DiscoveryStatus.Text=_resources.GetString("DiscoveryError");}}
        finally{_discoveryJob=null;job.Dispose();_discoveryBusy=false;if(!_discoveryClosing)RefreshDiscoveryControls();}
    }
    private async Task OpenDiscoveryInBrowser(string page)
    {
        foreach(var item in AppNavigation.MenuItems.OfType<NavigationViewItem>())
            if(item.Tag as string=="browser"){AppNavigation.SelectedItem=item;break;}
        await NavigateWebAsync(page);
    }
    private async void DiscoveryOpenPage_Click(object sender,RoutedEventArgs e)
    {
        if((sender as FrameworkElement)?.Tag is DiscoveryEntry item&&DiscoveryCatalog.Valid(item)&&DiscoveryCatalog.SafeOriginalPage(item.Page))
            await OpenDiscoveryInBrowser(item.Page);
    }
    private async void DiscoveryDokDetails_Click(object sender,RoutedEventArgs e)
    {
        if((sender as FrameworkElement)?.Tag is not DiscoveryEntry item||item.Source!=DiscoveryCatalog.DokName||!DiscoveryCatalog.Valid(item)||_discoveryRepository==null)return;
        // Exact documented per-entry DOKsite metadata URL. It is not a
        // new play/stream endpoint, and the same one-minute gate applies.
        if(!_discoveryRepository.AllowDokDetails(DateTimeOffset.UtcNow)){DiscoveryStatus.Text=_resources.GetString("DiscoveryDokWait");return;}
        await OpenDiscoveryInBrowser(item.SourcePage);
    }
    private void DiscoveryToggleSaved_Click(object sender,RoutedEventArgs e)
    {
        if(!_discoverySaveAllowed||(sender as FrameworkElement)?.Tag is not DiscoveryEntry item||!DiscoveryCatalog.Valid(item))return;
        try
        {
            bool exists=IsDiscoverySaved(item);
            List<DiscoveryEntry> proposed=exists?_discoverySaved.Where(s=>DiscoveryKey(s)!=DiscoveryKey(item)).ToList():[.._discoverySaved,DiscoveryCatalog.Remember(item)];
            DiscoveryCatalog.Save(DiscoverySavePath,proposed);_discoverySaved=proposed;
            DiscoveryStatus.Text=_resources.GetString(exists?"DiscoveryRemoved":"DiscoveryAdded");RenderDiscoveryCards();
        }
        catch(Exception){DiscoveryStatus.Text=_resources.GetString("DiscoverySaveError");}
    }
}
