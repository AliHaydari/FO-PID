using FoPid.Core.Platform;
using Xunit;

namespace FoPid.Core.Tests.Platform;

[Trait("Category", "Integration")]
public sealed class NetshRunnerPlatformTests
{
    [Fact]
    public async Task RunAsync_dynamicport_tcp_returns_nonempty_output()
    {
        var runner = new NetshRunner(new ProcessRunner());
        var result = await runner.RunAsync(
            "int ipv4 show dynamicport tcp",
            TimeSpan.FromSeconds(30),
            elevate: false,
            CancellationToken.None);

        Assert.False(result.TimedOut);
        Assert.Equal(0, result.ExitCode);
        Assert.False(string.IsNullOrWhiteSpace(result.StandardOutput));
    }

    [Fact]
    public void NetshPath_uses_system_directory()
    {
        var expected = Path.Combine(Environment.SystemDirectory, "netsh.exe");
        Assert.Equal(expected, NetshRunner.NetshPath);
    }
}
