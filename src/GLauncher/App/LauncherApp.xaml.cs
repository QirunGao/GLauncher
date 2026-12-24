using GLauncher.App.Pages;
using GLauncher.Core;
using GLauncher.Core.Accounts;
using GLauncher.Core.Game;
using GLauncher.Core.Launch;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace GLauncher.App;

public sealed partial class LauncherApp : Application
{
    private readonly AppPaths _paths;
    private readonly AppInstance _instance;
    private MainWindow? _window;

    public LauncherApp(AppPaths paths, AppInstance instance)
    {
        _paths = paths;
        _instance = instance;
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            Program.ReportFatal(e.Exception);
            Environment.Exit(1);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            _window = CreateServices().GetRequiredService<MainWindow>();
            _instance.Activated += (_, _) => _window.DispatcherQueue.TryEnqueue(_window.BringToFront);
            _window.Activate();
        }
        catch (Exception e)
        {
            Program.ReportFatal(e);
            Environment.Exit(1);
        }
    }

    private ServiceProvider CreateServices() => new ServiceCollection()
        .AddSingleton(_paths)
        .AddSingleton<SettingsStore>()
        .AddSingleton(new PluginConfig(_paths.PluginConfigFile, AppPaths.PluginSchema))
        .AddSingleton<IAccountRegistry, AccountRegistry>()
        .AddSingleton(s => new AccountStore(_paths, s.GetRequiredService<IAccountRegistry>(), GameInstallation.IsRunning))
        .AddSingleton(s => new LaunchService(_paths, s.GetRequiredService<SettingsStore>(),
            s.GetRequiredService<PluginConfig>()))
        .AddSingleton<UserInterface>()
        .AddSingleton<MainWindow>()
        .AddSingleton<HomeViewModel>().AddSingleton<HomePage>()
        .AddSingleton<PluginViewModel>().AddSingleton<PluginPage>()
        .AddSingleton<ToolsViewModel>().AddSingleton<ToolsPage>()
        .AddSingleton<SettingsViewModel>().AddSingleton<SettingsPage>()
        .BuildServiceProvider();
}
