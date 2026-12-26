using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Globalization;
using System.Runtime.InteropServices;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace Nebula.Windows;

public sealed partial class MainWindow : Window
{
    private sealed record AlarmRow(RadioAlarm Alarm,string Time,string Station,string Details);
    private enum AlarmAudio {None,Radio,Local,Signal,SystemBeep}
    private List<RadioAlarm> _alarms=[];
    private bool _alarmCanSave=true,_alarmEditing,_alarmClosing;
    private readonly DispatcherTimer _alarmTicker=new(){Interval=TimeSpan.FromSeconds(5)};
    private readonly DispatcherTimer _alarmAudioTimeout=new(){Interval=TimeSpan.FromSeconds(20)};
    private readonly DispatcherTimer _alarmBeepTimer=new(){Interval=TimeSpan.FromSeconds(2)};
    private DateTimeOffset _alarmZoneRefresh=DateTimeOffset.MinValue;
    private TimeZoneInfo _alarmZone=TimeZoneInfo.Local;
    private RadioAlarm? _ringingAlarm;
    private int _ringingCount;
    private long _alarmGeneration;
    private AlarmAudio _alarmAudioMode;
    private MediaPlayer? _alarmMedia;
    private MediaSource? _alarmMediaSource;
    private IRandomAccessStream? _alarmToneStream;
    private string AlarmPath=>Path.Combine(Path.GetDirectoryName(_liveCache)!,"radio-alarms.json");

