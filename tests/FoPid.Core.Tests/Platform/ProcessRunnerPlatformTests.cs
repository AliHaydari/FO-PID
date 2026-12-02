using FoPid.Core.Platform;
using Xunit;

namespace FoPid.Core.Tests.Platform;

[Trait("Category", "Integration")]
public sealed class ProcessRunnerPlatformTests
{
    private static readonly string CmdPath = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public async Task RunAsync_echo_returns_stdout()
    {
        var runner = new ProcessRunner();
        var result = await runner.RunAsync(
            CmdPath, "/c echo hello", TimeSpan.FromSeconds(10), elevate: false, CancellationToken.None);

        Assert.False(result.TimedOut);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("hello", result.StandardOutput, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RunAsync_timeout_kills_process()
    {
        var runner = new ProcessRunner();
        // ping waits ~1s per count; timeout fails immediately when stdout/stderr are redirected
        var result = await runner.RunAsync(
            CmdPath, "/c ping 127.0.0.1 -n 60 -w 1000", TimeSpan.FromMilliseconds(500), elevate: false, CancellationToken.None);

        Assert.True(result.TimedOut);
    }

    [Fact]
    public async Task RunAsync_reads_stdout_and_stderr_concurrently()
    {
        var runner = new ProcessRunner();
        // Write to stdout and stderr without deadlocking on large buffered output
        var result = await runner.RunAsync(
            CmdPath,
            "/c echo stdout-line & echo stderr-line 1>&2",
            TimeSpan.FromSeconds(10),
            elevate: false,
            CancellationToken.None);

        Assert.False(result.TimedOut);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("stdout-line", result.StandardOutput, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("stderr-line", result.StandardError, StringComparison.OrdinalIgnoreCase);
    }
}
