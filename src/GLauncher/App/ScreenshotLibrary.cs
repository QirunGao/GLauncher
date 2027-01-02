using GLauncher.Core;
using GLauncher.Core.Game;
using GLauncher.Core.Settings;
using Microsoft.UI.Xaml.Media.Imaging;

namespace GLauncher.App;

public sealed record GalleryItem(string Path, DateTime Time, string Source)
{
    public string Name => System.IO.Path.GetFileName(Path);
    public string Description => $"{Name}\n{Source} · {Time:yyyy-MM-dd HH:mm:ss}";
    public BitmapImage Image => new(new Uri(Path));

    public BitmapImage Thumbnail =>
        new(new Uri(Path)) { DecodePixelType = DecodePixelType.Logical, DecodePixelWidth = 240 };
}

/// <summary>The pictures taken by the launcher and with the camera of the game.</summary>
public sealed class ScreenshotLibrary(SettingsStore settings)
{
    /// <summary>Reads the folders again. The newest picture comes first.</summary>
    public Task<IReadOnlyList<GalleryItem>> LoadAsync()
    {
        var current = settings.Current;
        return Task.Run<IReadOnlyList<GalleryItem>>(() => Folders(current)
            .DistinctBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
            .Where(f => Directory.Exists(f.Path))
            .SelectMany(f => new DirectoryInfo(f.Path).EnumerateFiles("*.png")
                .Select(i => new GalleryItem(i.FullName, i.CreationTime, f.Name)))
            .OrderByDescending(i => i.Time).ToList());
    }

    private static IEnumerable<(string Name, string Path)> Folders(AppSettings settings)
    {
        yield return ("启动器截图", settings.Screenshot.Folder);
        string folder;
        try
        {
            folder = GameInstallation.Open(settings.GameExe).ScreenshotFolder;
        }
        catch (LauncherException)
        {
            yield break; // The home page reports that the game is missing.
        }
        yield return ("游戏内拍照", folder);
    }
}
