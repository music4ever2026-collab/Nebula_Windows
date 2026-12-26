using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private int _homeColumns,_radioColumns;
    private Button[] _homeTiles=[];
    private bool? _musicCompactFilters,_liveCompactControls,_musicSplit;
    private bool? _browserCompactHeader,_discoveryCompactHeader,_catalogCompactHeader,_readerCompactHeading,_readerCompactFooter;

    private void InitializeTabletLayout()
    {
        var tiles=new (Button Tile,TextBlock Label,string Resource)[]{(HomeLiveCard,HomeLiveLabel,"PageLive"),(HomeRadioCard,HomeRadioLabel,"PageRadio"),(HomeMusicCard,HomeMusicLabel,"PageMusic"),(HomeDivxCard,HomeDivxLabel,"PageDivx"),(HomeCommanderCard,HomeCommanderLabel,"PageCommander"),(HomeDiscoveryCard,HomeDiscoveryLabel,"PageDiscovery"),(HomeEbookCard,HomeEbookLabel,"PageEbook"),(HomeBrowserCard,HomeBrowserLabel,"PageBrowser"),(HomeSettingsCard,HomeSettingsLabel,"PageSettings")};
        _homeTiles=tiles.Select(x=>x.Tile).ToArray();
        foreach(var tile in tiles)
        {
            tile.Label.Text=_resources.GetString(tile.Resource);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(tile.Tile,tile.Label.Text);
        }
        RootLayout.SizeChanged+=(_,_)=>ApplyStandardShellSpacing();
        HomeCards.SizeChanged+=(_,_)=>AdaptHomeCards();
        RadioPanelScroll.SizeChanged+=(_,_)=>AdaptRadioPanels();
        MusicFilterGrid.SizeChanged+=(_,_)=>AdaptMusicFilters();
        MusicStandardScroll.SizeChanged+=(_,_)=>AdaptMusicLayout();
        LiveVideoControls.SizeChanged+=(_,_)=>AdaptLiveControls();
        LiveMediaScroll.SizeChanged+=(_,_)=>AdaptVideoLayout(true);
        DivxMediaScroll.SizeChanged+=(_,_)=>AdaptVideoLayout(false);
        CommanderPaneScroll.SizeChanged+=(_,_)=>AdaptCommanderLayout();
        BrowserContent.SizeChanged+=(_,_)=>AdaptBrowserHeader();
        DiscoveryContent.SizeChanged+=(_,_)=>AdaptDiscoveryHeader();
        EbookCatalogPanel.SizeChanged+=(_,_)=>AdaptCatalogHeader();
        EbookReaderPanel.SizeChanged+=(_,_)=>AdaptReaderHeader();
    }

    // Focused video/browser and the dedicated Commander own their margins.
    // On normal pages only, reserve more of the window for content.
    private void ApplyStandardShellSpacing()
    {
        if(!AppNavigation.IsPaneVisible||_commanderPage||_windowPresentation.FocusedMedia||_windowPresentation.Compact)return;
        double width=RootLayout.ActualWidth;
        if(!double.IsFinite(width)||width<=0)return;
        double height=RootLayout.ActualHeight;
        PageLayout.Padding=new Thickness(TabletLayoutPolicy.ShellPadding(width,height));
        PageLayout.RowSpacing=TabletLayoutPolicy.ShellGap(width,height);
        PageTitle.FontSize=TabletLayoutPolicy.CompactHeight(height)?18:22;
    }

    private static void Place(FrameworkElement element,int row,int column,int span=1)
    {
        Grid.SetRow(element,row);Grid.SetColumn(element,column);Grid.SetColumnSpan(element,span);
    }
    private static GridLength Star(double value=1)=>new(value,GridUnitType.Star);
    private static GridLength Pixels(double value)=>new(value);

    private static void FitHeader(ScrollViewer header,double viewportHeight)
    {
        double wanted=TabletLayoutPolicy.HeaderHeight(viewportHeight);
        if(Math.Abs(header.MaxHeight-wanted)>.5)header.MaxHeight=wanted;
    }

    private ScrollViewer BoundedDialogContent(UIElement content)
        =>new(){Content=content,MaxHeight=TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight),
            VerticalScrollMode=ScrollMode.Enabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollMode=ScrollMode.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};

    private void AdaptBrowserHeader()
    {
        double width=BrowserContent.ActualWidth;
        if(!double.IsFinite(width)||width<=0)return;
        FitHeader(BrowserHeaderScroll,BrowserContent.ActualHeight);
        bool compact=TabletLayoutPolicy.CompactBrowserHeader(width);
        if(_browserCompactHeader==compact)return;
        _browserCompactHeader=compact;
        BrowserAddressSecondRow.Height=compact?GridLength.Auto:Pixels(0);
        Place(BrowserNavButtons,0,0,compact?2:1);
        Place(BrowserAddressEntry,compact?1:0,compact?0:1,compact?2:1);
    }

    private void AdaptDiscoveryHeader()
    {
        double width=DiscoveryContent.ActualWidth;
        if(!double.IsFinite(width)||width<=0)return;
        FitHeader(DiscoveryHeaderScroll,DiscoveryContent.ActualHeight);
        bool compact=TabletLayoutPolicy.CompactDiscoveryHeader(width);
        if(_discoveryCompactHeader==compact)return;
        _discoveryCompactHeader=compact;
        DiscoveryQueryColumn.Width=compact?Pixels(0):GridLength.Auto;
        DiscoveryQuerySecondRow.Height=compact?GridLength.Auto:Pixels(0);
        Place(DiscoverySearchBox,0,0,compact?2:1);
        Place(DiscoverySearchActions,compact?1:0,compact?0:1,compact?2:1);
    }

    private void AdaptCatalogHeader()
    {
        double width=EbookCatalogPanel.ActualWidth;
        if(!double.IsFinite(width)||width<=0)return;
        FitHeader(CatalogHeaderScroll,EbookCatalogPanel.ActualHeight);
        bool compact=TabletLayoutPolicy.CompactReaderHeader(width);
        if(_catalogCompactHeader==compact)return;
        _catalogCompactHeader=compact;
        CatalogHeadingSecondRow.Height=compact?GridLength.Auto:Pixels(0);
        Place(CatalogHeadingText,compact?1:0,compact?0:1,compact?3:1);
    }

    private void AdaptReaderHeader()
    {
        double width=EbookReaderPanel.ActualWidth;
        if(!double.IsFinite(width)||width<=0)return;
        bool compact=TabletLayoutPolicy.CompactReaderHeader(width);
        if(_readerCompactHeading!=compact)
        {
            _readerCompactHeading=compact;
            EbookReaderHeadingSecondRow.Height=compact?GridLength.Auto:Pixels(0);
            EbookReaderActionsColumn.Width=compact?Pixels(0):GridLength.Auto;
            Place(EbookTitle,0,1,compact?2:1);
            Place(EbookReaderHeadingActions,compact?1:0,compact?0:2,compact?3:1);
        }
        if(_readerCompactFooter!=compact)
        {
            _readerCompactFooter=compact;
            EbookReaderFooterSecondRow.Height=compact?GridLength.Auto:Pixels(0);
            Place(EbookReaderMessage,compact?1:0,compact?0:1,compact?3:1);
        }
    }

    private void AdaptHomeCards()
    {
        double width=HomeCards.ActualWidth;
        if(!double.IsFinite(width)||width<=0)return;
        HomeMiniActions.Orientation=TabletLayoutPolicy.StackHomeActions(width)?Orientation.Vertical:Orientation.Horizontal;
        int columns=TabletLayoutPolicy.HomeColumns(width);
        if(columns==_homeColumns)return;
        _homeColumns=columns;
        HomeColumnOne.Width=Star();HomeColumnTwo.Width=columns>=2?Star():Pixels(0);
        HomeColumnThree.Width=columns==3?Star():Pixels(0);
        int rows=TabletLayoutPolicy.HomeRows(_homeTiles.Length,columns);
        while(HomeCards.RowDefinitions.Count<rows)HomeCards.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        while(HomeCards.RowDefinitions.Count>rows)HomeCards.RowDefinitions.RemoveAt(HomeCards.RowDefinitions.Count-1);
        for(int i=0;i<_homeTiles.Length;i++)
            Place(_homeTiles[i],i/columns,i%columns);
    }

    private void HomeTile_Click(object sender,RoutedEventArgs args)
    {
        if(sender is not Button button||button.Tag is not string page)return;
        var item=AppNavigation.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(x=>x.Tag as string==page);
        if(item!=null)AppNavigation.SelectedItem=item;
    }

    private void AdaptRadioPanels()
    {
        double width=RadioPanelScroll.ActualWidth,height=RadioPanelScroll.ActualHeight;
        if(!double.IsFinite(width)||width<=0)return;
        int columns=TabletLayoutPolicy.RadioColumns(width);
        double contentHeight=TabletLayoutPolicy.RadioHeight(columns,height);
        if(Math.Abs(RadioPanels.Height-contentHeight)>.5)RadioPanels.Height=contentHeight;
        // A finite host height keeps its nested ListViews virtualized. The
        // outer ScrollViewer exposes all panes even on short/small windows.
        var buttonOrientation=width<320?Orientation.Vertical:Orientation.Horizontal;
        RadioPlaybackButtons.Orientation=buttonOrientation;
        RadioHeaderHint.Visibility=columns==1?Visibility.Collapsed:Visibility.Visible;
        if(columns==_radioColumns)return;
        _radioColumns=columns;
        RadioMediaHost.MinHeight=columns==3?90:36;
        if(columns==3)
        {
            RadioPanels.RowSpacing=0;RadioPanels.ColumnSpacing=14;
            RadioColumnOne.Width=Pixels(280);RadioColumnTwo.Width=Star();RadioColumnThree.Width=Pixels(320);
            RadioRowOne.Height=Star();RadioRowTwo.Height=Pixels(0);RadioRowThree.Height=Pixels(0);
            Place(RadioSearchPane,0,0);Place(RadioNowPane,0,1);Place(RadioResultsPane,0,2);
        }
        else if(columns==2)
        {
            RadioPanels.RowSpacing=8;RadioPanels.ColumnSpacing=10;
            RadioColumnOne.Width=Star();RadioColumnTwo.Width=Star();RadioColumnThree.Width=Pixels(0);
            RadioRowOne.Height=Pixels(315);RadioRowTwo.Height=Star();RadioRowThree.Height=Pixels(0);
            Place(RadioNowPane,0,0,2);Place(RadioSearchPane,1,0);Place(RadioResultsPane,1,1);
        }
        else
        {
            RadioPanels.RowSpacing=10;RadioPanels.ColumnSpacing=0;
            RadioColumnOne.Width=Star();RadioColumnTwo.Width=Pixels(0);RadioColumnThree.Width=Pixels(0);
            RadioRowOne.Height=Pixels(390);RadioRowTwo.Height=Star();RadioRowThree.Height=Star();
            Place(RadioNowPane,0,0);Place(RadioSearchPane,1,0);Place(RadioResultsPane,2,0);
        }
    }

    private void AdaptVideoLayout(bool live)
    {
        var scroll=live?LiveMediaScroll:DivxMediaScroll;
        double width=scroll.ActualWidth,height=scroll.ActualHeight;
        if(!double.IsFinite(width)||width<=0||!double.IsFinite(height)||height<=0)return;
        bool focused=live?_windowPresentation.Live:_windowPresentation.Video||_windowPresentation.Compact;
        bool split=TabletLayoutPolicy.SplitVideo(width);
        var layout=live?LiveMediaLayout:DivxMediaLayout;
        var listColumn=live?LiveListColumn:DivxListColumn;
        var playerColumn=live?LivePlayerColumn:DivxPlayerColumn;
        var firstRow=live?LiveFirstRow:DivxFirstRow;
        var secondRow=live?LiveSecondRow:DivxSecondRow;
        var list=live?LiveListPane:DivxListPane;
        var player=live?LiveVideoPane:DivxVideoPane;
        double wanted=TabletLayoutPolicy.MediaLayoutHeight(height,split,focused);
        if(Math.Abs(layout.Height-wanted)>.5)layout.Height=wanted;
        scroll.VerticalScrollMode=focused?ScrollMode.Disabled:ScrollMode.Enabled;
        scroll.VerticalScrollBarVisibility=focused?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
        listColumn.MinWidth=focused||!split?0:live?185:180;
        listColumn.Width=focused?Pixels(0):split?Star(2):Star();
        playerColumn.Width=focused||split?Star(focused?1:5):Pixels(0);
        firstRow.Height=focused||split?Star():Pixels(440);
        secondRow.Height=focused||split?Pixels(0):Star();
        layout.ColumnSpacing=focused||!split?0:live?16:12;
        layout.RowSpacing=focused||split?0:8;
        Place(player,0,focused||split?1:0);
        Place(list,focused||split?0:1,0);
        if(focused)scroll.ChangeView(null,0,null,true);
    }

    private void AdaptCommanderLayout()
    {
        double width=CommanderPaneScroll.ActualWidth,height=CommanderPaneScroll.ActualHeight;
        if(!double.IsFinite(width)||width<=0||!double.IsFinite(height)||height<=0)return;
        bool split=TabletLayoutPolicy.SplitCommander(width);
        double wanted=TabletLayoutPolicy.CommanderLayoutHeight(height,split);
        if(Math.Abs(CommanderPaneLayout.Height-wanted)>.5)CommanderPaneLayout.Height=wanted;
        CommanderRightColumn.Width=split?Star():Pixels(0);
        CommanderFirstRow.Height=Star();
        CommanderSecondRow.Height=split?Pixels(0):Star();
        CommanderPaneLayout.ColumnSpacing=split?8:0;
        CommanderPaneLayout.RowSpacing=split?0:8;
        Place(CommanderRightHost,split?0:1,split?1:0);
    }

    private void AdaptLiveControls()
    {
        double width=LiveVideoControls.ActualWidth;
        if(!double.IsFinite(width)||width<=0)return;
        bool compact=TabletLayoutPolicy.CompactLiveControls(width);
        if(_liveCompactControls==compact)return;
        _liveCompactControls=compact;
        LiveStopColumn.Width=compact?Star():GridLength.Auto;
        LiveGuideColumn.Width=compact?Pixels(0):GridLength.Auto;
        LiveControlsRow.Height=compact?GridLength.Auto:Pixels(0);
        Place(LiveSources,0,0,compact?2:1);
        Place(LiveStopButton,compact?1:0,compact?0:1);
        Place(LiveGuide,compact?1:0,compact?1:2);
    }

    private void AdaptMusicLayout()
    {
        double width=MusicStandardScroll.ActualWidth,height=MusicStandardScroll.ActualHeight;
        if(!double.IsFinite(width)||width<=0)return;
        bool split=TabletLayoutPolicy.SplitMusic(width);
        double trackerHeight=TabletLayoutPolicy.MusicListHeight(height,split);
        if(Math.Abs(MusicTracks.Height-trackerHeight)>.5)MusicTracks.Height=trackerHeight;
        if(_musicSplit==split)return;
        _musicSplit=split;
        MusicBrowseColumn.Width=split?Star(3):Star();
        MusicPlayerColumn.Width=split?Star(2):Pixels(0);
        MusicSecondRow.Height=split?Pixels(0):GridLength.Auto;
        Place(MusicNowPanel,0,split?1:0);
        Place(MusicBrowsePanel,split?0:1,0);
        MusicCoverFrame.Width=MusicCoverFrame.Height=split?140:112;
    }

    private void AdaptMusicFilters()
    {
        double width=MusicFilterGrid.ActualWidth;
        if(!double.IsFinite(width)||width<=0)return;
        bool compact=TabletLayoutPolicy.CompactMusicFilters(width);
        if(_musicCompactFilters==compact)return;
        _musicCompactFilters=compact;
        MusicSearchColumn.Width=compact?Pixels(0):Star(2);
        MusicSearchRow.Height=compact?GridLength.Auto:Pixels(0);
        Place(MusicSearch,compact?1:0,compact?0:2,compact?2:1);
    }
}
