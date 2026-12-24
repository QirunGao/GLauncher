using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GLauncher.Core;
using GLauncher.Core.Accounts;
using GLauncher.Core.Game;
using GLauncher.Core.Launch;
using GLauncher.Core.Settings;

namespace GLauncher.App.Pages;

public sealed record AccountItem(GameAccount Account, bool IsCurrent)
{
    public string Name => Account.Name;
    public bool CanSwitch => !IsCurrent;

    public string Details => (Account.LastUsed is { } time ? $"上次使用 {time:yyyy-MM-dd HH:mm}" : "从未使用") +
                             (IsCurrent ? " · 当前账号" : "");
}

public sealed partial class HomeViewModel : ObservableObject, IRefreshable
{
    private readonly SettingsStore _settings;
    private readonly AccountStore _accounts;
    private readonly IAccountRegistry _registry;
    private readonly LaunchService _launch;
    private readonly UserInterface _ui;

    public HomeViewModel(SettingsStore settings, AccountStore accounts, IAccountRegistry registry,
        LaunchService launch, UserInterface ui)
    {
        _settings = settings;
        _accounts = accounts;
        _registry = registry;
        _launch = launch;
        _ui = ui;
        launch.SessionEnded += () => ui.Post(Refresh);
    }

    [ObservableProperty] public partial string GameTitle { get; private set; } = "";
    [ObservableProperty] public partial string GameDetails { get; private set; } = "";
    [ObservableProperty] public partial string LaunchText { get; private set; } = "启动游戏";
    [ObservableProperty] public partial bool IsLaunching { get; private set; }
    [ObservableProperty] public partial bool HasGame { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<AccountItem> Accounts { get; private set; } = [];
    [ObservableProperty] public partial string AccountMessage { get; private set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial bool CanLaunch { get; private set; }

    public bool PluginEnabled
    {
        get => _settings.Current.PluginEnabled;
        set
        {
            _ui.Try("无法保存设置", () => _settings.Update(s => s with { PluginEnabled = value }));
            _ui.Post(() => OnPropertyChanged());
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(PluginEnabled));
        try
        {
            var game = GameInstallation.Open(_settings.Current.GameExe);
            GameTitle = "原神";
            GameDetails = game.ExePath;
            HasGame = true;
        }
        catch (LauncherException e)
        {
            GameTitle = "游戏不可用";
            GameDetails = e.Message;
            HasGame = false;
        }

        var running = GameInstallation.IsRunning();
        LaunchText = IsLaunching ? "正在启动…" : running ? "游戏运行中" : "启动游戏";
        CanLaunch = HasGame && !running && !IsLaunching;
        RefreshAccounts();
    }

    private void RefreshAccounts()
    {
        try
        {
            var current = _registry.Read();
            Accounts = _accounts.Load().Select(a => new AccountItem(a, a.Login == current)).ToList();
            AccountMessage = Accounts.Count == 0 ? "还没有保存账号。在游戏内登录后，点击“保存当前账号”。" : "";
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            Accounts = [];
            AccountMessage = UserInterface.Describe(e);
        }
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

    [RelayCommand]
    private async Task SaveAccountAsync()
    {
        if (await _ui.AskAsync("为当前登录的账号命名", $"账号 {DateTime.Now:MMdd_HHmmss}", AccountStore.MaxNameLength)
            is not { } name) return;
        _ui.Try("无法保存账号", () => _accounts.SaveCurrent(name));
        RefreshAccounts();
    }

    public async Task SwitchAsync(AccountItem item)
    {
        var unsaved = false;
        if (!_ui.Try("无法切换账号", () => unsaved = _accounts.HasUnsavedLogin())) return;
        if (unsaved && !await _ui.ConfirmAsync("切换账号",
                "当前登录的账号没有保存，或者保存后登录信息已更新。继续切换会丢失这份登录信息，之后可能需要重新登录。", "仍要切换")) return;
        _ui.Try("无法切换账号", () => _accounts.SwitchTo(item.Account.Id));
        RefreshAccounts();
    }

    public async Task RenameAsync(AccountItem item)
    {
        if (await _ui.AskAsync("重命名账号", item.Name, AccountStore.MaxNameLength) is not { } name) return;
        _ui.Try("无法重命名账号", () => _accounts.Rename(item.Account.Id, name));
        RefreshAccounts();
    }

    public async Task DeleteAsync(AccountItem item)
    {
        if (!await _ui.ConfirmAsync("删除账号", $"确定删除“{item.Name}”保存的登录信息吗？", "删除")) return;
        _ui.Try("无法删除账号", () => _accounts.Delete(item.Account.Id));
        RefreshAccounts();
    }
}
