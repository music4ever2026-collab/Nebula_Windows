using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Nebula.Windows.Personal;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private readonly PersonalEntryGesture _personalEntry=new();
    private PersonalAccessStore? _personalAccess;
    private PersonalSession? _personalSession;
    private PersonalFileStore? _personalStore;
    private Grid? _personalHost,_personalManager;
    private ScrollViewer? _personalToolbar;
    private ScrollViewer? _personalGate;
    private PasswordBox? _personalPassword,_personalConfirm;
    private Button? _personalSubmit;
    private TextBlock? _personalGateTitle,_personalGateStatus,_personalListStatus;
    private ComboBox? _personalCategory;
    private ListView? _personalFiles;
    private bool _personalActive,_personalSetupMode,_personalGateBusy,_personalClosing;
    private long _personalViewRevision,_personalListRevision;

    private string PT(PersonalLabel label)=>PersonalText.Get(App.EffectiveLanguage,label);

    private void InitializePersonalEdition()
    {
        Title=PersonalEditionMarker.EditionName;
        // Android Personal opens the gate via six taps on the Explorer title.
        // Match it in the Windows Commander; no private navigation item is
        // ever shown in the public page chrome.
        PageTitle.PointerReleased+=(_,args)=>
        {
            if(!_commanderPage||_personalClosing||_commanderDialog)return;
            if(!_personalEntry.Tap(DateTimeOffset.UtcNow))return;
            args.Handled=true;
            AppNavigation.SelectedItem=null;
            ShowPage("personal");
        };
        Activated+=(_,args)=>
        {
            _personalWindowActive=args.WindowActivationState!=WindowActivationState.Deactivated;
            if(!_personalWindowActive&&_personalActive&&!_personalClosing&&!_personalOwnedPicker)
                LockPersonalView();
        };
        Closed+=(_,_)=>{_personalClosing=true;LockPersonalView();};
    }

    private void UpdatePersonalPage(string page)
    {
        if(page=="commander")
        {
            // The Commander normally hides the title to maximize its two panes.
            // Personal uses that small title as its six-tap entry point.
            PageTitle.Visibility=Visibility.Visible;PageTitle.FontSize=20;PageTitle.MinHeight=36;
        }
        else
        {
            _personalEntry.Reset();PageTitle.FontSize=13;PageTitle.MinHeight=0;
        }
        if(page!="personal")
        {
            if(_personalActive)
            {
                _personalActive=false;LockPersonalView();
                if(_personalHost!=null)_personalHost.Visibility=Visibility.Collapsed;
            }
            return;
        }

        PageTitle.Visibility=Visibility.Visible;PageTitle.Text=PT(PersonalLabel.Area);
        EnsurePersonalPage();
        if(_personalActive)return;
        _personalActive=true;++_personalViewRevision;
        _personalHost!.Visibility=Visibility.Visible;
        ShowPersonalGate();
    }

    private Button PersonalButton(PersonalLabel text)=>new(){Content=PT(text),MinHeight=44};
    private TextBlock PersonalTextBlock(PersonalLabel text,double size=14)=>new(){Text=PT(text),FontSize=size,TextWrapping=TextWrapping.Wrap};
    private void BackFromPersonal()
    {
        foreach(var item in AppNavigation.MenuItems.OfType<NavigationViewItem>())
            if(item.Tag as string=="commander"){AppNavigation.SelectedItem=item;return;}
        ShowPage("home");
    }

    private void EnsurePersonalPage()
    {
        if(_personalHost!=null)return;
        _personalAccess=new PersonalAccessStore(PersonalFileStore.DefaultRoot);
        _personalSession=new PersonalSession(_personalAccess);
        _personalStore=new PersonalFileStore(PersonalFileStore.DefaultRoot,_personalSession);
        _personalHost=new Grid{RowSpacing=8,Visibility=Visibility.Collapsed};
        _personalHost.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _personalHost.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var toolbar=new StackPanel{Spacing=8,Orientation=Orientation.Horizontal};
        var back=PersonalButton(PersonalLabel.Back);
        back.Click+=(_,_)=>BackFromPersonal();
        var lockButton=PersonalButton(PersonalLabel.Lock);
        lockButton.Click+=(_,_)=>LockPersonalView();
        toolbar.Children.Add(back);toolbar.Children.Add(lockButton);
        _personalToolbar=new ScrollViewer{HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=toolbar};
        _personalHost.Children.Add(_personalToolbar);

        var form=new StackPanel{Spacing=12,MaxWidth=480,HorizontalAlignment=HorizontalAlignment.Center,Padding=new Thickness(16)};
        _personalGateTitle=new TextBlock{FontSize=24,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
        form.Children.Add(_personalGateTitle);
        _personalPassword=new PasswordBox{Header=PT(PersonalLabel.Password),MaxLength=128,MinHeight=44};
        _personalConfirm=new PasswordBox{Header=PT(PersonalLabel.Confirm),MaxLength=128,MinHeight=44};
        _personalPassword.KeyDown+=PersonalCredentialKeyDown;_personalConfirm.KeyDown+=PersonalCredentialKeyDown;
        form.Children.Add(_personalPassword);form.Children.Add(_personalConfirm);
        form.Children.Add(PersonalTextBlock(PersonalLabel.Hint));
        _personalSubmit=PersonalButton(PersonalLabel.Unlock);
        _personalSubmit.HorizontalAlignment=HorizontalAlignment.Stretch;
        _personalSubmit.Click+=async(_,_)=>await UnlockPersonalAsync();
        form.Children.Add(_personalSubmit);
        _personalGateStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Colors.OrangeRed)};
        form.Children.Add(_personalGateStatus);
        form.Children.Add(PersonalTextBlock(PersonalLabel.Privacy));
        _personalGate=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollMode=ScrollMode.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=form};
        Grid.SetRow(_personalGate,1);_personalHost.Children.Add(_personalGate);

        _personalManager=new Grid{RowSpacing=8,Visibility=Visibility.Collapsed};
        _personalManager.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _personalManager.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _personalManager.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        _personalManager.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        _personalCategory=new ComboBox{HorizontalAlignment=HorizontalAlignment.Stretch,
            ItemsSource=new[]{PT(PersonalLabel.Images),PT(PersonalLabel.Videos),PT(PersonalLabel.Files),PT(PersonalLabel.Playlists),PT(PersonalLabel.WebArea),PT(PersonalLabel.CbArea)},SelectedIndex=0,MinHeight=44};
        _personalCategory.SelectionChanged+=async(_,_)=>{SetPersonalExpanded(false);ClosePersonalWeb();ClearPersonalCb();ClearPersonalPlaylistNavigation();ConfigurePersonalPlaylistMode();await RefreshPersonalListAsync();};
        _personalManager.Children.Add(_personalCategory);
        var actions=new Grid();_personalManagerActions=actions;_personalFileActions=BuildPersonalActions();actions.Children.Add(_personalFileActions);
        _personalPlaylistActions=BuildPersonalPlaylistActions();actions.Children.Add(_personalPlaylistActions);
        _personalCbActions=BuildPersonalCbActions();actions.Children.Add(_personalCbActions);
        Grid.SetRow(actions,1);_personalManager.Children.Add(actions);
        _personalFiles=new ListView{SelectionMode=ListViewSelectionMode.Multiple,IsMultiSelectCheckBoxEnabled=true,DisplayMemberPath="Name"};
        _personalFiles.SelectionChanged+=(_,_)=>{UpdatePersonalActions();_ = RefreshPersonalPreviewAsync();};
        var previewLayout=BuildPersonalPreviewLayout(_personalFiles);
        Grid.SetRow(previewLayout,2);_personalManager.Children.Add(previewLayout);
        _personalListStatus=new TextBlock{TextWrapping=TextWrapping.Wrap};Grid.SetRow(_personalListStatus,3);_personalManager.Children.Add(_personalListStatus);
        var privateWeb=BuildPersonalWebPane();Grid.SetRow(privateWeb,1);Grid.SetRowSpan(privateWeb,3);_personalManager.Children.Add(privateWeb);
        UpdatePersonalActions();
        Grid.SetRow(_personalManager,1);_personalHost.Children.Add(_personalManager);
        Grid.SetRow(_personalHost,1);PageLayout.Children.Add(_personalHost);
    }

    private void ShowPersonalGate(string? status=null)
    {
        if(!_personalActive||_personalClosing||_personalSession==null)return;
        _personalManager!.Visibility=Visibility.Collapsed;_personalGate!.Visibility=Visibility.Visible;
        _personalPassword!.Password="";_personalConfirm!.Password="";
        var state=_personalAccess!.State();
        _personalSetupMode=state==PersonalCredentialState.New;
        _personalGateTitle!.Text=PT(_personalSetupMode?PersonalLabel.Setup:PersonalLabel.Unlock);
        _personalConfirm.Visibility=_personalSetupMode?Visibility.Visible:Visibility.Collapsed;
        _personalSubmit!.Content=PT(_personalGateBusy?PersonalLabel.Working:_personalSetupMode?PersonalLabel.Setup:PersonalLabel.Unlock);
        _personalSubmit.IsEnabled=!_personalGateBusy&&state!=PersonalCredentialState.Unavailable;
        _personalPassword.IsEnabled=_personalConfirm.IsEnabled=_personalSubmit.IsEnabled;
        _personalGateStatus!.Text=state==PersonalCredentialState.Unavailable?PT(PersonalLabel.Unavailable):status??"";
    }

    private void LockPersonalView()
    {
        ++_personalViewRevision;++_personalListRevision;
        _personalSession?.Lock();CancelPersonalOperations();ClosePersonalWeb();ClearPersonalCb();SetPersonalExpanded(false);ClearPersonalPreview();ClearPersonalPlaylistNavigation();
        if(_personalPassword!=null)_personalPassword.Password="";
        if(_personalConfirm!=null)_personalConfirm.Password="";
        if(_personalFiles!=null){_personalFiles.SelectedItem=null;if(_personalFiles.SelectionMode==ListViewSelectionMode.Multiple)_personalFiles.SelectedItems.Clear();_personalFiles.ItemsSource=null;}
        if(_personalListStatus!=null)_personalListStatus.Text="";
        UpdatePersonalActions();
        if(!_personalClosing&&_personalActive)ShowPersonalGate();
    }

    private async void PersonalCredentialKeyDown(object sender,KeyRoutedEventArgs e)
    {
        if(e.Key!=global::Windows.System.VirtualKey.Enter)return;
        e.Handled=true;await UnlockPersonalAsync();
    }

    private async Task UnlockPersonalAsync()
    {
        if(!_personalActive||_personalClosing||_personalGateBusy||_personalSubmit?.IsEnabled!=true||_personalSession is not {} session)return;
        string credential=_personalPassword!.Password;
        bool create=_personalSetupMode;
        if(create&&!string.Equals(credential,_personalConfirm!.Password,StringComparison.Ordinal))
        {_personalGateStatus!.Text=PT(PersonalLabel.Mismatch);return;}
        if(!PersonalAccessStore.ValidNewPassword(credential))
        {_personalGateStatus!.Text=PT(PersonalLabel.Hint);return;}
        long revision=_personalViewRevision;
        _personalGateBusy=true;
        ShowPersonalGate(PT(PersonalLabel.Working));
        bool ok=false,failed=false;
        try{ok=await Task.Run(()=>session.SetupOrUnlock(credential,create));}
        catch(Exception){failed=true;}
        finally
        {
            credential="";
            _personalGateBusy=false;
        }
        if(_personalClosing||!_personalActive||revision!=_personalViewRevision)
        {
            session.Lock();
            if(!_personalClosing&&_personalActive)ShowPersonalGate();
            return;
        }
        if(!ok||!session.IsUnlocked){ShowPersonalGate(PT(failed?PersonalLabel.Unavailable:PersonalLabel.Failed));return;}
        _personalGate!.Visibility=Visibility.Collapsed;_personalManager!.Visibility=Visibility.Visible;
        ConfigurePersonalPlaylistMode();await RefreshPersonalListAsync();
    }

    private async Task RefreshPersonalListAsync()
    {
        if(PersonalCbMode){ShowPersonalCbDirectory();return;}
        if(PersonalWebMode){UpdatePersonalWebButtons();return;}
        if(PersonalPlaylistMode){await RefreshPersonalPlaylistListAsync();return;}
        if(!_personalActive||_personalClosing||_personalSession?.IsUnlocked!=true||_personalStore==null||_personalCategory?.SelectedIndex is not (>=0 and <=2))return;
        var category=(PersonalCategory)_personalCategory.SelectedIndex;
        long revision=++_personalListRevision;
        ClearPersonalPreview();_personalFiles!.ItemsSource=null;_personalListStatus!.Text=PT(PersonalLabel.Working);UpdatePersonalActions();
        try
        {
            var entries=await Task.Run(()=>_personalStore.List(category));
            if(_personalClosing||!_personalActive||_personalSession?.IsUnlocked!=true||revision!=_personalListRevision)return;
            _personalFiles.ItemsSource=entries;
            _personalListStatus.Text=entries.Count==0?PT(PersonalLabel.Empty):entries.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        }
        catch(Exception){if(!_personalClosing&&_personalActive&&revision==_personalListRevision&&_personalSession?.IsUnlocked==true)_personalListStatus.Text=PT(PersonalLabel.ListError);}
        finally{UpdatePersonalActions();}
    }
}
