using System.Net.Http;
using System.Text.Json;

namespace FoPid.App.Services;

public sealed class UpdateChecker : IUpdateChecker
{
    private static readonly HttpClient Http = CreateClient();

    public async Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await Http.GetAsync(
                $"https://api.github.com/repos/{AppInfo.UpdateRepository}/releases/latest", cancellationToken);
            // No release published yet.
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return new UpdateCheckResult(true, false, null, null);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return ParseRelease(doc.RootElement, currentVersion);
        }
        catch (Exception ex)
        {
            FileLogger.LogException("UpdateChecker", ex);
            return new UpdateCheckResult(false, false, null, null);
        }
    }

    public static UpdateCheckResult ParseRelease(JsonElement root, string currentVersion)
    {
        if (IsTrue(root, "draft") || IsTrue(root, "prerelease"))
            return new(true, false, null, null);

        var tag = root.GetProperty("tag_name").GetString();
        if (!TryParse(tag, out _) || !TryParse(currentVersion, out _))
            return new(false, false, null, null);

        var body = root.TryGetProperty("body", out var notes) && notes.ValueKind == JsonValueKind.String
            ? notes.GetString() : null;
        var url = $"https://github.com/{AppInfo.UpdateRepository}/releases/tag/{Uri.EscapeDataString(tag!)}";
        var newer = IsNewer(tag!, currentVersion);
        return new(true, newer, tag!.TrimStart('v', 'V'), url, body,
            newer ? UpdateAsset.FromRelease(root, tag) : null);
    }

    public static bool IsNewer(string latestTag, string current) =>
        TryParse(latestTag, out var latest) && TryParse(current, out var cur) && latest > cur;

    private static bool IsTrue(JsonElement root, string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;

    // Normalized to 4 components so 1.0.0 equals 1.0.0.0.
    private static bool TryParse(string? text, out Version version)
    {
        version = null!;
        if (!Version.TryParse(text?.TrimStart('v', 'V').Split('-', '+')[0], out var v)) return false;
        version = new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
        return true;
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FO-PID");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
