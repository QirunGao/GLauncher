using GLauncher.App.Pages;
using GLauncher.Core;
using GLauncher.Core.Launch;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace GLauncher.App;

/// <summary>A page that shows state which other programs can change.</summary>
public interface IRefreshable
{
    void Refresh();
}

public sealed partial class MainWindow : Window
{
    private readonly IServiceProvider _services;
    private readonly DispatcherQueueTimer _informationTimer;

    public MainWindow(IServiceProvider services, UserInterface ui, LaunchService launch)
    {
        _services = services;
        InitializeComponent();
        ui.Attach(this);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;

        var scale = PInvoke.GetDpiForSystem() / 96.0;
        AppWindow.Resize(new SizeInt32((int)(1000 * scale), (int)(720 * scale)));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(720 * scale);
            presenter.PreferredMinimumHeight = (int)(480 * scale);
        }

        _informationTimer = DispatcherQueue.CreateTimer();
        _informationTimer.Interval = TimeSpan.FromSeconds(5);
        _informationTimer.IsRepeating = false;
        _informationTimer.Tick += (_, _) => InformationBar.IsOpen = false;

        launch.MessageReceived += message => ui.Post(() => Show(message));
        Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated)
                (PageHost.Content as IRefreshable)?.Refresh();
        };
        Closed += (_, _) => Application.Current.Exit(); // Also closes the gallery.
        Navigation.SelectedItem = Navigation.MenuItems[0];
    }

    public void BringToFront()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        Activate();
        PInvoke.SetForegroundWindow(new HWND(WinRT.Interop.WindowNative.GetWindowHandle(this)));
    }

    private void Show(SessionMessage message)
    {
        if (message.Kind == SessionMessageKind.Error)
        {
            Log.Write($"辅助进程报告：{message.Text}");
            // Errors stay, together, until the user closes the bar.
            ErrorBar.Message = ErrorBar.IsOpen && !ErrorBar.Message.Split('\n').Contains(message.Text)
                ? $"{ErrorBar.Message}\n{message.Text}"
                : ErrorBar.IsOpen ? ErrorBar.Message : message.Text;
            ErrorBar.IsOpen = true;
            return;
        }
        InformationBar.Message = message.Text;
        InformationBar.IsOpen = true;
        _informationTimer.Start();
    }

    private void ErrorBar_Closed(InfoBar sender, InfoBarClosedEventArgs args) => sender.Message = "";

    private void Navigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        Page page = ((NavigationViewItem)args.SelectedItem).Tag switch
        {
            "Home" => _services.GetRequiredService<HomePage>(),
            "Plugin" => _services.GetRequiredService<PluginPage>(),
            "Tools" => _services.GetRequiredService<ToolsPage>(),
            _ => _services.GetRequiredService<SettingsPage>()
        };
        PageHost.Content = page;
        (page as IRefreshable)?.Refresh();
    }
}
