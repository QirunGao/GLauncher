using GLauncher.App.Pages;
using GLauncher.Core;
using GLauncher.Core.Accounts;
using GLauncher.Core.Game;
using GLauncher.Core.Launch;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
            _window = CreateWindow();
            _instance.Activated += (_, _) => _window.DispatcherQueue.TryEnqueue(_window.BringToFront);
            _window.Activate();
        }
        catch (Exception e)
        {
            Program.ReportFatal(e);
            Environment.Exit(1);
        }
    }

    private MainWindow CreateWindow()
    {
        var ui = new UserInterface();
        var settings = new SettingsStore(_paths);
        var plugin = new PluginConfig(_paths.PluginConfigFile, () => PluginFiles.Of(_paths, settings.Current));
        var registry = new AccountRegistry();
        var accounts = new AccountStore(_paths, registry, GameInstallation.IsRunning);
        var launch = new LaunchService(_paths, settings, plugin);
        return new MainWindow(new Dictionary<string, Lazy<Page>>
        {
            ["Home"] = new(() => new HomePage(new HomeViewModel(settings, accounts, registry, launch, ui))),
            ["Plugin"] = new(() => new PluginPage(new PluginViewModel(_paths, plugin, settings, ui))),
            ["Tools"] = new(() => new ToolsPage(new ToolsViewModel(settings, ui))),
            ["Settings"] = new(() => new SettingsPage(new SettingsViewModel(_paths, settings, ui)))
        }, ui, launch);
    }
}
