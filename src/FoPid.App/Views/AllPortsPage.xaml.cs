using FoPid.App.Services;
using FoPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace FoPid.App.Views;

public sealed partial class AllPortsPage : Page
{
    public AllPortsViewModel ViewModel { get; } = App.GetService<AllPortsViewModel>();

    public AllPortsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.GetService<IDialogService>().SetXamlRoot(XamlRoot);
        ViewModel.LoadSockets();
    }

    private void PortsList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement fe && fe.DataContext is AllPortsRowViewModel row)
            ViewModel.OpenPortCheckCommand.Execute(row);
    }

    private void Row_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not AllPortsRowViewModel row)
            return;

        var flyout = new MenuFlyout();
        flyout.Items.Add(CreateMenuItem(ViewModel.MenuEndTask, () => ViewModel.EndTaskCommand.Execute(row)));
        flyout.Items.Add(CreateMenuItem(ViewModel.MenuCopyPid, () => ViewModel.CopyPidCommand.Execute(row)));
        flyout.Items.Add(CreateMenuItem(ViewModel.MenuOpenLocation, () => ViewModel.OpenLocationCommand.Execute(row)));
        flyout.ShowAt(fe, e.GetPosition(fe));
        e.Handled = true;
    }

    private static MenuFlyoutItem CreateMenuItem(string text, Action action)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => action();
        return item;
    }
}
