using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Platform;
using FoPid.Core.Versioning;
using Microsoft.UI.Xaml;

namespace FoPid.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ILocalizer _localizer;
    private readonly ISettingsStore _settingsStore;
    private readonly IElevationContext _elevation;
    private readonly IThemeService _themeService;
    public UpdateViewModel Updates { get; }
    private bool _loading;

    public SettingsViewModel(
        ILocalizer localizer,
        ISettingsStore settingsStore,
        IElevationContext elevation,
        IThemeService themeService,
        UpdateViewModel updates)
    {
        Updates = updates;
        _localizer = localizer;
        _settingsStore = settingsStore;
        _elevation = elevation;
        _themeService = themeService;

        var settings = _settingsStore.Load();
        _loading = true; // initial values must not trigger On...Changed (persist, theme apply, relaunch)
        SelectedLanguage = settings.Language;
        SelectedTheme = settings.Theme;
        AlwaysRunAsAdministrator = settings.AlwaysRunAsAdministrator;
        ConfirmBeforeKill = settings.ConfirmBeforeKill;
        CloseToTray = settings.CloseToTray;
        StartMinimizedToTray = settings.StartMinimizedToTray;
        GlobalHotkeyEnabled = settings.GlobalHotkeyEnabled;
        CheckForUpdatesOnStartup = settings.CheckForUpdatesOnStartup;
        AutoInstallUpdates = settings.AutoInstallUpdates;
        _loading = false;

        _localizer.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is "" or nameof(ILocalizer.Language))
            {
                OnPropertyChanged(string.Empty);
            }
        };
    }

    public ILocalizer Loc => _localizer;

    public FlowDirection FlowDirection => _localizer.FlowDirection;

    public string Title => _localizer["Settings.Title"];

    public string LanguageLabel => _localizer["Settings.Language"];

    public string ThemeLabel => _localizer["Settings.Theme"];

    public string AlwaysElevateLabel => _localizer["Settings.AlwaysElevate"];

    public string ConfirmKillLabel => _localizer["Settings.ConfirmKill"];

    public string AboutLabel => _localizer["Settings.About"];

    public string VersionLabel => _localizer["Settings.Version"];

    public string WindowsSdkLabel => _localizer["Settings.WindowsSdk"];

    public string DotNetLabel => _localizer["Settings.DotNet"];

    public string ElevationStateLabel => _localizer["Settings.ElevationState"];

    public string ElevationStateValue =>
        _elevation.IsElevated
            ? _localizer["Settings.Elevation.Admin"]
            : _localizer["Settings.Elevation.Standard"];

    public string AppearanceSectionLabel => _localizer["Settings.Section.Appearance"];

    public string BehaviorSectionLabel => _localizer["Settings.Section.Behavior"];

    public string ShortcutsSectionLabel => _localizer["Settings.Section.Shortcuts"];

    public string LanguageDescription => _localizer["Settings.Language.Desc"];

    public string ThemeDescription => _localizer["Settings.Theme.Desc"];

    public string AlwaysElevateDescription => _localizer["Settings.AlwaysElevate.Desc"];

    public string ConfirmKillDescription => _localizer["Settings.ConfirmKill.Desc"];

    public string CloseToTrayLabel => _localizer["Settings.CloseToTray"];

    public string CloseToTrayDescription => _localizer["Settings.CloseToTray.Desc"];

    public string StartMinimizedLabel => _localizer["Settings.StartMinimized"];

    public string StartMinimizedDescription => _localizer["Settings.StartMinimized.Desc"];

    public string HotkeyLabel => _localizer["Settings.Hotkey"];

    public string HotkeyDescription => _localizer["Settings.Hotkey.Desc"];

    public string CheckUpdatesLabel => _localizer["Settings.CheckUpdates"];

    public string CheckNowLabel => _localizer["Settings.CheckNow"];

    public Visibility UpdatesVisibility => AppInfo.UpdatesEnabled ? Visibility.Visible : Visibility.Collapsed;

    public string CopyLabel => _localizer["Settings.Copy"];

    public string CopiedLabel => _localizer["Settings.Copied"];

    public string AboutCopyText =>
        $"{VersionLabel}: {AppVersion}\n{WindowsSdkLabel}: {WindowsSdkVersion}\n{DotNetLabel}: {DotNetVersion}\n{ElevationStateLabel}: {ElevationStateValue}";

    public ShortcutItem[] Shortcuts =>
    [
        new("Ctrl+1", _localizer["Shell.Nav.PortCheck"]),
        new("Ctrl+2", _localizer["Shell.Nav.AllPorts"]),
        new("Ctrl+3", _localizer["Shell.Nav.RangeScan"]),
        new("Ctrl+4", _localizer["Shell.Nav.PidLookup"]),
        new("Ctrl+5", _localizer["Shell.Nav.Containers"]),
        new("Ctrl+K", _localizer["SmartSearch.Title"]),
        new("Ctrl+M", _localizer["Compact.Enter"]),
        new("Ctrl+,", _localizer["Shell.Nav.Settings"]),
        new("Ctrl+Alt+P", _localizer["Settings.Shortcut.Hotkey"]),
        new("Ctrl+Shift+C", _localizer["Settings.Shortcut.CopyMarkdown"]),
        new("Enter", _localizer["Settings.Shortcut.Check"]),
        new("F5", _localizer["Settings.Shortcut.Refresh"]),
        new("Ctrl+F", _localizer["Settings.Shortcut.Search"]),
        new("Esc", _localizer["Settings.Shortcut.Cancel"]),
    ];

    public string AppVersion => AppVersionFormatter.FromAssembly(typeof(App).Assembly);

    public string DotNetVersion => Environment.Version.ToString();

    public string WindowsSdkVersion { get; } = typeof(SettingsViewModel).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "WindowsAppSdkVersion")?.Value ?? "—";

    public string EnglishLanguageLabel => _localizer["Settings.Language.English"];

    public string PersianLanguageLabel => _localizer["Settings.Language.Persian"];

    public AppTheme[] Themes { get; } =
        [AppTheme.System, AppTheme.Light, AppTheme.Dark];

    public string LanguageDisplayName(AppLanguage language) =>
        language switch
        {
            AppLanguage.Persian => _localizer["Settings.Language.Persian"],
            _ => _localizer["Settings.Language.English"],
        };

    public string ThemeDisplayName(AppTheme theme) =>
        theme switch
        {
            AppTheme.Light => _localizer["Settings.Theme.Light"],
            AppTheme.Dark => _localizer["Settings.Theme.Dark"],
            _ => _localizer["Settings.Theme.System"],
        };

    [ObservableProperty]
    public partial AppLanguage SelectedLanguage { get; set; }

    [ObservableProperty]
    public partial AppTheme SelectedTheme { get; set; }

    [ObservableProperty]
    public partial bool AlwaysRunAsAdministrator { get; set; }

    [ObservableProperty]
    public partial bool ConfirmBeforeKill { get; set; }

    [ObservableProperty]
    public partial bool CloseToTray { get; set; }

    [ObservableProperty]
    public partial bool StartMinimizedToTray { get; set; }

    [ObservableProperty]
    public partial bool GlobalHotkeyEnabled { get; set; }

    [ObservableProperty]
    public partial bool CheckForUpdatesOnStartup { get; set; }

    partial void OnSelectedLanguageChanged(AppLanguage value)
    {
        if (_loading) return;

        if (_localizer.Language != value)
            _localizer.Language = value;

        PersistSettings();
    }

    partial void OnSelectedThemeChanged(AppTheme value)
    {
        if (_loading) return;

        _themeService.Apply(value);
        PersistSettings();
    }

    partial void OnAlwaysRunAsAdministratorChanged(bool value)
    {
        if (_loading) return;

        PersistSettings();
        if (value && !_elevation.IsElevated)
            _elevation.TryRelaunchElevated(null);
    }

    partial void OnConfirmBeforeKillChanged(bool value)
    {
        if (_loading) return;
        PersistSettings();
    }

    partial void OnCloseToTrayChanged(bool value)
    {
        if (_loading) return;
        PersistSettings();
    }

    partial void OnStartMinimizedToTrayChanged(bool value)
    {
        if (_loading) return;
        PersistSettings();
    }

    [ObservableProperty]
    public partial bool AutoInstallUpdates { get; set; }

    partial void OnAutoInstallUpdatesChanged(bool value) => SaveUpdatePreferences();

    partial void OnCheckForUpdatesOnStartupChanged(bool value) => SaveUpdatePreferences();

    private void SaveUpdatePreferences()
    {
        if (_loading) return;
        PersistSettings();
        _ = Updates.ApplyAutomaticUpdatesAsync();
    }

    partial void OnGlobalHotkeyEnabledChanged(bool value)
    {
        if (_loading) return;

        PersistSettings();
        App.MainWindow?.SetHotkeyEnabled(value);
    }

    private void PersistSettings()
    {
        _settingsStore.Save(new AppSettings
        {
            Language = SelectedLanguage,
            Theme = SelectedTheme,
            AlwaysRunAsAdministrator = AlwaysRunAsAdministrator,
            ConfirmBeforeKill = ConfirmBeforeKill,
            CloseToTray = CloseToTray,
            StartMinimizedToTray = StartMinimizedToTray,
            GlobalHotkeyEnabled = GlobalHotkeyEnabled,
            CheckForUpdatesOnStartup = CheckForUpdatesOnStartup,
            AutoInstallUpdates = AutoInstallUpdates,
        });
    }
}

public sealed record ShortcutItem(string Keys, string Description);
