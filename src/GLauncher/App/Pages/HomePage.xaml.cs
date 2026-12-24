using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GLauncher.App.Pages;

public sealed partial class HomePage : Page, IRefreshable
{
    public HomePage(HomeViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public HomeViewModel ViewModel { get; }

    public void Refresh() => ViewModel.Refresh();

    private static AccountItem Item(object sender) => (AccountItem)((FrameworkElement)sender).Tag;

    private async void Switch_Click(object sender, RoutedEventArgs e) => await ViewModel.SwitchAsync(Item(sender));
    private async void Rename_Click(object sender, RoutedEventArgs e) => await ViewModel.RenameAsync(Item(sender));
    private async void Delete_Click(object sender, RoutedEventArgs e) => await ViewModel.DeleteAsync(Item(sender));
}
