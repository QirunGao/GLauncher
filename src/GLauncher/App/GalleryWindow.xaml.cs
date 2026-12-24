/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.VisualBasic.FileIO;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Win32;

namespace GLauncher.App;

public sealed record GalleryFolder(string Name, string Path);

/// <summary>A group of the overview. The items view needs a list, not a list property.</summary>
public sealed partial class GalleryGroup(string date, IEnumerable<GalleryItem> items) : List<GalleryItem>(items)
{
    public string Date => date;
}

public sealed record GalleryItem(string Path, DateTime Time, string Source)
{
    public string Name => System.IO.Path.GetFileName(Path);
    public string Description => $"{Name}\n{Source} · {Time:yyyy-MM-dd HH:mm:ss}";
    public BitmapImage Thumbnail => new(new Uri(Path)) { DecodePixelWidth = 480 };
    public BitmapImage Image => new(new Uri(Path));
}

public sealed partial class GalleryWindow : Window
{
    private readonly IReadOnlyList<GalleryFolder> _folders;
    private readonly UserInterface _ui = new();
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly DispatcherQueueTimer _refreshTimer;
    private IReadOnlyList<GalleryItem> _items = [];
    private int _loads;

    public GalleryWindow(IReadOnlyList<GalleryFolder> folders)
    {
        _folders = folders.DistinctBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList();
        InitializeComponent();
        _ui.Attach(this);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(GalleryTitleBar);
        AppWindow.TitleBar.PreferredTheme = Microsoft.UI.Windowing.TitleBarTheme.UseDefaultAppMode;
        var scale = PInvoke.GetDpiForSystem() / 96.0;
        AppWindow.Resize(new SizeInt32((int)(1100 * scale), (int)(760 * scale)));

        _refreshTimer = DispatcherQueue.CreateTimer();
        _refreshTimer.Interval = TimeSpan.FromMilliseconds(500);
        _refreshTimer.IsRepeating = false;
        _refreshTimer.Tick += async (_, _) => await LoadAsync();
        Closed += (_, _) =>
        {
            _refreshTimer.Stop();
            _watchers.ForEach(w => w.Dispose());
        };
        Root.Loaded += async (_, _) =>
        {
            _ui.Try("无法监视截图文件夹", Watch);
            await LoadAsync();
        };
    }

    private GalleryItem? Selected => Viewer.SelectedItem as GalleryItem;

    private void Watch()
    {
        foreach (var folder in _folders.Where(f => Directory.Exists(f.Path)))
        {
            var watcher = new FileSystemWatcher(folder.Path, "*.png");
            watcher.Created += (_, _) => _ui.Post(_refreshTimer.Start);
            watcher.Deleted += (_, _) => _ui.Post(_refreshTimer.Start);
            watcher.Renamed += (_, _) => _ui.Post(_refreshTimer.Start);
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }
    }

    private Task LoadAsync() => _ui.TryAsync("无法读取截图", async () =>
    {
        var load = ++_loads;
        var items = await Task.Run(() => _folders.Where(f => Directory.Exists(f.Path))
            .SelectMany(f => new DirectoryInfo(f.Path).EnumerateFiles("*.png")
                .Select(i => new GalleryItem(i.FullName, i.CreationTime, f.Name)))
            .OrderByDescending(i => i.Time).ToList());
        if (load != _loads || items.SequenceEqual(_items)) // A newer load has started, or nothing changed.
        {
            if (load == _loads) ShowItems();
            return;
        }

        var index = Math.Max(Viewer.SelectedIndex, 0);
        var selected = Selected;
        _items = items;
        Grouped.Source = items.GroupBy(i => i.Time.ToString("yyyy年M月d日"))
            .Select(g => new GalleryGroup(g.Key, g)).ToList();
        Viewer.ItemsSource = items;
        if (Details.Visibility == Visibility.Visible)
        {
            // After a deletion continue with the picture that took its place.
            if (items.Count == 0) Details.Visibility = Visibility.Collapsed;
            else Viewer.SelectedItem = items.Contains(selected!) ? selected : items[Math.Min(index, items.Count - 1)];
        }
        ShowItems();
    });

    private void ShowItems()
    {
        var details = Details.Visibility == Visibility.Visible;
        Overview.Visibility = details || _items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        EmptyText.Visibility = !details && _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Overview_ItemClick(object sender, ItemClickEventArgs e)
    {
        Details.Visibility = Visibility.Visible;
        Viewer.SelectedItem = e.ClickedItem;
        ShowItems();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        Details.Visibility = Visibility.Collapsed;
        ShowItems();
        if (Selected is { } item) Overview.ScrollIntoView(item);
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
            package.SetStorageItems([await StorageFile.GetFileFromPathAsync(item.Path)]);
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
            WinRT.Interop.InitializeWithWindow.Initialize(options, WinRT.Interop.WindowNative.GetWindowHandle(this));
            await Windows.System.Launcher.LaunchFileAsync(await StorageFile.GetFileFromPathAsync(item.Path), options);
        });
    }
}
