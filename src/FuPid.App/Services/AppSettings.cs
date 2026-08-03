using FuPid.App.Localization;

namespace FuPid.App.Services;

public sealed class AppSettings
{
    public AppLanguage Language { get; set; } = AppLanguage.English;

    public AppTheme Theme { get; set; } = AppTheme.System;

    public bool AlwaysRunAsAdministrator { get; set; }

    public bool ConfirmBeforeKill { get; set; } = true;
}
