using FoPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;

namespace FoPid.App.Views;

public sealed partial class ContainerDashboardPage : Page
{
    private int _copyVersion;
    public ContainerDashboardViewModel ViewModel { get; } = App.GetService<ContainerDashboardViewModel>();

    public ContainerDashboardPage() => InitializeComponent();

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        if (ViewModel.RefreshCommand.CanExecute(null))
            ViewModel.RefreshCommand.Execute(null);
    }

    private void Find_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        SearchBox.Focus(FocusState.Keyboard);
        SearchBox.SelectAll();
        args.Handled = true;
    }

    private void Port_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ContainerPortRow row })
            ViewModel.CheckPortCommand.Execute(row);
    }

    private async void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ContainerPortRow row })
            return;

        var version = ++_copyVersion;
        var package = new DataPackage();
        package.SetText(row.Mapping);
        try
        {
            Clipboard.SetContent(package);
            Hint.Text = ViewModel.Copied;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Hint.Text = ViewModel.CopyFailed;
        }
        await Task.Delay(2000);
        if (version == _copyVersion)
            Hint.Text = ViewModel.Hint;
    }
}
