namespace FoPid.Core.Platform;

public interface INetshRunner
{
    Task<CommandResult> RunAsync(
        string arguments,
        TimeSpan timeout,
        bool elevate,
        CancellationToken ct);
}
