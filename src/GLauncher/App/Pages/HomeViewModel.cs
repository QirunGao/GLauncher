using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GLauncher.Core;
using GLauncher.Core.Game;
using GLauncher.Core.Launch;
using GLauncher.Core.Settings;

namespace GLauncher.App.Pages;

public sealed partial class HomeViewModel : ObservableObject
{
    private const int RecentCount = 4;

    private readonly SettingsStore _settings;
    private readonly ScreenshotLibrary _library;
    private readonly LaunchService _launch;
    private readonly UserInterface _ui;
    private bool _hasGame;
    private bool _isLaunching;
    private int _loads;

    public HomeViewModel(SettingsStore settings, PluginViewModel plugin, ScreenshotLibrary library,
        LaunchService launch, UserInterface ui)
    {
        _settings = settings;
        _library = library;
        _launch = launch;
        _ui = ui;
        Plugin = plugin;
        launch.SessionEnded += () => ui.Post(Refresh);
    }

    public PluginViewModel Plugin { get; }

    [ObservableProperty] public partial string Status { get; private set; } = "";
    [ObservableProperty] public partial string ActionText { get; private set; } = "";
    [ObservableProperty] public partial string Tools { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<GalleryItem> Recent { get; private set; } = [];

    /// <summary>Shown instead of the pictures, otherwise empty.</summary>
    [ObservableProperty] public partial string RecentText { get; private set; } = "";

    /// <summary>Whether the button can start the game or, without one, choose it.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ActCommand))]
    public partial bool CanAct { get; private set; }

    public void Refresh()
    {
        Plugin.Refresh();
        var error = "";
        try
        {
            GameInstallation.Open(_settings.Current.GameExe);
        }
        catch (LauncherException e)
        {
            error = e.Message;
        }
        _hasGame = error.Length == 0;
        var running = GameInstallation.IsRunning();
        (Status, ActionText) = (_isLaunching, running, _hasGame) switch
        {
            (true, _, _) => ("正在启动…", "启动游戏"),
            (_, true, _) => ("游戏运行中", "启动游戏"),
            (_, _, true) => ("准备就绪", "启动游戏"),
            _ => (error, "选择游戏")
        };
        CanAct = !_isLaunching && !running;
        Tools = DescribeTools();
        _ = LoadRecentAsync();
    }

    private string DescribeTools()
    {
        var current = _settings.Current;
        var tools = new List<string>();
        if (current.FpsOverlayEnabled) tools.Add("FPS 覆盖层");
        if (current.QuickFps.Enabled) tools.Add("快捷调帧");
        if (current.Screenshot.Enabled) tools.Add($"截图 {current.Screenshot.Hotkey}");
        return tools.Count != 0 ? string.Join("、", tools) : "没有开启";
    }

    private async Task LoadRecentAsync()
    {
        var load = ++_loads;
        IReadOnlyList<GalleryItem> recent = [];
        var text = "还没有截图";
        try
        {
            recent = (await _library.LoadAsync()).Take(RecentCount).ToList();
        }
        catch (Exception e)
        {
            // Without a dialog, because this runs each time the window is activated.
            Log.Write($"无法读取截图：{e}");
            text = $"无法读取截图：{UserInterface.Describe(e)}";
        }
        if (load != _loads) return; // A newer load has started.
        if (!recent.SequenceEqual(Recent)) Recent = recent;
        RecentText = recent.Count == 0 ? text : "";
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task ActAsync()
    {
        if (_hasGame)
        {
            _isLaunching = true;
            Refresh();
            await _ui.TryAsync("游戏没有启动", _launch.StartAsync);
            _isLaunching = false;
        }
        else
        {
            await _ui.ChooseGameAsync(_settings);
        }
        Refresh();
    }
}
