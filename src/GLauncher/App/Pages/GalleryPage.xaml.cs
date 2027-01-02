/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.VisualBasic.FileIO;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace GLauncher.App.Pages;

/// <summary>A group of the overview. The items view needs a list, not a list property.</summary>
public sealed partial class GalleryGroup(string date, IEnumerable<GalleryItem> items) : List<GalleryItem>(items)
{
    public string Date => date;
}

public sealed partial class GalleryPage : Page, IRefreshable
{
    private readonly ScreenshotLibrary _library;
    private readonly UserInterface _ui;
    private readonly Action _leave;
    private IReadOnlyList<GalleryItem> _items = [];
    private GalleryItem? _requested;
    private bool _leaveFromDetails;
    private int _loads;

    /// <param name="leave">Returns to the page that opened the gallery.</param>
    public GalleryPage(ScreenshotLibrary library, UserInterface ui, Action leave)
    {
        _library = library;
        _ui = ui;
        _leave = leave;
        InitializeComponent();
    }

    private GalleryItem? Selected => Viewer.SelectedItem as GalleryItem;
    private bool ShowsDetails => Details.Visibility == Visibility.Visible;

    /// <summary>Selects what the page shows next: one picture, or all without an argument.</summary>
    public void Prepare(GalleryItem? item)
    {
        _requested = item;
        _leaveFromDetails = item != null;
        ShowItems(item != null);
    }

    public void Refresh() => _ = LoadAsync();

    private Task LoadAsync() => _ui.TryAsync("无法读取截图", async () =>
    {
        var load = ++_loads;
        var items = await _library.LoadAsync();
        if (load != _loads) return; // A newer load has started.
        if (!items.SequenceEqual(_items)) Replace(items);
        if (_requested != null && _items.Contains(_requested)) Viewer.SelectedItem = _requested;
        _requested = null;
        ShowItems(ShowsDetails && _items.Count != 0);
    });

    private void Replace(IReadOnlyList<GalleryItem> items)
    {
        var index = Math.Max(Viewer.SelectedIndex, 0);
        var selected = Selected;
        _items = items;
        Grouped.Source = items.GroupBy(i => i.Time.ToString("yyyy年M月d日", CultureInfo.InvariantCulture))
            .Select(g => new GalleryGroup(g.Key, g)).ToList();
        Viewer.ItemsSource = items;
        // After a deletion continue with the picture that took its place.
        if (ShowsDetails && items.Count != 0)
            Viewer.SelectedItem = items.Contains(selected!) ? selected : items[Math.Min(index, items.Count - 1)];
    }

    private void ShowItems(bool details)
    {
        Details.Visibility = details ? Visibility.Visible : Visibility.Collapsed;
        Overview.Visibility = details ? Visibility.Collapsed : Visibility.Visible;
        EmptyText.Visibility = !details && _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Overview_ItemClick(object sender, ItemClickEventArgs e)
    {
        ShowItems(true);
        Viewer.SelectedItem = e.ClickedItem;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (!ShowsDetails || _leaveFromDetails)
        {
            _leave();
            return;
        }
        ShowItems(false);
        if (Selected is { } item) Thumbnails.ScrollIntoView(item);
    }

    private void Viewer_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        DetailsName.Text = Selected == null ? "" : $"{Selected.Name}（{Selected.Source}）";

    private async void Copy_Click(object sender, RoutedEventArgs e) => await PutOnClipboardAsync(DataPackageOperation.Copy);

    private async void Cut_Click(object sender, RoutedEventArgs e) => await PutOnClipboardAsync(DataPackageOperation.Move);

    private async Task PutOnClipboardAsync(DataPackageOperation operation)
    {
        if (Selected is not { } item) return;
        await _ui.TryAsync("无法使用剪贴板", async () =>
        {
            var package = new DataPackage { RequestedOperation = operation };
            package.SetStorageItems(new IStorageItem[] { await StorageFile.GetFileFromPathAsync(item.Path) });
            Clipboard.SetContent(package);
            Clipboard.Flush();
        });
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        if (!await _ui.ConfirmAsync("删除截图", $"将 {item.Name} 移到回收站？", "删除")) return;
        await _ui.TryAsync("无法删除截图", () => Task.Run(() =>
            FileSystem.DeleteFile(item.Path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin)));
        await LoadAsync();
    }

    private void Show_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        _ui.Try("无法打开文件夹", () => Process.Start("explorer.exe", $"/select,\"{item.Path}\"").Dispose());
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        await _ui.TryAsync("无法打开截图", async () =>
        {
            var options = new Windows.System.LauncherOptions { DisplayApplicationPicker = true };
            WinRT.Interop.InitializeWithWindow.Initialize(options, _ui.WindowHandle);
            await Windows.System.Launcher.LaunchFileAsync(await StorageFile.GetFileFromPathAsync(item.Path), options);
        });
    }
}
