using GLauncher.Core;
using GLauncher.Core.Launch;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
    private readonly IReadOnlyDictionary<string, Lazy<Page>> _pages;
    private readonly List<string> _errors = [];
    private readonly DispatcherQueueTimer _informationTimer;

    /// <param name="pages">The pages by the tag of their navigation item. Each is created when it is first shown.</param>
    public MainWindow(IReadOnlyDictionary<string, Lazy<Page>> pages, UserInterface ui, LaunchService launch)
    {
        _pages = pages;
        InitializeComponent();
        ui.Attach(this, AppTitleBar, 1000, 720);
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = UserInterface.Scale(720);
            presenter.PreferredMinimumHeight = UserInterface.Scale(480);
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
        Show("Home");
    }

    public void BringToFront()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        Activate();
        PInvoke.SetForegroundWindow(new HWND(WinRT.Interop.WindowNative.GetWindowHandle(this)));
    }

    /// <summary>Shows a page by its tag. The navigation keeps its selection for pages without an item.</summary>
    public void Show(string tag)
    {
        var page = _pages[tag].Value;
        if (ReferenceEquals(PageHost.Content, page)) return;
        PageHost.Content = page;
        (page as IRefreshable)?.Refresh();
        if (Navigation.MenuItems.Concat(Navigation.FooterMenuItems).Cast<NavigationViewItem>()
                .FirstOrDefault(i => (string)i.Tag == tag) is { } item) Navigation.SelectedItem = item;
    }

    private void Show(SessionMessage message)
    {
        (PageHost.Content as IRefreshable)?.Refresh(); // The message can be about a new picture.
        if (message.Kind == SessionMessageKind.Error)
        {
            Log.Write($"辅助进程报告：{message.Text}");
            // Errors stay, together, until the user closes the bar.
            if (!_errors.Contains(message.Text)) _errors.Add(message.Text);
            ErrorBar.Message = string.Join('\n', _errors);
            ErrorBar.IsOpen = true;
            return;
        }
        InformationBar.Message = message.Text;
        InformationBar.IsOpen = true;
        _informationTimer.Start();
    }

    private void ErrorBar_Closed(InfoBar sender, InfoBarClosedEventArgs args) => _errors.Clear();

    private void Navigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args) =>
        Show((string)((NavigationViewItem)args.SelectedItem).Tag);

    /// <summary>Returns from the gallery, which leaves the home page selected.</summary>
    private void Navigation_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args) =>
        Show((string)args.InvokedItemContainer.Tag);
}
