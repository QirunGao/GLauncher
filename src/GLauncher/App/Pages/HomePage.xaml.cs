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
}
