using FoPid.App.Services;
using FoPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace FoPid.App.Views;

public sealed partial class RangeScanPage : Page
{
    public RangeScanViewModel ViewModel { get; } = App.GetService<RangeScanViewModel>();

    public RangeScanPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        // NumberBox marks Enter as handled, so a plain KeyDown/KeyUp handler never sees it.
        FromBox.AddHandler(KeyDownEvent, new KeyEventHandler(PortBox_KeyDown), true);
        ToBox.AddHandler(KeyDownEvent, new KeyEventHandler(PortBox_KeyDown), true);
    }

    private void OnLoaded(object sender, RoutedEventArgs e) =>
        App.GetService<IDialogService>().SetXamlRoot(XamlRoot);

    private void ResultTile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: RangeScanResultViewModel result })
            ViewModel.OpenPortCheckCommand.Execute(result);
    }

    private void PortBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter)
            return;

        // Value/Text are not committed yet when Enter arrives; read the inner TextBox.
        if (e.OriginalSource is TextBox { Text: var text } && double.TryParse(text, out var typed))
        {
            if (ReferenceEquals(sender, FromBox))
                ViewModel.FromPort = typed;
            else
                ViewModel.ToPort = typed;
        }

        if (ViewModel.CanScan)
        {
            ViewModel.ScanCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && ViewModel.CanCancel)
        {
            ViewModel.CancelScanCommand.Execute(null);
            e.Handled = true;
        }
    }
}
