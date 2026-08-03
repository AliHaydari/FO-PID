using FuPid.App.Services;
using FuPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FuPid.App.Views;

public sealed partial class RangeScanPage : Page
{
    public RangeScanViewModel ViewModel { get; } = App.GetService<RangeScanViewModel>();

    public RangeScanPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) =>
        App.GetService<IDialogService>().SetXamlRoot(XamlRoot);

    private void ResultTile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: RangeScanResultViewModel result })
            ViewModel.OpenPortCheckCommand.Execute(result);
    }
}
