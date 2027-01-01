using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GLauncher.Core;
using GLauncher.Core.Game;
using GLauncher.Core.Launch;
using GLauncher.Core.Settings;

namespace GLauncher.App.Pages;

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly LaunchService _launch;
    private readonly UserInterface _ui;

    public HomeViewModel(SettingsStore settings, LaunchService launch, UserInterface ui)
    {
        _settings = settings;
        _launch = launch;
        _ui = ui;
        launch.SessionEnded += () => ui.Post(Refresh);
    }

    [ObservableProperty] public partial string GameTitle { get; private set; } = "";
    [ObservableProperty] public partial string GameDetails { get; private set; } = "";
    [ObservableProperty] public partial string LaunchText { get; private set; } = "启动游戏";
    [ObservableProperty] public partial bool IsLaunching { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial bool CanLaunch { get; private set; }

    public bool PluginEnabled
    {
        get => _settings.Current.PluginEnabled;
        set => _ui.Save(_settings, s => s with { PluginEnabled = value }, () => OnPropertyChanged(nameof(PluginEnabled)));
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(PluginEnabled));
        var hasGame = false;
        try
        {
            var game = GameInstallation.Open(_settings.Current.GameExe);
            GameTitle = "原神";
            GameDetails = game.ExePath;
            hasGame = true;
        }
        catch (LauncherException e)
        {
            GameTitle = "游戏不可用";
            GameDetails = e.Message;
        }

        var running = GameInstallation.IsRunning();
        LaunchText = IsLaunching ? "正在启动…" : running ? "游戏运行中" : "启动游戏";
        CanLaunch = hasGame && !running && !IsLaunching;
    }

    [RelayCommand(CanExecute = nameof(CanLaunch))]
    private async Task StartAsync()
    {
        IsLaunching = true;
        Refresh();
        await _ui.TryAsync("游戏没有启动", _launch.StartAsync);
        IsLaunching = false;
        Refresh();
    }
}
