namespace FoPid.App.Services;

public static class AppInfo
{
    // Format "owner/repo"; leave empty to disable update checks.
    public const string UpdateRepository = "";

    public static bool UpdatesEnabled => !string.IsNullOrWhiteSpace(UpdateRepository);
}
