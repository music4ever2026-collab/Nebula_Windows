using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Text.Json;

namespace Nebula.Windows;

public sealed partial class MainWindow
{
    private List<string> _guideOrder = [];
    private string OrderPath => Path.Combine(Path.GetDirectoryName(_liveCache)!, "guide-order.json");

    private async void GuideChoose_Click(object sender, RoutedEventArgs e)
    {
        if (_guide == null) return;
        EnsureGuidePreferences();
        if(!_guideOrderCanSave){GuideStatus.Text=_resources.GetString("LiveLoadError");return;}
        var names = _guide.Names;
        var catalogue = names.Keys.OrderBy(id => names[id]).ToList();
        var chosen = GuideOrder.Restore(_guideOrder, catalogue);
        var filter = new TextBox { PlaceholderText = _resources.GetString("GuideFind") };
        var results = new ListView { Height = 145, IsItemClickEnabled = true, SelectionMode = ListViewSelectionMode.None };
        var ordered = new ListView { Height = 145 };
        var count = new TextBlock();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var panel = new StackPanel { Spacing = 6 };
        foreach (var control in new UIElement[] { filter, results, actions, count, ordered, controls })
            panel.Children.Add(control);
        var dialog = new ContentDialog
        {
            XamlRoot=RootLayout.XamlRoot,FlowDirection=RootLayout.FlowDirection, Title = _resources.GetString("GuideOrderTitle"),
            Content = new ScrollViewer { Content = panel, MaxHeight=Math.Min(475,TabletLayoutPolicy.DialogHeight(RootLayout.ActualHeight)) },
            PrimaryButtonText = _resources.GetString("GuideSave"),
            CloseButtonText = _resources.GetString("RadioDialogCancel")
        };
        var visible = new List<string>();
        void Search()
        {
            var selected = chosen.ToHashSet(StringComparer.OrdinalIgnoreCase);
            visible = catalogue.Where(id => !selected.Contains(id) &&
                names[id].Contains(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            results.ItemsSource = visible.Select(id => new ChannelOption(id, names[id])).ToList();
        }
        void Refresh(int index)
        {
            Search();
            ordered.ItemsSource = chosen.Select(id => names[id]).ToList();
            count.Text = $"{chosen.Count} / {catalogue.Count}";
            dialog.IsPrimaryButtonEnabled = chosen.Count > 0;
            if (index < 0 || index >= chosen.Count) return;
            ordered.SelectedIndex = index;
            ordered.ScrollIntoView(ordered.SelectedItem);
        }
        void ActionButton(StackPanel target, string key, Action run)
        {
            var button = new Button { Content = _resources.GetString(key) };
            button.Click += (_, _) => run();
            target.Children.Add(button);
        }
        ActionButton(actions, "GuideAll", () => { chosen = [.. catalogue]; Refresh(0); });
        ActionButton(actions, "GuideClear", () => { chosen.Clear(); Refresh(-1); });
        ActionButton(controls, "GuideUp", () => Refresh(GuideOrder.Move(chosen, ordered.SelectedIndex, -1)));
        ActionButton(controls, "GuideDown", () => Refresh(GuideOrder.Move(chosen, ordered.SelectedIndex, 1)));
        ActionButton(controls, "GuideRemove", () =>
        {
            int index = ordered.SelectedIndex;
            if (index < 0) return;
            chosen.RemoveAt(index);
            Refresh(Math.Min(index, chosen.Count - 1));
        });
        filter.TextChanged += (_, _) => Search();
        results.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is not ChannelOption option || chosen.Contains(option.Id)) return;
            chosen.Add(option.Id);
            Refresh(chosen.Count - 1);
        };
        Refresh(0);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || chosen.Count == 0) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OrderPath)!);
            await File.WriteAllTextAsync(OrderPath + ".tmp", JsonSerializer.Serialize(chosen));
            File.Move(OrderPath + ".tmp", OrderPath, true);
            _guideOrder = chosen;
            _guideOffset = 0;
            GuideSearch.Text = "";
            RenderGuide();
        }
        catch (Exception) { GuideStatus.Text = _resources.GetString("LiveLoadError"); }
    }

    private sealed record ChannelOption(string Id, string Name)
    {
        public override string ToString() => Name;
    }
}
