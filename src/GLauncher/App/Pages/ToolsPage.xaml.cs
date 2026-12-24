using Microsoft.UI.Xaml.Controls;

namespace GLauncher.App.Pages;

public sealed partial class ToolsPage : Page
{
    public ToolsPage(ToolsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public ToolsViewModel ViewModel { get; }
}
