namespace FoPid.Core.Platform;

public sealed class NetshRunner : INetshRunner
{
    public static readonly string NetshPath = Path.Combine(Environment.SystemDirectory, "netsh.exe");

    private readonly IProcessRunner _processRunner;

    public NetshRunner(IProcessRunner processRunner)
    {
        _processRunner = processRunner;
    }

    public Task<CommandResult> RunAsync(
        string arguments,
        TimeSpan timeout,
        bool elevate,
        CancellationToken ct)
    {
        return _processRunner.RunAsync(NetshPath, arguments, timeout, elevate, ct);
    }
}
