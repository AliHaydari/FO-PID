using FuPid.App.Services;
using FuPid.App.ViewModels;
using FuPid.App.Views;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;
using WinRT.Interop;

namespace FuPid.App;

public sealed partial class MainWindow : Window
{
    private const int DefaultWidth = 1100;
    private const int DefaultHeight = 760;
    private const int MinWidth = 800;
    private const int MinHeight = 600;

    private bool _isApplyingMinSize;

    public ShellViewModel ViewModel { get; }

    public MainWindow(ShellViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ViewModel.RequestFrameNavigation += OnRequestFrameNavigation;
        ViewModel.RequestNavSelection += OnRequestNavSelection;

        App.GetService<IDialogService>().SetXamlRoot(Content.XamlRoot);
        App.GetService<IThemeService>().RegisterRoot((FrameworkElement)Content);

        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        var appWindow = GetAppWindow();
        appWindow.Resize(new SizeInt32(DefaultWidth, DefaultHeight));

        Activated += OnActivated;
        SizeChanged += OnSizeChanged;
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        Activated -= OnActivated;
        NavView.SelectedItem = NavView.MenuItems[0];
        NavigateTo(typeof(PortCheckPage));
    }

    private void OnRequestFrameNavigation(Type pageType) =>
        ContentFrame.Navigate(pageType, null, new EntranceNavigationTransitionInfo());

    private void OnRequestNavSelection(string tag)
    {
        foreach (var item in NavView.MenuItems)
        {
            if (item is NavigationViewItem navItem && (string?)navItem.Tag == tag)
            {
                NavView.SelectedItem = navItem;
                return;
            }
        }
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            NavigateTo(typeof(SettingsPage));
            return;
        }

        if (args.SelectedItem is not NavigationViewItem item)
            return;

        var tag = item.Tag as string;
        Type? pageType = tag switch
        {
            "PortCheck" => typeof(PortCheckPage),
            "AllPorts" => typeof(AllPortsPage),
            "RangeScan" => typeof(RangeScanPage),
            _ => null,
        };

        if (pageType is not null && ContentFrame.CurrentSourcePageType != pageType)
            NavigateTo(pageType);
    }

    private void NavigateTo(Type pageType)
    {
        ViewModel.SetCurrentPage(pageType);
        ContentFrame.Navigate(pageType);
    }

    private void OnSizeChanged(object sender, WindowSizeChangedEventArgs args)
    {
        if (_isApplyingMinSize)
            return;

        var width = (int)args.Size.Width;
        var height = (int)args.Size.Height;
        if (width >= MinWidth && height >= MinHeight)
            return;

        _isApplyingMinSize = true;
        GetAppWindow().Resize(new SizeInt32(
            Math.Max(width, MinWidth),
            Math.Max(height, MinHeight)));
        _isApplyingMinSize = false;
    }

    private AppWindow GetAppWindow()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        return AppWindow.GetFromWindowId(windowId);
    }
}
