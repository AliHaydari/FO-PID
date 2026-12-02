using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT.Interop;
using WinUIEx;
using WinUIEx.Messaging;

namespace FoPid.App.Services;

/// <summary>Tray icon and global hotkey for the main window.</summary>
public sealed class TrayHost : IDisposable
{
    private const int HotkeyId = 0xF01D;
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x1, ModControl = 0x2, ModNoRepeat = 0x4000;

    private readonly MainWindow _window;
    private readonly IntPtr _hwnd;
    private readonly TrayIcon _tray;
    private readonly WindowMessageMonitor _monitor;
    private bool _disposed;
    private bool _hotkeyRegistered;

    public TrayHost(MainWindow window)
    {
        _window = window;
        _hwnd = WindowNative.GetWindowHandle(window);

        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "appicon.ico");
        _tray = new TrayIcon(1, icon, App.GetService<Localization.ILocalizer>()["Shell.AppTitle"]) { IsVisible = true };
        _tray.Selected += (_, _) => App.ActivateMainWindow();
        _tray.LeftDoubleClick += (_, _) => App.ActivateMainWindow();
        _tray.ContextMenu += (_, args) => args.Flyout = BuildMenu();

        _monitor = new WindowMessageMonitor(window);
        _monitor.WindowMessageReceived += (_, e) =>
        {
            if (e.Message.MessageId == WmHotkey && (int)e.Message.WParam == HotkeyId)
            {
                e.Handled = true;
                _window.ShowPage("PortCheck");
            }
        };

        SetHotkeyEnabled(App.GetService<ISettingsStore>().Load().GlobalHotkeyEnabled);
    }

    public void SetHotkeyEnabled(bool enabled)
    {
        if (enabled == _hotkeyRegistered)
            return;

        if (!enabled)
        {
            UnregisterHotKey(_hwnd, HotkeyId);
            _hotkeyRegistered = false;
        }
        else if (RegisterHotKey(_hwnd, HotkeyId, ModControl | ModAlt | ModNoRepeat, 'P'))
            _hotkeyRegistered = true;
        else
            FileLogger.Log($"Global hotkey Ctrl+Alt+P registration failed (error {Marshal.GetLastWin32Error()}).");
    }

    private MenuFlyout BuildMenu()
    {
        var loc = App.GetService<Localization.ILocalizer>();
        var menu = new MenuFlyout();
        menu.Items.Add(Item(loc["Tray.Open"], () => App.ActivateMainWindow()));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(Item(loc["Shell.Nav.PortCheck"], () => _window.ShowPage("PortCheck")));
        menu.Items.Add(Item(loc["Shell.Nav.AllPorts"], () => _window.ShowPage("AllPorts")));
        menu.Items.Add(Item(loc["Shell.Nav.RangeScan"], () => _window.ShowPage("RangeScan")));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(Item(loc["Tray.Exit"], _window.ExitApplication));
        return menu;
    }

    private static MenuFlyoutItem Item(string text, Action action)
    {
        var item = new MenuFlyoutItem { Text = text, FlowDirection = App.GetService<Localization.ILocalizer>().FlowDirection };
        item.Click += (_, _) => action();
        return item;
    }

    public void Dispose()
    {
        // Called from both ExitApplication and Window.Closed.
        if (_disposed)
            return;

        _disposed = true;
        SetHotkeyEnabled(false);
        _monitor.Dispose();
        _tray.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
