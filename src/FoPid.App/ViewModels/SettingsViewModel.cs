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

    public SettingsViewModel(
        ILocalizer localizer,
        ISettingsStore settingsStore,
        IElevationContext elevation,
        IThemeService themeService)
    {
        _localizer = localizer;
        _settingsStore = settingsStore;
        _elevation = elevation;
        _themeService = themeService;

        var settings = _settingsStore.Load();
        _selectedLanguage = settings.Language;
        _selectedTheme = settings.Theme;
        _alwaysRunAsAdministrator = settings.AlwaysRunAsAdministrator;
        _confirmBeforeKill = settings.ConfirmBeforeKill;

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

    public string CopyLabel => _localizer["Settings.Copy"];

    public string CopiedLabel => _localizer["Settings.Copied"];

    public string AboutCopyText =>
        $"{VersionLabel}: {AppVersion}\n{WindowsSdkLabel}: {WindowsSdkVersion}\n{DotNetLabel}: {DotNetVersion}\n{ElevationStateLabel}: {ElevationStateValue}";

    public IReadOnlyList<ShortcutItem> Shortcuts =>
    [
        new("Ctrl+1", _localizer["Shell.Nav.PortCheck"]),
        new("Ctrl+2", _localizer["Shell.Nav.AllPorts"]),
        new("Ctrl+3", _localizer["Shell.Nav.RangeScan"]),
        new("Ctrl+,", _localizer["Shell.Nav.Settings"]),
        new("Enter", _localizer["Settings.Shortcut.Check"]),
        new("F5", _localizer["Settings.Shortcut.Refresh"]),
        new("Ctrl+F", _localizer["Settings.Shortcut.Search"]),
        new("Esc", _localizer["Settings.Shortcut.Cancel"]),
    ];

    public string AppVersion => AppVersionFormatter.FromAssembly(typeof(App).Assembly);

    public string DotNetVersion => Environment.Version.ToString();

    public string WindowsSdkVersion => "1.8.260710003";

    public string EnglishLanguageLabel => _localizer["Settings.Language.English"];

    public string PersianLanguageLabel => _localizer["Settings.Language.Persian"];

    public IReadOnlyList<AppTheme> Themes { get; } =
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
    private AppLanguage _selectedLanguage;

    [ObservableProperty]
    private AppTheme _selectedTheme;

    [ObservableProperty]
    private bool _alwaysRunAsAdministrator;

    [ObservableProperty]
    private bool _confirmBeforeKill;

    partial void OnSelectedLanguageChanged(AppLanguage value)
    {
        if (_localizer.Language != value)
            _localizer.Language = value;

        PersistSettings();
    }

    partial void OnSelectedThemeChanged(AppTheme value)
    {
        _themeService.Apply(value);
        PersistSettings();
    }

    partial void OnAlwaysRunAsAdministratorChanged(bool value)
    {
        PersistSettings();
        if (value && !_elevation.IsElevated)
            _elevation.TryRelaunchElevated(null);
    }

    partial void OnConfirmBeforeKillChanged(bool value) => PersistSettings();

    private void PersistSettings()
    {
        _settingsStore.Save(new AppSettings
        {
            Language = SelectedLanguage,
            Theme = SelectedTheme,
            AlwaysRunAsAdministrator = AlwaysRunAsAdministrator,
            ConfirmBeforeKill = ConfirmBeforeKill,
        });
    }
}

public sealed record ShortcutItem(string Keys, string Description);
