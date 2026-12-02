using System.Runtime.InteropServices;
using FoPid.App.Services;
using FoPid.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace FoPid.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public static MainWindow? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();

        AppDataPaths.EnsureRootDirectory();
        UnhandledExceptionReporter.Register(this);

        var services = new ServiceCollection();
        services.AddFoPidCore();
        services.AddFoPidApp();
        Services = services.BuildServiceProvider();

        var settings = GetService<ISettingsStore>().Load();
        GetService<IThemeService>().Apply(settings.Theme);
    }

    public static T GetService<T>() where T : notnull =>
        Services.GetRequiredService<T>();

    /// <summary>
    /// Called when a second launch is redirected to this instance.
    /// </summary>
    public static void ActivateMainWindow()
    {
        var window = MainWindow;
        if (window is null)
            return;

        window.DispatcherQueue.TryEnqueue(() =>
        {
            window.AppWindow.Show();
            window.Activate();
            var hwnd = WindowNative.GetWindowHandle(window);
            ShowWindow(hwnd, SwRestore);
            SetForegroundWindow(hwnd);
        });
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow(GetService<ViewModels.ShellViewModel>());
        MainWindow.Activate();
        try
        {
            Microsoft.Windows.AppNotifications.AppNotificationManager.Default.NotificationInvoked +=
                (_, _) => ActivateMainWindow();
            Microsoft.Windows.AppNotifications.AppNotificationManager.Default.Register();
        }
        catch
        {
            // Toasts are optional.
        }

        var settings = GetService<ISettingsStore>().Load();
        GetService<IThemeService>().Apply(settings.Theme);
        if (settings.StartMinimizedToTray)
            MainWindow.AppWindow.Hide();
    }

    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
