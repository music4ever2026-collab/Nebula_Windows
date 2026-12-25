using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Text.Json;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private SleepClock _sleep = new();
    private readonly DispatcherTimer _sleepTicker = new() { Interval = TimeSpan.FromSeconds(1) };
    private string SleepPath => Path.Combine(Path.GetDirectoryName(_liveCache)!, "sleep.json");

    private void InitializeSleep()
    {
        try
        {
            if (File.Exists(SleepPath))
                _sleep = JsonSerializer.Deserialize<SleepClock>(File.ReadAllText(SleepPath)) ?? new();
        }
        catch (Exception) { _sleep = new(); }
        if (_sleep.Remaining(DateTimeOffset.UtcNow) <= TimeSpan.Zero) _sleep = _sleep.Cancel();
        SleepClose.IsChecked = _sleep.CloseApp;
        foreach (var minutes in new[] { 15, 30, 45, 60, 90 })
        {
            var preset = new Button { Content = minutes.ToString(), MinWidth = 36, Padding = new Thickness(6) };
            preset.Click += (_, _) =>
            {
                SleepHours.Value = minutes / 60;
                SleepMinutes.Value = minutes % 60;
            };
            SleepPresets.Children.Add(preset);
        }
        SleepHours.ValueChanged += (_, _) => RenderSleep();
        SleepMinutes.ValueChanged += (_, _) => RenderSleep();
        _sleepTicker.Tick += (_, _) =>
        {
            if (_sleep.Running && _sleep.Remaining(DateTimeOffset.UtcNow) == TimeSpan.Zero)
            {
                var exit = _sleep.CloseApp;
                SaveSleep(_sleep.Cancel());
                StopAlarm();
                StopRadio();
                StopMusic();
                StopLive();
                StopDivx();
                if (_web != null) CloseWeb();
                if (exit) Close();
            }
            else RenderSleep();
        };
        Closed += (_, _) => _sleepTicker.Stop();
        RenderSleep();
    }

    private void RenderSleep()
    {
        var remaining = _sleep.Active ? _sleep.Remaining(DateTimeOffset.UtcNow)
            : TimeSpan.FromMinutes(SleepHours.Value * 60 + SleepMinutes.Value);
        var label = remaining.ToString(@"hh\:mm\:ss");
        SleepButton.Content = _sleep.Active ? "☾ " + label : _resources.GetString("SleepName");
        SleepDisplay.Text = label;
        SleepOptions.Visibility = _sleep.Active ? Visibility.Collapsed : Visibility.Visible;
        SleepToggle.Content = _resources.GetString(_sleep.Running ? "RadioPauseButton" :
            _sleep.Active ? "RadioResumeButton" : "SleepStart");
        SleepToggle.IsEnabled = remaining > TimeSpan.Zero;
        SleepCancel.IsEnabled = _sleep.Active;
        if (_sleep.Running && !_sleepTicker.IsEnabled) _sleepTicker.Start();
        else if (!_sleep.Running) _sleepTicker.Stop();
    }

    private void SaveSleep(SleepClock next)
    {
        _sleep = next;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SleepPath)!);
            File.WriteAllText(SleepPath + ".tmp", JsonSerializer.Serialize(next));
            File.Move(SleepPath + ".tmp", SleepPath, true);
            SleepError.Text = "";
        }
        catch (Exception) { SleepError.Text = _resources.GetString("LiveLoadError"); }
        RenderSleep();
    }

    private void SleepToggle_Click(object sender, RoutedEventArgs e)
    {
        var now = DateTimeOffset.UtcNow;
        if (_sleep.Running && _sleep.Remaining(now) == TimeSpan.Zero) return;
        SaveSleep(_sleep.Running ? _sleep.Pause(now) : _sleep.Active ? _sleep.Resume(now) :
            _sleep.Start(now, TimeSpan.FromMinutes(SleepHours.Value * 60 + SleepMinutes.Value)));
    }

    private void SleepCancel_Click(object sender, RoutedEventArgs e) => SaveSleep(_sleep.Cancel());
    private void SleepClose_Click(object sender, RoutedEventArgs e) =>
        SaveSleep(_sleep with { CloseApp = SleepClose.IsChecked == true });
}
