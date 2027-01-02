using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GLauncher.App.Pages;

public sealed partial class HomePage : Page, IRefreshable
{
    private readonly Action<string> _show;
    private readonly Action<GalleryItem?> _openGallery;

    /// <param name="show">Shows another page by its tag.</param>
    /// <param name="openGallery">Opens the gallery with one picture, or with all.</param>
    public HomePage(HomeViewModel viewModel, Action<string> show, Action<GalleryItem?> openGallery)
    {
        ViewModel = viewModel;
        _show = show;
        _openGallery = openGallery;
        InitializeComponent();
    }

    public HomeViewModel ViewModel { get; }

    public void Refresh() => ViewModel.Refresh();

    public static Visibility VisibleIfAny(string text) => text.Length != 0 ? Visibility.Visible : Visibility.Collapsed;

    private void Plugin_Click(object sender, RoutedEventArgs e) => _show("Plugin");

    private void Tools_Click(object sender, RoutedEventArgs e) => _show("Tools");

    private void Gallery_Click(object sender, RoutedEventArgs e) => _openGallery(null);

    private void Recent_Click(object sender, RoutedEventArgs e) => _openGallery((GalleryItem)((Button)sender).Tag);
}
