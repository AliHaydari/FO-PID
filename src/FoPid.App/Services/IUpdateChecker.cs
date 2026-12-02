namespace FoPid.App.Services;

public sealed record UpdateCheckResult(bool Succeeded, bool IsNewer, string? Version, string? Url);

public interface IUpdateChecker
{
    Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken = default);
}
