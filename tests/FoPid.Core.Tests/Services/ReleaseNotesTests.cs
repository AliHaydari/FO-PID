using System.Text.Json;
using FoPid.App.Localization;
using FoPid.App.Services;
using Xunit;

namespace FoPid.Core.Tests.Services;

public sealed class ReleaseNotesTests
{
    [Theory]
    [InlineData("1.0.0", true)]
    [InlineData("1.1.0", false)]
    public void LatestStableNotesAndCanonicalUrlAreAvailableEvenAfterUpgrade(string current, bool newer)
    {
        using var doc = JsonDocument.Parse("""
            {"tag_name":"v1.1.0","html_url":"file:///local.exe","body":"## Changes\n- **Fixed** [ports](https://example.org)"}
            """);
        var result = UpdateChecker.ParseRelease(doc.RootElement, current);

        Assert.True(result.Succeeded);
        Assert.Equal(newer, result.IsNewer);
        Assert.Equal("1.1.0", result.Version);
        Assert.Equal("https://github.com/AliHaydari/FO-PID/releases/tag/v1.1.0", result.Url);
        Assert.Equal("Changes\n\n• Fixed ports", ReleaseNotes.Format(result.Notes, AppLanguage.English));
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("prerelease")]
    public void IgnoreUnpublishedNotes(string flag)
    {
        using var doc = JsonDocument.Parse($$"""{"{{flag}}":true,"tag_name":"v2.0.0","body":"preview"}""");
        var result = UpdateChecker.ParseRelease(doc.RootElement, "1.0.0");
        Assert.False(result.IsNewer);
        Assert.Null(result.Notes);
        Assert.Null(result.Url);
    }

    [Fact]
    public void GitHubBilingualBodyFollowsLanguageAndKeepsFallback()
    {
        const string body = """
            ## Changes
            - `A` &amp; B
            ---
            <div dir="rtl">

            ## تازه‌های نسخهٔ ۱.۱.۰
            - **آزمون**
            </div>
            """;
        Assert.Equal("Changes\n\n• A & B", ReleaseNotes.Format(body, AppLanguage.English));
        Assert.Equal("• آزمون", ReleaseNotes.Format(body, AppLanguage.Persian));
        Assert.Equal("English only", ReleaseNotes.Format("English only", AppLanguage.Persian));
        Assert.Empty(ReleaseNotes.Format(null, AppLanguage.Persian));
    }

    [Fact]
    public void RemoteMarkupAndOversizedBodyAreInert()
    {
        var body = "<b>Text</b> ![image](https://example.org/photo)\n" + new string('a', 100000);
        var notes = ReleaseNotes.Format(body, AppLanguage.English);
        Assert.StartsWith("Text image", notes);
        Assert.DoesNotContain("https:", notes);
        Assert.True(notes.Length < 33000);
    }
}
