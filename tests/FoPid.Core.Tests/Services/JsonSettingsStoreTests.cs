using FoPid.App.Localization;
using FoPid.App.Services;
using Xunit;

namespace FoPid.Core.Tests.Services;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _directory;
    private readonly string _settingsPath;

    public JsonSettingsStoreTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FoPid.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _settingsPath = Path.Combine(_directory, "settings.json");
    }

    [Fact]
    public void Round_trip_persists_language_and_flags()
    {
        var store = new JsonSettingsStore(_settingsPath);
        var original = new AppSettings
        {
            Language = AppLanguage.Persian,
            Theme = AppTheme.Dark,
            AlwaysRunAsAdministrator = true,
            ConfirmBeforeKill = false,
        };

        store.Save(original);
        var loaded = store.Load();

        Assert.Equal(AppLanguage.Persian, loaded.Language);
        Assert.Equal(AppTheme.Dark, loaded.Theme);
        Assert.True(loaded.AlwaysRunAsAdministrator);
        Assert.False(loaded.ConfirmBeforeKill);
    }

    [Fact]
    public void Corrupt_file_returns_defaults_and_deletes_file()
    {
        File.WriteAllText(_settingsPath, "{ not valid json }}}");
        var store = new JsonSettingsStore(_settingsPath);

        var loaded = store.Load();

        Assert.Equal(AppLanguage.English, loaded.Language);
        Assert.True(loaded.ConfirmBeforeKill);
        Assert.False(File.Exists(_settingsPath));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
