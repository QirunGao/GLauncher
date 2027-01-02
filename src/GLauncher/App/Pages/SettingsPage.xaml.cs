using Microsoft.UI.Xaml.Controls;

namespace GLauncher.App.Pages;

public sealed partial class SettingsPage : Page, IRefreshable
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public SettingsViewModel ViewModel { get; }

    public void Refresh() => ViewModel.Refresh();
}
