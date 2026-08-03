using FuPid.App.Localization;
using FuPid.App.Services;
using Microsoft.UI.Xaml;
using Xunit;

namespace FuPid.Core.Tests.Services;

public sealed class LocalizerSettingsTests : IDisposable
{
    private readonly string _directory;
    private readonly string _settingsPath;

    public LocalizerSettingsTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FuPid.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _settingsPath = Path.Combine(_directory, "settings.json");
    }

    [Fact]
    public void Persian_language_uses_right_to_left_flow_direction()
    {
        var store = new JsonSettingsStore(_settingsPath);
        var localizer = new Localizer(store);

        localizer.Language = AppLanguage.Persian;

        Assert.Equal(FlowDirection.RightToLeft, localizer.FlowDirection);
        Assert.Equal("بررسی پورت", localizer["PortCheck.Title"]);
    }

    [Fact]
    public void English_language_uses_left_to_right_flow_direction()
    {
        var store = new JsonSettingsStore(_settingsPath);
        var localizer = new Localizer(store);

        localizer.Language = AppLanguage.English;

        Assert.Equal(FlowDirection.LeftToRight, localizer.FlowDirection);
        Assert.Equal("Port Check", localizer["PortCheck.Title"]);
    }

    [Fact]
    public void Language_change_raises_blank_property_changed()
    {
        var store = new JsonSettingsStore(_settingsPath);
        var localizer = new Localizer(store);
        string? changedProperty = null;
        localizer.PropertyChanged += (_, e) => changedProperty = e.PropertyName;

        localizer.Language = AppLanguage.Persian;

        Assert.Equal(string.Empty, changedProperty);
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
