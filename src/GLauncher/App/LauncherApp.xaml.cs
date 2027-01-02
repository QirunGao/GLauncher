using GLauncher.App.Pages;
using GLauncher.Core;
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
        var launch = new LaunchService(_paths, settings, plugin);
        var library = new ScreenshotLibrary(settings);
        var options = new PluginViewModel(_paths, plugin, settings, ui);
        var gallery = new Lazy<GalleryPage>(() => new GalleryPage(library, ui, () => Show("Home")));
        return new MainWindow(new Dictionary<string, Lazy<Page>>
        {
            ["Home"] = new(() => new HomePage(new HomeViewModel(settings, options, library, launch, ui), Show, item =>
            {
                gallery.Value.Prepare(item);
                Show("Gallery");
            })),
            ["Gallery"] = new(() => gallery.Value),
            ["Plugin"] = new(() => new PluginPage(options)),
            ["Tools"] = new(() => new ToolsPage(new ToolsViewModel(settings, ui))),
            ["Settings"] = new(() => new SettingsPage(new SettingsViewModel(_paths, settings, ui)))
        }, ui, launch);

        // Called only after clicks, when the window exists.
        void Show(string page) => _window!.Show(page);
    }
}
