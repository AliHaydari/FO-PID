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
            await using var stream = await Http.GetStreamAsync(
                $"https://api.github.com/repos/{AppInfo.UpdateRepository}/releases/latest", cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var tag = doc.RootElement.GetProperty("tag_name").GetString();
            var url = doc.RootElement.GetProperty("html_url").GetString();

            if (!TryParse(tag, out var latest) || !TryParse(currentVersion, out var current))
                return new UpdateCheckResult(false, false, null, null);

            return new UpdateCheckResult(true, latest > current, tag!.TrimStart('v', 'V'), url);
        }
        catch (Exception ex)
        {
            FileLogger.LogException("UpdateChecker", ex);
            return new UpdateCheckResult(false, false, null, null);
        }
    }

    private static bool TryParse(string? text, out Version version) =>
        Version.TryParse(text?.TrimStart('v', 'V').Split('-', '+')[0], out version!);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FO-PID");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
