using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GLauncher.Core;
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

    public string DataHint { get; } = $"{paths.DataDir}\n保存设置、插件、插件参数和日志。" +
                                      (paths.IsRemovedWithPackage ? "卸载应用会删除这些内容，需要时请先备份。" : "");

    public string Version { get; } = $"GLauncher {typeof(SettingsViewModel).Assembly.GetName().Version!.ToString(3)}";

    /// <summary>The game can also be chosen on the home page.</summary>
    public void Refresh() => OnPropertyChanged(nameof(GameExe));

    private void Change(Func<AppSettings, AppSettings> change) =>
        ui.Save(settings, change, () => OnPropertyChanged(""));

    [RelayCommand]
    private async Task ChooseGameAsync()
    {
        await ui.ChooseGameAsync(settings);
        Refresh();
    }

    [RelayCommand]
    private void OpenDataDir() => ui.OpenFolder(paths.DataDir);
}
