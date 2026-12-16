using FoPid.App.Services;
using FoPid.App.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace FoPid.App.Views;

public sealed partial class AllPortsPage : Page
{
    private DispatcherQueueTimer? _timer;

    public AllPortsViewModel ViewModel { get; } = App.GetService<AllPortsViewModel>();

    public AllPortsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.GetService<IDialogService>().SetXamlRoot(XamlRoot);

        _timer ??= DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(5);
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        UpdateTimer();

        _ = ViewModel.EnsureLoadedAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_timer is null)
            return;

        _timer.Stop();
        _timer.Tick -= OnTick;
        _timer = null;
    }

    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        if (!ViewModel.IsRefreshing)
            _ = ViewModel.LoadSocketsAsync();
    }

    private void UpdateTimer()
    {
        if (_timer is null)
            return;

        if (ViewModel.AutoRefresh)
            _timer.Start();
        else
            _timer.Stop();
    }

    private void AutoRefresh_Toggled(object sender, RoutedEventArgs e)
    {
        ViewModel.AutoRefresh = ((ToggleSwitch)sender).IsOn;
        UpdateTimer();
    }

    private void Refresh_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.RefreshCommand.Execute(null);
        args.Handled = true;
    }

    private void Find_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        SearchBox.Focus(FocusState.Keyboard);
        SearchBox.SelectAll();
        args.Handled = true;
    }

    private void PortsList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement fe && fe.DataContext is AllPortsRowViewModel row)
            ViewModel.OpenPortCheckCommand.Execute(row);
    }

    private void PortsList_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter && PortsList.SelectedItem is AllPortsRowViewModel row)
        {
            ViewModel.OpenPortCheckCommand.Execute(row);
            e.Handled = true;
        }
    }

    private void Row_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not AllPortsRowViewModel row)
            return;

        BuildMenu(row).ShowAt(fe, e.GetPosition(fe));
        e.Handled = true;
    }

    private void MoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is AllPortsRowViewModel row)
            BuildMenu(row).ShowAt(fe);
    }

    private void MoreButton_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
            return;

        AutomationProperties.SetName(button, ViewModel.MenuMore);
        ToolTipService.SetToolTip(button, ViewModel.MenuMore);
    }

    private MenuFlyout BuildMenu(AllPortsRowViewModel row)
    {
        var flyout = new MenuFlyout();
        if (!row.IsGone && row.Pid > 0)
            flyout.Items.Add(new MenuFlyoutItem
            {
                Text = ViewModel.Loc["Shell.Nav.PidLookup"],
                CommandParameter = row.Pid,
                Command = ViewModel.OpenPidLookupCommand
            });
        if (ViewModel.EndTaskCommand.CanExecute(row))
            flyout.Items.Add(CreateMenuItem(ViewModel.MenuEndTask, () => ViewModel.EndTaskCommand.Execute(row)));
        flyout.Items.Add(CreateMenuItem(ViewModel.MenuCopyPid, () => ViewModel.CopyPidCommand.Execute(row)));
        flyout.Items.Add(CreateMenuItem(ViewModel.MenuOpenLocation, () => ViewModel.OpenLocationCommand.Execute(row)));
        return flyout;
    }

    private static MenuFlyoutItem CreateMenuItem(string text, Action action)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => action();
        return item;
    }
}
