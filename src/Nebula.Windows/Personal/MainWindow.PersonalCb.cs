using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nebula.Windows.Personal;
using global::Windows.Media.Core;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private FrameworkElement? _personalCbActions;
    private ComboBox? _personalCbGender,_personalCbTag;
    private Button? _personalCbLoad,_personalCbSite,_personalCbReturn;
    private CancellationTokenSource? _personalCbRequest;
    private ContentDialog? _personalCbConsentDialog;
    private long _personalCbRevision;
    private bool _personalCbAllowed,_personalCbBusy,_personalCbUpdating,_personalCbResolving;
    private List<PersonalCbRoom> _personalCbRooms=[];
    private bool PersonalCbMode=>_personalCategory?.SelectedIndex==5;

    private FrameworkElement BuildPersonalCbActions()
    {
        var tools=new StackPanel{Spacing=8,Orientation=Orientation.Horizontal};
        _personalCbGender=new ComboBox{ItemsSource=new[]{PT(PersonalLabel.CbAll),PT(PersonalLabel.CbWomen),PT(PersonalLabel.CbMen),PT(PersonalLabel.CbCouples),PT(PersonalLabel.CbTrans)},
            SelectedIndex=0,MinWidth=120,MinHeight=44};
        _personalCbTag=new ComboBox{ItemsSource=new[]{new PersonalCbTag(PT(PersonalLabel.CbAll),0)},DisplayMemberPath="Label",SelectedIndex=0,MinWidth=150,MinHeight=44};
        _personalCbGender.SelectionChanged+=async(_,_)=>{if(_personalCbAllowed&&!_personalCbUpdating&&PersonalCbMode)await RefreshPersonalCbAsync(true);};
        _personalCbTag.SelectionChanged+=async(_,_)=>{if(_personalCbAllowed&&!_personalCbUpdating&&PersonalCbMode)await RefreshPersonalCbAsync(false);};
        _personalCbLoad=PersonalButton(PersonalLabel.CbRefresh);_personalCbLoad.Click+=async(_,_)=>await LoadPersonalCbAsync();
        _personalCbReturn=PersonalButton(PersonalLabel.CbReturn);_personalCbReturn.Click+=async(_,_)=>{try{_personalCbRequest?.Cancel();}catch(ObjectDisposedException){}SetPersonalExpanded(false);await RefreshPersonalPreviewAsync();};
        _personalCbSite=PersonalButton(PersonalLabel.CbSite);_personalCbSite.Click+=async(_,_)=>await OpenCbWebsiteFallbackAsync();
        foreach(var item in new FrameworkElement[]{_personalCbGender,_personalCbTag,_personalCbLoad,_personalCbReturn,_personalCbSite})tools.Children.Add(item);
        return new ScrollViewer{Visibility=Visibility.Collapsed,HorizontalScrollMode=ScrollMode.Enabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollMode=ScrollMode.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=tools};
    }

    private void ClearPersonalCb()
    {
        ++_personalCbRevision;_personalCbAllowed=false;_personalCbBusy=false;_personalCbResolving=false;
        try{_personalCbRequest?.Cancel();}catch(ObjectDisposedException){} _personalCbRequest=null;
        try{_personalCbConsentDialog?.Hide();}catch(Exception){}
        _personalCbRooms=[];
        if(_personalCbTag!=null&&_personalCbGender!=null)
        {
            _personalCbUpdating=true;_personalCbGender.SelectedIndex=0;
            _personalCbTag.ItemsSource=new[]{new PersonalCbTag(PT(PersonalLabel.CbAll),0)};_personalCbTag.SelectedIndex=0;_personalCbUpdating=false;
        }
        if(_personalFiles!=null&&PersonalCbMode){_personalFiles.SelectedItem=null;_personalFiles.ItemsSource=null;}
        UpdatePersonalCbButtons();
    }
    private void UpdatePersonalCbButtons()
    {
        if(_personalCbLoad==null)return;
        bool active=PersonalCbMode&&PersonalCurrent(_personalViewRevision)&&!_personalOperationBusy;
        _personalCbLoad.IsEnabled=active&&!_personalCbBusy;
        _personalCbGender!.IsEnabled=_personalCbTag!.IsEnabled=active&&_personalCbAllowed;
        _personalCbReturn!.IsEnabled=active&&(_personalPrivatePlayer!=null||_personalCbBusy);
        _personalCbSite!.IsEnabled=active;
    }

    private void ShowPersonalCbDirectory()
    {
        if(!PersonalCbMode||!PersonalCurrent(_personalViewRevision)||_personalFiles==null)return;
        if(!ReferenceEquals(_personalFiles.ItemsSource,_personalCbRooms))_personalFiles.ItemsSource=_personalCbRooms;
        _personalListStatus!.Text=PT(_personalCbAllowed?PersonalLabel.CbPublic:PersonalLabel.CbStart);
        UpdatePersonalCbButtons();
    }

    private bool PersonalCbCurrent(long revision,long view,CancellationToken cancel)=>
        revision==_personalCbRevision&&PersonalCbMode&&PersonalCurrent(view)&&_personalCbAllowed&&!cancel.IsCancellationRequested;
    private (CancellationTokenSource Cancel,long Revision,long View) StartPersonalCbRequest(bool resolving=false)
    {
        try{_personalCbRequest?.Cancel();}catch(ObjectDisposedException){}
        var cts=CancellationTokenSource.CreateLinkedTokenSource(_liveLifetime.Token);
        _personalCbRequest=cts;long revision=++_personalCbRevision;
        _personalCbBusy=true;_personalCbResolving=resolving;UpdatePersonalCbButtons();return(cts,revision,_personalViewRevision);
    }
    private void EndPersonalCbRequest(CancellationTokenSource cts)
    {
        if(ReferenceEquals(_personalCbRequest,cts)){_personalCbRequest=null;_personalCbBusy=false;_personalCbResolving=false;UpdatePersonalCbButtons();bool playing=_personalPrivatePlayer!=null;UpdatePersonalPreviewControls(playing||(_personalCbAllowed&&_personalFiles?.SelectedItem is PersonalCbRoom),playing);}
        cts.Dispose();
    }

    private async Task LoadPersonalCbAsync()
    {
        if(!PersonalCbMode||!PersonalCurrent(_personalViewRevision)||_personalCbBusy)return;
        long view=_personalViewRevision,revision=_personalCbRevision;
        if(!_personalCbAllowed)
        {
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=PT(PersonalLabel.WebAdultTitle),
                Content=PersonalTextBlock(PersonalLabel.CbConsent),PrimaryButtonText=PT(PersonalLabel.WebOpen),
                CloseButtonText=PT(PersonalLabel.Cancel),DefaultButton=ContentDialogButton.Close};
            _personalCbConsentDialog=dialog;
            try
            {
                if(await dialog.ShowAsync()!=ContentDialogResult.Primary||!PersonalCurrent(view)||revision!=_personalCbRevision||!PersonalCbMode)return;
                _personalCbAllowed=true;
            }
            finally{if(ReferenceEquals(_personalCbConsentDialog,dialog))_personalCbConsentDialog=null;}
        }
        await RefreshPersonalCbAsync(true);
    }

    private async Task RefreshPersonalCbAsync(bool tags)
    {
        if(!PersonalCbMode||!PersonalCurrent(_personalViewRevision)||!_personalCbAllowed||_personalCbGender==null||_personalCbTag==null)return;
        SetPersonalExpanded(false);ClearPersonalPreview();
        var request=StartPersonalCbRequest();var cancel=request.Cancel.Token;
        string gender=PersonalCbDirectory.GenderCodes[Math.Clamp(_personalCbGender.SelectedIndex,0,4)];
        string? tag=!tags&&_personalCbTag.SelectedIndex>0&&_personalCbTag.SelectedItem is PersonalCbTag selected&&!string.IsNullOrEmpty(selected.Name)?selected.Name:null;
        _personalListStatus!.Text=PT(PersonalLabel.Working);
        // A genuine filter/refresh starts from the top. Playback/return does
        // not touch ItemsSource; the virtualized room list remains in place.
        _personalCbRooms=[];_personalFiles!.ItemsSource=_personalCbRooms;
        try
        {
            if(tags)
            {
                _personalCbUpdating=true;_personalCbTag.ItemsSource=new[]{new PersonalCbTag(PT(PersonalLabel.CbAll),0)};_personalCbTag.DisplayMemberPath="Label";_personalCbTag.SelectedIndex=0;_personalCbUpdating=false;
                try
                {
                    var all=await PersonalCbDirectory.TagsAsync(gender,cancel);
                    if(!PersonalCbCurrent(request.Revision,request.View,cancel))return;
                    _personalCbUpdating=true;
                    _personalCbTag.ItemsSource=new[]{new PersonalCbTag(PT(PersonalLabel.CbAll),0)}.Concat(all).ToList();
                    _personalCbTag.SelectedIndex=0;_personalCbUpdating=false;
                }
                catch(OperationCanceledException){throw;}
                catch(HttpRequestException ex) when(ex.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Unauthorized){throw;}
                catch(Exception)
                {
                    if(!PersonalCbCurrent(request.Revision,request.View,cancel))return;
                    // Independent public tag endpoint optional; room call is
                    // the originally requested list, never a bypass/retry.
                    _personalCbUpdating=true;_personalCbTag.ItemsSource=new[]{new PersonalCbTag(PT(PersonalLabel.CbAll),0)};_personalCbTag.SelectedIndex=0;_personalCbUpdating=false;
                }
            }
            var rooms=await PersonalCbDirectory.RoomsAsync(gender,tag,cancel);
            if(!PersonalCbCurrent(request.Revision,request.View,cancel))return;
            _personalCbRooms=rooms;_personalFiles.ItemsSource=_personalCbRooms;
            if(rooms.FirstOrDefault() is {} first)_personalFiles.ScrollIntoView(first);
            _personalListStatus.Text=rooms.Count==0?PT(PersonalLabel.CbEmpty):$"{PT(PersonalLabel.CbPublic)} · {rooms.Count}";
        }
        catch(OperationCanceledException){if(PersonalCbCurrent(request.Revision,request.View,CancellationToken.None))_personalListStatus.Text=PT(PersonalLabel.CbUnavailable);}
        catch(Exception){if(PersonalCbCurrent(request.Revision,request.View,cancel))_personalListStatus.Text=PT(PersonalLabel.CbUnavailable);}
        finally{EndPersonalCbRequest(request.Cancel);}
    }

    private void RefreshPersonalCbSelection()
    {
        if(!PersonalCbMode||!PersonalCurrent(_personalViewRevision)||_personalPreviewName==null)return;
        if(_personalCbResolving)try{_personalCbRequest?.Cancel();}catch(ObjectDisposedException){}
        if(_personalFiles?.SelectedItem is PersonalCbRoom room&&_personalCbAllowed)
        {
            _personalPreviewName.Text=room.DisplayName;
            _personalPreviewStatus!.Text=PT(PersonalLabel.CbPlayHint);
            UpdatePersonalPreviewControls(!_personalCbBusy,false);
        }
        else _personalPreviewStatus!.Text=PT(PersonalLabel.CbStart);
        UpdatePersonalCbButtons();
    }

    private async Task PlayPersonalCbAsync()
    {
        if(!PersonalCbMode||!PersonalCurrent(_personalViewRevision)||!_personalCbAllowed||_personalCbBusy||
            _personalFiles?.SelectedItem is not PersonalCbRoom room||!_personalCbRooms.Contains(room))return;
        ClearPersonalPreview();_personalPreviewName!.Text=room.DisplayName;_personalPreviewStatus!.Text=PT(PersonalLabel.Working);
        UpdatePersonalPreviewControls(false,false);
        var request=StartPersonalCbRequest(true);var cancel=request.Cancel.Token;
        long preview=_personalPreviewRevision;
        try
        {
            var uri=await PersonalCbDirectory.StreamAsync(room.Username,cancel);
            if(!PersonalCbCurrent(request.Revision,request.View,cancel)||preview!=_personalPreviewRevision)return;
            var source=MediaSource.CreateFromUri(uri);
            StartPersonalPlayback(source,null,preview);UpdatePersonalCbButtons();
        }
        catch(Exception)
        {
            if(PersonalCbCurrent(request.Revision,request.View,CancellationToken.None)&&preview==_personalPreviewRevision)
            {ReleasePersonalPlayer();_personalPreviewStatus!.Text=PT(PersonalLabel.CbUnavailable);UpdatePersonalPreviewControls(true,false);}
        }
        finally
        {
            EndPersonalCbRequest(request.Cancel);
            if(PersonalCurrent(request.View)&&PersonalCbMode&&preview==_personalPreviewRevision&&_personalPrivatePlayer==null&&_personalFiles?.SelectedItem is PersonalCbRoom)
                UpdatePersonalPreviewControls(true,false);
        }
    }

    private async Task OpenCbWebsiteFallbackAsync()
    {
        if(!PersonalCbMode||!PersonalCurrent(_personalViewRevision)||_personalCategory==null)return;
        _personalCategory.SelectedIndex=4; // explicit request, official website retains its own controls
        await OpenPersonalWebsiteAsync(PersonalWebProvider.CB);
    }
}