    private void InitializeAlarm()
    {
        try{_alarms=RadioAlarmClock.Read(AlarmPath);}
        catch(Exception){_alarmCanSave=false;AlarmStatus.Text=_resources.GetString("AlarmError");}
        _alarmTicker.Tick+=(_,_)=>CheckAlarms();
        _alarmAudioTimeout.Tick+=(_,_)=>{_alarmAudioTimeout.Stop();if(_ringingAlarm!=null)_=AlarmAudioFailureAsync(_alarmAudioMode);};
        _alarmBeepTimer.Tick+=(_,_)=>{if(_ringingAlarm!=null)try{MessageBeep(uint.MaxValue);}catch(Exception){}};
        Closed+=(_,_)=>{_alarmClosing=true;_alarmTicker.Stop();StopAlarm();};
        RefreshAlarmRows();CheckAlarms();UpdateAlarmTimer();
    }
    private CultureInfo AlarmCulture()
    {
        try{return CultureInfo.GetCultureInfo(LanguagePreferenceStore.Load()??LanguagePreferenceStore.GetSystemLanguage());}
        catch(CultureNotFoundException){return CultureInfo.CurrentCulture;}
    }
    private static readonly DayOfWeek[] AlarmDays=[DayOfWeek.Monday,DayOfWeek.Tuesday,DayOfWeek.Wednesday,DayOfWeek.Thursday,DayOfWeek.Friday,DayOfWeek.Saturday,DayOfWeek.Sunday];
    private string AlarmRepeatText(int mask)=>mask==0?_resources.GetString("AlarmOnce"):string.Join(" · ",AlarmDays.Where(d=>(mask&(1<<(int)d))!=0).Select(d=>AlarmCulture().DateTimeFormat.GetAbbreviatedDayName(d)));
    private void RefreshAlarmRows(Guid? selection=null)
    {
        if(_alarmClosing||AlarmList==null)return;
        if(!selection.HasValue&&AlarmList.SelectedItem is AlarmRow old)selection=old.Alarm.Id;
        var rows=_alarms.OrderBy(a=>a.Hour).ThenBy(a=>a.Minute).Select(a=>
        {
            string detail=AlarmRepeatText(a.DaysMask)+" · "+_resources.GetString(a.Enabled?"AlarmEnabled":"AlarmDisabled");
            if(a.Enabled&&a.NextUtc is DateTimeOffset next)detail+=" · "+next.ToLocalTime().ToString("g",AlarmCulture());
            return new AlarmRow(a,$"{a.Hour:00}:{a.Minute:00}",a.StationName,detail);
        }).ToArray();
        AlarmList.ItemsSource=rows;AlarmList.SelectedItem=rows.FirstOrDefault(r=>r.Alarm.Id==selection);
        UpdateAlarmControls();
    }
    private void UpdateAlarmControls()
    {
        if(_alarmClosing||AlarmNewButton==null||AlarmToggleButton==null||AlarmDeleteButton==null)return;
        var row=AlarmList.SelectedItem as AlarmRow;
        AlarmNewButton.IsEnabled=_alarmCanSave&&!_alarmEditing&&_alarms.Count<RadioAlarmClock.Limit;
        AlarmEditButton.IsEnabled=_alarmCanSave&&!_alarmEditing&&row!=null;
        AlarmToggleButton.IsEnabled=AlarmDeleteButton.IsEnabled=AlarmEditButton.IsEnabled;
        AlarmToggleButton.Content=_resources.GetString(row?.Alarm.Enabled==true?"AlarmDisable":"AlarmEnable");
    }
    private void AlarmSelection_Changed(object sender,SelectionChangedEventArgs e)=>UpdateAlarmControls();
    private async void AlarmNew_Click(object sender,RoutedEventArgs e)=>await EditAlarmAsync(null);
    private async void AlarmEdit_Click(object sender,RoutedEventArgs e)
    {if(AlarmList.SelectedItem is AlarmRow row)await EditAlarmAsync(row.Alarm);}
    private async Task EditAlarmAsync(RadioAlarm? old)
    {
        if(!_alarmCanSave||_alarmEditing||_alarmClosing)return;
        _alarmEditing=true;UpdateAlarmControls();
        try
        {
            var stations=_radioFavorites.Where(s=>RadioAlarmClock.ValidStream(s.Url)).ToList();
            var station=new ComboBox{Header=_resources.GetString("AlarmStation"),ItemsSource=stations,DisplayMemberPath="Name",HorizontalAlignment=HorizontalAlignment.Stretch};
            if(old!=null)station.SelectedItem=stations.FirstOrDefault(s=>RadioAlarmClock.StationMatches(old,s.StationUuid,s.Url));
            var time=new TimePicker{Header=_resources.GetString("AlarmTime"),ClockIdentifier="24HourClock",Time=new TimeSpan(old?.Hour??7,old?.Minute??0,0),FlowDirection=FlowDirection.LeftToRight};
            var enabled=new CheckBox{Content=_resources.GetString("AlarmEnabled"),IsChecked=old?.Enabled??true};
            var dayPanel=new StackPanel{Spacing=3};
            dayPanel.Children.Add(new TextBlock{Text=_resources.GetString("AlarmRepeat")});
            var days=new List<(DayOfWeek Day,CheckBox Box)>();
            var dayRow1=new StackPanel{Orientation=Orientation.Horizontal,Spacing=4};
            var dayRow2=new StackPanel{Orientation=Orientation.Horizontal,Spacing=4};
            foreach(var day in AlarmDays)
            {
                var check=new CheckBox{Content=AlarmCulture().DateTimeFormat.GetAbbreviatedDayName(day),IsChecked=((old?.DaysMask??0)&(1<<(int)day))!=0,MinWidth=56};
                days.Add((day,check));(days.Count<=4?dayRow1:dayRow2).Children.Add(check);
            }
            dayPanel.Children.Add(dayRow1);dayPanel.Children.Add(dayRow2);
            string? tone=old?.TonePath;
            var toneLabel=new TextBlock{Text=tone==null?_resources.GetString("AlarmDefaultTone"):Path.GetFileName(tone),TextWrapping=TextWrapping.Wrap};
            var toneButtons=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
            var pickTone=new Button{Content=_resources.GetString("AlarmChooseTone")};
            var defaultTone=new Button{Content=_resources.GetString("AlarmDefaultTone")};
            toneButtons.Children.Add(pickTone);toneButtons.Children.Add(defaultTone);
            var panel=new StackPanel{Spacing=9,MinWidth=230};
            panel.Children.Add(enabled);panel.Children.Add(time);panel.Children.Add(dayPanel);panel.Children.Add(new TextBlock{Text=_resources.GetString("AlarmRepeatHint"),TextWrapping=TextWrapping.Wrap});
            panel.Children.Add(station);
            if(stations.Count==0)panel.Children.Add(new TextBlock{Text=_resources.GetString("AlarmNoFavorites"),TextWrapping=TextWrapping.Wrap});
            panel.Children.Add(new TextBlock{Text=_resources.GetString("AlarmFallback")});panel.Children.Add(toneLabel);panel.Children.Add(toneButtons);
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString(old==null?"AlarmNewTitle":"AlarmEditTitle"),
                Content=new ScrollViewer{MaxHeight=Math.Min(520,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)),Content=panel},PrimaryButtonText=_resources.GetString("AlarmSave"),CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close,
                IsPrimaryButtonEnabled=station.SelectedItem!=null};
            station.SelectionChanged+=(_,_)=>dialog.IsPrimaryButtonEnabled=station.SelectedItem!=null;
            bool picking=false;
            defaultTone.Click+=(_,_)=>{if(!picking){tone=null;toneLabel.Text=_resources.GetString("AlarmDefaultTone");}};
            pickTone.Click+=async(_,_)=>
            {
                if(picking)return;picking=true;pickTone.IsEnabled=false;dialog.IsPrimaryButtonEnabled=false;
                try
                {
                    var picker=new FileOpenPicker();
                    WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
                    foreach(string ext in RadioAlarmClock.ToneExtensions)picker.FileTypeFilter.Add(ext);
                    if(await picker.PickSingleFileAsync() is {} file&&RadioAlarmClock.ValidTone(file.Path))
                    {tone=file.Path;toneLabel.Text=file.Name;}
                }
                catch(Exception){toneLabel.Text=_resources.GetString("AlarmError");}
                finally{picking=false;pickTone.IsEnabled=true;dialog.IsPrimaryButtonEnabled=station.SelectedItem!=null;}
            };
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary||picking||_alarmClosing||station.SelectedItem is not RadioStation chosen)return;
            int mask=days.Where(d=>d.Box.IsChecked==true).Aggregate(0,(m,d)=>m|(1<<(int)d.Day));
            var config=new RadioAlarm(old?.Id??Guid.NewGuid(),(int)time.Time.TotalHours,time.Time.Minutes,mask,
                chosen.StationUuid??"",chosen.Url,chosen.Name.Length>256?chosen.Name[..256]:chosen.Name,tone,false);
            var next=RadioAlarmClock.Arm(config,DateTimeOffset.UtcNow,TimeZoneInfo.Local,enabled.IsChecked==true);
            if(PersistAlarmEdits([.._alarms.Where(a=>a.Id!=next.Id),next])){RefreshAlarmRows(next.Id);AlarmStatus.Text=_resources.GetString("AlarmSaved");}
        }
        catch(Exception){if(!_alarmClosing)AlarmStatus.Text=_resources.GetString("AlarmError");}
        finally{_alarmEditing=false;if(!_alarmClosing)UpdateAlarmControls();}
    }
    private void AlarmToggle_Click(object sender,RoutedEventArgs e)
    {
        if(!_alarmCanSave||_alarmEditing||AlarmList.SelectedItem is not AlarmRow row)return;
        var old=row.Alarm;
        if(!old.Enabled&&!_radioFavorites.Any(s=>RadioAlarmClock.StationMatches(old,s.StationUuid,s.Url)))
        {AlarmStatus.Text=_resources.GetString("AlarmNoFavorites");return;}
        try
        {
            var next=RadioAlarmClock.Arm(old,DateTimeOffset.UtcNow,TimeZoneInfo.Local,!old.Enabled);
            if(PersistAlarmEdits(_alarms.Select(a=>a.Id==old.Id?next:a).ToList()))
            {if(!next.Enabled&&_ringingAlarm?.Id==old.Id)StopAlarm();RefreshAlarmRows(old.Id);AlarmStatus.Text=_resources.GetString("AlarmSaved");}
        }
        catch(Exception){AlarmStatus.Text=_resources.GetString("AlarmError");}
    }
    private async void AlarmDelete_Click(object sender,RoutedEventArgs e)
    {
        if(!_alarmCanSave||_alarmEditing||AlarmList.SelectedItem is not AlarmRow row)return;
        _alarmEditing=true;UpdateAlarmControls();
        try
        {
            var dialog=new ContentDialog{XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection,Title=_resources.GetString("AlarmDeleteTitle"),
                Content=row.Time+" · "+row.Station,PrimaryButtonText=_resources.GetString("AlarmConfirmDelete"),CloseButtonText=_resources.GetString("RadioDialogCancel"),DefaultButton=ContentDialogButton.Close};
            if(await dialog.ShowAsync()==ContentDialogResult.Primary&&!_alarmClosing&&PersistAlarmEdits(_alarms.Where(a=>a.Id!=row.Alarm.Id).ToList()))
            {if(_ringingAlarm?.Id==row.Alarm.Id)StopAlarm();RefreshAlarmRows();AlarmStatus.Text=_resources.GetString("AlarmSaved");}
        }
        catch(Exception){if(!_alarmClosing)AlarmStatus.Text=_resources.GetString("AlarmError");}
        finally{_alarmEditing=false;if(!_alarmClosing)UpdateAlarmControls();}
    }
    private bool PersistAlarmEdits(List<RadioAlarm> next)
    {
        if(!_alarmCanSave)return false;
        try{RadioAlarmClock.Save(AlarmPath,next);_alarms=next;UpdateAlarmTimer();return true;}
        catch(Exception){AlarmStatus.Text=_resources.GetString("AlarmError");return false;}
    }
    private void UpdateAlarmTimer()
    {
        if(_alarmClosing)return;
        bool active=_alarms.Any(a=>a.Enabled);
        if(active&&!_alarmTicker.IsEnabled)_alarmTicker.Start();
        else if(!active&&_alarmTicker.IsEnabled)_alarmTicker.Stop();
    }
    private void CheckAlarms()
    {
        if(_alarmClosing||!_alarms.Any(a=>a.Enabled))return;
        try
        {
            var now=DateTimeOffset.UtcNow;
            if(now-_alarmZoneRefresh>TimeSpan.FromMinutes(1)||now<_alarmZoneRefresh)
            {TimeZoneInfo.ClearCachedData();_alarmZone=TimeZoneInfo.Local;_alarmZoneRefresh=now;}
            var evaluations=_alarms.Select(a=>RadioAlarmClock.Evaluate(a,now,_alarmZone)).ToList();
            if(evaluations.Any(e=>!_alarms.Contains(e.Alarm)))
            {
                var next=evaluations.Select(e=>e.Alarm).ToList();
                // Consume before ringing, even if persistence fails: no in-process duplicates.
                _alarms=next;
                try{if(_alarmCanSave)RadioAlarmClock.Save(AlarmPath,next);}
                catch(Exception){AlarmStatus.Text=_resources.GetString("AlarmError");}
                RefreshAlarmRows();UpdateAlarmTimer();
            }
            var due=evaluations.Where(e=>e.Ring).Select(e=>e.Alarm).ToList();
            if(evaluations.Any(e=>e.Missed))AlarmStatus.Text=_resources.GetString("AlarmMissed");
            if(due.Count>0)
            {
                if(_ringingAlarm==null){_ringingCount=due.Count;StartAlarm(due[0]);}
                else{_ringingCount+=due.Count;UpdateRingingText();}
            }
        }
        catch(Exception){AlarmStatus.Text=_resources.GetString("AlarmError");}
    }
    private void StartAlarm(RadioAlarm alarm)
    {
        if(_alarmClosing)return;
        _ringingAlarm=alarm;++_alarmGeneration;
        // Alarm takes priority over NEBULA sleep/normal playback.
        if(_sleep.Active)SaveSleep(_sleep.Cancel());
        StopRadio();StopMusic();StopLive();StopDivx();
        if(_web?.CoreWebView2 is {} core)_=PauseWebForAlarmAsync(core);
        AlarmRingingBanner.Visibility=Visibility.Visible;UpdateRingingText();
        try{if(AppWindow.Presenter is OverlappedPresenter p&&p.State==OverlappedPresenterState.Minimized){p.Restore();Activate();}}
        catch(Exception){}
        var station=_radioFavorites.FirstOrDefault(s=>RadioAlarmClock.StationMatches(alarm,s.StationUuid,s.Url));
        try
        {
            if(station!=null){PlayAlarmMedia(MediaSource.CreateFromUri(new Uri(station.Url)),AlarmAudio.Radio);return;}
        }
        catch(Exception){}
        _=PlayAlarmFallbackAsync();
    }
    private static async Task PauseWebForAlarmAsync(Microsoft.Web.WebView2.Core.CoreWebView2 core)
    {try{await core.ExecuteScriptAsync("document.querySelectorAll('audio,video').forEach(m=>m.pause());");}catch(Exception){}}
    private void UpdateRingingText()
    {
        if(_ringingAlarm==null||_alarmClosing)return;
        string mode=_resources.GetString(_alarmAudioMode==AlarmAudio.Radio?"AlarmRadioMode":_alarmAudioMode==AlarmAudio.None?"LiveLoading":"AlarmFallbackMode");
        AlarmRingingText.Text=_ringingAlarm.StationName+" · "+mode+(_ringingCount>1?$" (+{_ringingCount-1})":"");
    }
    private void PlayAlarmMedia(MediaSource source,AlarmAudio mode,IRandomAccessStream? stream=null)
    {
        ReleaseAlarmMedia();SetAlarmAudioMode(mode);_alarmMediaSource=source;_alarmToneStream=stream;
        var player=new MediaPlayer{AudioCategory=mode==AlarmAudio.Radio?MediaPlayerAudioCategory.Media:MediaPlayerAudioCategory.SoundEffects,IsLoopingEnabled=mode!=AlarmAudio.Radio};
        _alarmMedia=player;long generation=_alarmGeneration;
        player.PlaybackSession.PlaybackStateChanged+=(session,_)=>DispatcherQueue.TryEnqueue(()=>
        {
            if(_alarmClosing||_ringingAlarm==null||_alarmMedia!=player||generation!=_alarmGeneration)return;
            if(session.PlaybackState==MediaPlaybackState.Playing){_alarmAudioTimeout.Stop();UpdateRingingText();}
            else if(mode==AlarmAudio.Radio&&session.PlaybackState==MediaPlaybackState.Buffering&&!_alarmAudioTimeout.IsEnabled)_alarmAudioTimeout.Start();
        });
        player.MediaFailed+=(_,_)=>DispatcherQueue.TryEnqueue(()=>{if(_alarmMedia==player&&generation==_alarmGeneration)_=AlarmAudioFailureAsync(mode);});
        player.MediaEnded+=(_,_)=>DispatcherQueue.TryEnqueue(()=>{if(_alarmMedia==player&&generation==_alarmGeneration&&mode==AlarmAudio.Radio)_=AlarmAudioFailureAsync(mode);});
        player.Source=source;player.Play();_alarmAudioTimeout.Start();
    }
    private void SetAlarmAudioMode(AlarmAudio mode){_alarmAudioMode=mode;UpdateRingingText();}
    private async Task AlarmAudioFailureAsync(AlarmAudio failed)
    {
        if(_ringingAlarm==null||_alarmClosing||_alarmAudioMode!=failed)return;
        ReleaseAlarmMedia();_alarmAudioMode=AlarmAudio.None;
        if(failed==AlarmAudio.Radio)await PlayAlarmFallbackAsync();
        else if(failed==AlarmAudio.Local)await PlayStandardAlarmAsync();
        else StartSystemAlarmBeep();
    }
    private async Task PlayAlarmFallbackAsync()
    {
        if(_ringingAlarm is not {} alarm||_alarmClosing)return;
        long generation=_alarmGeneration;
        if(alarm.TonePath is string path&&RadioAlarmClock.ValidTone(path))
        {
            try
            {
                if(File.Exists(path))
                {
                    var file=await StorageFile.GetFileFromPathAsync(path);
                    if(_alarmClosing||generation!=_alarmGeneration||_ringingAlarm==null)return;
                    PlayAlarmMedia(MediaSource.CreateFromStorageFile(file),AlarmAudio.Local);return;
                }
            }
            catch(Exception){}
        }
        if(generation==_alarmGeneration)await PlayStandardAlarmAsync();
    }
    private async Task PlayStandardAlarmAsync()
    {
        if(_ringingAlarm==null||_alarmClosing)return;
        long generation=_alarmGeneration;
        var stream=new InMemoryRandomAccessStream();bool transferred=false;
        try
        {
            using(var writer=new DataWriter(stream)){writer.WriteBytes(RadioAlarmClock.StandardTone());await writer.StoreAsync();writer.DetachStream();}
            if(_alarmClosing||generation!=_alarmGeneration||_ringingAlarm==null)return;
            stream.Seek(0);var source=MediaSource.CreateFromStream(stream,"audio/wav");
            transferred=true;PlayAlarmMedia(source,AlarmAudio.Signal,stream);
        }
        catch(Exception){if(generation==_alarmGeneration)StartSystemAlarmBeep();}
        finally{if(!transferred)stream.Dispose();}
    }
    [DllImport("user32.dll")]private static extern bool MessageBeep(uint type);
    private void StartSystemAlarmBeep()
    {
        if(_ringingAlarm==null||_alarmClosing)return;
        ReleaseAlarmMedia();SetAlarmAudioMode(AlarmAudio.SystemBeep);
        try{if(!MessageBeep(uint.MaxValue))AlarmRingingText.Text+=" · "+_resources.GetString("AlarmError");_alarmBeepTimer.Start();}
        catch(Exception){AlarmRingingText.Text+=" · "+_resources.GetString("AlarmError");}
    }
    private void ReleaseAlarmMedia()
    {
        _alarmAudioTimeout.Stop();_alarmBeepTimer.Stop();
        var player=_alarmMedia;var source=_alarmMediaSource;var stream=_alarmToneStream;
        _alarmMedia=null;_alarmMediaSource=null;_alarmToneStream=null;
        if(player!=null){try{player.Pause();player.Source=null;}catch(Exception){}try{player.Dispose();}catch(Exception){}}
        if(source!=null)try{source.Dispose();}catch(Exception){}
        if(stream!=null)try{stream.Dispose();}catch(Exception){}
    }
    private void AlarmStop_Click(object sender,RoutedEventArgs e)=>StopAlarm();
    private void StopAlarm()
    {
        ++_alarmGeneration;_ringingAlarm=null;_ringingCount=0;_alarmAudioMode=AlarmAudio.None;ReleaseAlarmMedia();
        if(!_alarmClosing&&AlarmRingingBanner!=null){AlarmRingingBanner.Visibility=Visibility.Collapsed;AlarmRingingText.Text="";}
    }
}
