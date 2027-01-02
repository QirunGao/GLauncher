using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GLauncher.App.Pages;

public sealed partial class PluginPage : Page, IRefreshable
{
    public PluginPage(PluginViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(viewModel.Shown)) OptionsView.ChangeView(null, 0, null, true);
        };
    }

    public PluginViewModel ViewModel { get; }

    public void Refresh() => ViewModel.Refresh();

    private void Help_Click(object sender, RoutedEventArgs e)
    {
        var button = (HyperlinkButton)sender;
        var image = new Image { Source = ((PluginOptionItem)button.Tag).HelpImage, MaxWidth = 640 };
        var style = new Style(typeof(FlyoutPresenter));
        style.Setters.Add(new Setter(MaxWidthProperty, 700.0));
        new Flyout { Content = image, FlyoutPresenterStyle = style }.ShowAt(button);
    }
}
