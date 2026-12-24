using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GLauncher.Core;
using GLauncher.Core.Game;
using GLauncher.Core.Settings;

namespace GLauncher.App.Pages;

public sealed partial class SettingsViewModel(AppPaths paths, SettingsStore settings, UserInterface ui)
    : ObservableObject
{
    public string GameExe => settings.Current.GameExe is { Length: > 0 } exe
        ? exe
        : "未选择。请选择 GenshinImpact.exe。";

    public bool ArgumentsEnabled
    {
        get => settings.Current.LaunchArgumentsEnabled;
        set => Change(s => s with { LaunchArgumentsEnabled = value });
    }

    public string Arguments
    {
        get => settings.Current.LaunchArguments;
        set => Change(s => s with { LaunchArguments = value.Trim() });
    }

    public string DataDir => paths.DataDir;

    public string Version { get; } = $"GLauncher {typeof(SettingsViewModel).Assembly.GetName().Version!.ToString(3)}";

    private void Change(Func<AppSettings, AppSettings> change)
    {
        if (change(settings.Current) != settings.Current) ui.Try("无法保存设置", () => settings.Update(change));
        ui.Post(() => OnPropertyChanged(""));
    }

    [RelayCommand]
    private Task ChooseGameAsync() => ui.TryAsync("无法使用所选文件", async () =>
    {
        if (await ui.PickExeAsync() is not { } path) return;
        var game = GameInstallation.Open(path);
        Change(s => s with { GameExe = game.ExePath });
    });

    [RelayCommand]
    private void OpenDataDir() => ui.OpenFolder(paths.DataDir);
}
