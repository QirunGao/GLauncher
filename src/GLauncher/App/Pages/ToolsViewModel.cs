using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GLauncher.Core;
using GLauncher.Core.Game;
using GLauncher.Core.Settings;

namespace GLauncher.App.Pages;

public sealed partial class FpsPresetItem(int index, ToolsViewModel owner) : ObservableObject
{
    private FpsPreset Preset => owner.QuickFps.Presets[index];

    public string Name => $"预设 {index + 1}";

    public double Fps
    {
        get => Preset.Fps;
        set => owner.ChangeNumber(value, fps => Save(Preset with { Fps = fps }));
    }

    public object Key
    {
        get => new Hotkey(Preset.Key);
        set => ToolsViewModel.IfChanged(value, Key, key => Save(Preset with { Key = key.Key }));
    }

    public void Notify() => OnPropertyChanged("");

    private void Save(FpsPreset preset) => owner.ChangeQuickFps(q =>
        q with { Presets = q.Presets.Select((p, i) => i == index ? preset : p).ToList() });
}

public sealed partial class ToolsViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly UserInterface _ui;
    private GalleryWindow? _gallery;

    public ToolsViewModel(SettingsStore settings, UserInterface ui)
    {
        _settings = settings;
        _ui = ui;
        Presets = Enumerable.Range(0, QuickFpsSettings.PresetCount).Select(i => new FpsPresetItem(i, this)).ToList();
    }

    internal QuickFpsSettings QuickFps => _settings.Current.QuickFps;
    private ScreenshotSettings Screenshot => _settings.Current.Screenshot;

    public IReadOnlyList<FpsPresetItem> Presets { get; }

    public bool OverlayEnabled
    {
        get => _settings.Current.FpsOverlayEnabled;
        set => Change(s => s with { FpsOverlayEnabled = value });
    }

    public bool QuickFpsEnabled
    {
        get => QuickFps.Enabled;
        set => ChangeQuickFps(q => q with { Enabled = value });
    }

    public bool PresetsEnabled
    {
        get => QuickFps.PresetsEnabled;
        set => ChangeQuickFps(q => q with { PresetsEnabled = value });
    }

    public bool AdjustEnabled
    {
        get => QuickFps.AdjustEnabled;
        set => ChangeQuickFps(q => q with { AdjustEnabled = value });
    }

    public double AdjustStep
    {
        get => QuickFps.AdjustStep;
        set => ChangeNumber(value, step => ChangeQuickFps(q => q with { AdjustStep = step }));
    }

    public object IncreaseKey
    {
        get => new Hotkey(QuickFps.IncreaseKey);
        set => IfChanged(value, IncreaseKey, key => ChangeQuickFps(q => q with { IncreaseKey = key.Key }));
    }

    public object DecreaseKey
    {
        get => new Hotkey(QuickFps.DecreaseKey);
        set => IfChanged(value, DecreaseKey, key => ChangeQuickFps(q => q with { DecreaseKey = key.Key }));
    }

    public bool ScreenshotEnabled
    {
        get => Screenshot.Enabled;
        set => Change(s => s with { Screenshot = s.Screenshot with { Enabled = value } });
    }

    public object ScreenshotKey
    {
        get => Screenshot.Hotkey;
        set => IfChanged(value, ScreenshotKey,
            key => Change(s => s with { Screenshot = s.Screenshot with { Hotkey = key } }));
    }

    public string ScreenshotFolder => Screenshot.Folder;

    /// <summary>Bindings write a refreshed key back, because each read boxes a new object. Saving that again would
    /// refresh the page again, without end.</summary>
    internal static void IfChanged(object value, object current, Action<Hotkey> change)
    {
        if (!value.Equals(current)) change((Hotkey)value);
    }

    internal void ChangeQuickFps(Func<QuickFpsSettings, QuickFpsSettings> change) =>
        Change(s => s with { QuickFps = change(s.QuickFps) });

    /// <summary>Passes on a whole number. The settings check its range.</summary>
    internal void ChangeNumber(double value, Action<int> change)
    {
        if (double.IsInteger(value))
        {
            change((int)Math.Clamp(value, int.MinValue, int.MaxValue));
            return;
        }
        // An emptied box has no number; it only shows the stored one again.
        if (!double.IsNaN(value)) _ui.Try("无法保存设置", () => throw new LauncherException($"请输入整数，而不是 {value}。"));
        _ui.Post(Refresh);
    }

    private void Change(Func<AppSettings, AppSettings> change) => _ui.Save(_settings, change, Refresh);

    public void Refresh()
    {
        OnPropertyChanged("");
        foreach (var preset in Presets) preset.Notify();
    }

    [RelayCommand]
    private Task ChooseFolderAsync() => _ui.TryAsync("无法更改保存位置", async () =>
    {
        if (await _ui.PickFolderAsync() is { } folder)
            Change(s => s with { Screenshot = s.Screenshot with { Folder = folder } });
    });

    [RelayCommand]
    private void OpenFolder() => _ui.OpenFolder(ScreenshotFolder);

    [RelayCommand]
    private void OpenGallery()
    {
        if (_gallery != null)
        {
            _gallery.Activate();
            return;
        }
        var folders = new List<GalleryFolder> { new("启动器截图", ScreenshotFolder) };
        if (_settings.Current.GameExe is { Length: > 0 } exe)
            _ui.Try("无法读取游戏截图目录",
                () => folders.Add(new GalleryFolder("游戏内拍照", GameInstallation.Open(exe).ScreenshotFolder)));
        _gallery = new GalleryWindow(folders);
        _gallery.Closed += (_, _) => _gallery = null;
        _gallery.Activate();
    }
}
