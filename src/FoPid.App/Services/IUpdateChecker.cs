namespace FoPid.App.Services;

public sealed record UpdateCheckResult(bool Succeeded, bool IsNewer, string? Version, string? Url, string? Notes = null);

public interface IUpdateChecker
{
    Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken = default);
}
