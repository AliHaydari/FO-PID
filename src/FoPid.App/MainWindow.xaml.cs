using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.App.Views;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;
using WinRT.Interop;
using WinUIEx;

namespace FoPid.App;

public sealed partial class MainWindow : Window
{
    private const int DefaultWidth = 1100;
    private const int DefaultHeight = 760;
    private RectInt32 _fullBounds;
    private bool _wasMaximized;

    public ShellViewModel ViewModel { get; }
    public SmartSearchViewModel Search { get; } = App.GetService<SmartSearchViewModel>();

    public MainWindow(ShellViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ViewModel.RequestFrameNavigation += OnRequestFrameNavigation;
        ViewModel.RequestNavSelection += OnRequestNavSelection;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.Updates.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == string.Empty)
                ApplySettingsNavLabel();
        };
        NavView.Loaded += (_, _) => ApplySettingsNavLabel(); // SettingsItem exists only after load

        App.GetService<IDialogService>().SetXamlRoot(Content.XamlRoot);
        App.GetService<IThemeService>().RegisterRoot((FrameworkElement)Content);

        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        var appWindow = GetAppWindow();
        SetMinimumSize(false);
        appWindow.Resize(new SizeInt32(DefaultWidth, DefaultHeight));

        // Unpackaged WinUI: taskbar/title icon needs an explicit path; EXE ApplicationIcon alone is not enough with a custom title bar.
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "appicon.ico");
        if (File.Exists(iconPath))
            appWindow.SetIcon(iconPath);

        AddShortcut(Windows.System.VirtualKey.Number1, () => ViewModel.SelectPage("PortCheck"));
        AddShortcut(Windows.System.VirtualKey.Number2, () => ViewModel.SelectPage("AllPorts"));
        AddShortcut(Windows.System.VirtualKey.Number3, () => ViewModel.SelectPage("RangeScan"));
        AddShortcut(Windows.System.VirtualKey.Number4, () => ViewModel.SelectPage("PidLookup"));
        AddShortcut(Windows.System.VirtualKey.Number5, () => ViewModel.SelectPage("Containers"));
        AddShortcut(Windows.System.VirtualKey.M, () => ViewModel.ToggleCompactCommand.Execute(null));
        AddShortcut(Windows.System.VirtualKey.K, () =>
        {
            ViewModel.ExitCompact();
            SmartSearchBox.Focus(FocusState.Keyboard);
            SmartSearchBox.SelectAll();
        });
        AddShortcut((Windows.System.VirtualKey)188, () =>
        {
            ViewModel.ExitCompact();
            NavView.SelectedItem = NavView.SettingsItem;
        });

        Activated += OnActivated;

        _tray = new TrayHost(this);
        appWindow.Closing += (_, e) =>
        {
            if (_isExiting || !App.GetService<ISettingsStore>().Load().CloseToTray)
                return;

            e.Cancel = true;
            appWindow.Hide();
        };
        Closed += (_, _) =>
        {
            ViewModel.Updates.OnExit();
            App.GetService<PortCheckViewModel>().StopProfileCheck();
            _tray.Dispose();
        };

        ViewModel.Updates.ExitRequested += ExitApplication;
        _ = ViewModel.CheckForUpdatesOnStartupAsync();
    }

    private readonly TrayHost _tray;
    private bool _isExiting;

    public void SetHotkeyEnabled(bool enabled) => _tray.SetHotkeyEnabled(enabled);

    public void ShowPage(string tag)
    {
        App.ActivateMainWindow();
        if (ViewModel.IsCompact && tag == "PortCheck")
            DispatcherQueue.TryEnqueue(CompactView.FocusPort);
        else
            ViewModel.SelectPage(tag);
    }

    public void ExitApplication()
    {
        _isExiting = true;
        ViewModel.Updates.OnExit();
        App.GetService<PortCheckViewModel>().StopProfileCheck();
        _tray.Dispose();
        Application.Current.Exit();
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or "" or nameof(ShellViewModel.NavSettingsText))
            ApplySettingsNavLabel();
        if (e.PropertyName == nameof(ShellViewModel.IsCompact))
            ApplyWindowMode();
        if (e.PropertyName == nameof(ShellViewModel.IsPinned))
            WindowManager.Get(this).IsAlwaysOnTop = ViewModel.IsPinned;
    }

    private void ApplySettingsNavLabel()
    {
        if (NavView.SettingsItem is NavigationViewItem settingsItem)
        {
            settingsItem.Content = ViewModel.NavSettingsText;
            settingsItem.InfoBadge = ViewModel.Updates.HasUpdate ? new InfoBadge() : null;
            AutomationProperties.SetName(settingsItem, ViewModel.Updates.HasUpdate
                ? $"{ViewModel.NavSettingsText}, {ViewModel.Updates.AvailableLabel}"
                : ViewModel.NavSettingsText);
            ToolTipService.SetToolTip(settingsItem, ViewModel.NavSettingsTip);
        }
    }

    private void AddShortcut(Windows.System.VirtualKey key, Action action)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = Windows.System.VirtualKeyModifiers.Control };
        accelerator.Invoked += (_, args) =>
        {
            args.Handled = true;
            action();
        };
        Content.KeyboardAccelerators.Add(accelerator);
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        Activated -= OnActivated;
        ApplySettingsNavLabel();
        NavView.SelectedItem = NavView.MenuItems[0];
        NavigateTo(typeof(PortCheckPage));
    }

    private void SmartSearchBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            if (Search.SearchCommand.CanExecute(null))
                Search.SearchCommand.Execute(null);
        }
        else if (e.Key == Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            Search.Query = string.Empty;
        }
    }

    private void SearchResults_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ProfileResultRow row)
            Search.OpenResultCommand.Execute(row);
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

    private void ReviewUpdate_Click(object sender, RoutedEventArgs e) =>
        NavView.SelectedItem = NavView.SettingsItem;

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            ViewModel.Updates.Dismiss();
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
            "PidLookup" => typeof(PidLookupPage),
            "Containers" => typeof(ContainerDashboardPage),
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

    private void SetMinimumSize(bool compact)
    {
        var manager = WindowManager.Get(this);
        manager.MinWidth = compact ? 420 : 800;
        manager.MinHeight = compact ? 270 : 600;
    }

    private void ApplyWindowMode()
    {
        var window = GetAppWindow();
        var presenter = (OverlappedPresenter)window.Presenter;
        if (ViewModel.IsCompact)
        {
            _wasMaximized = presenter.State == OverlappedPresenterState.Maximized;
            if (_wasMaximized)
                presenter.Restore();

            _fullBounds = new RectInt32(window.Position.X, window.Position.Y, window.Size.Width, window.Size.Height);
            SetMinimumSize(true);
            presenter.IsMaximizable = false;
            this.SetWindowSize(460, 306);
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, CompactView.FocusPort);
        }
        else
        {
            presenter.IsMaximizable = true;
            window.MoveAndResize(_fullBounds);
            SetMinimumSize(false);
            if (_wasMaximized)
                presenter.Maximize();
        }
    }

    private AppWindow GetAppWindow()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        return AppWindow.GetFromWindowId(windowId);
    }
}
