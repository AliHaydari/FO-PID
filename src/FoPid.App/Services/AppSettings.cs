using FoPid.App.Localization;

namespace FoPid.App.Services;

public sealed class AppSettings
{
    public AppLanguage Language { get; set; } = AppLanguage.English;

    public AppTheme Theme { get; set; } = AppTheme.System;

    public bool AlwaysRunAsAdministrator { get; set; }

    public bool ConfirmBeforeKill { get; set; } = true;

    public bool CloseToTray { get; set; }

    public bool StartMinimizedToTray { get; set; }

    public bool GlobalHotkeyEnabled { get; set; } = true;

    public bool CheckForUpdatesOnStartup { get; set; } = true;

    public bool AutoInstallUpdates { get; set; }
}
