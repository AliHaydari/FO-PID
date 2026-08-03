namespace FuPid.Core.Platform;

public interface IProcessRunner
{
    Task<CommandResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan timeout,
        bool elevate,
        CancellationToken ct);
}
