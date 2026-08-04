using FoPid.Core.Remediation;
using Xunit;

namespace FoPid.Core.Tests.Safety;

public sealed class ProtectedProcessesTests
{
    [Fact]
    public void IsHardBlocked_system_pid4_returns_true()
    {
        var blocked = ProtectedProcesses.IsHardBlocked(4, "System", out var reason);

        Assert.True(blocked);
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Fact]
    public void IsHardBlocked_arbitrary_dotnet_pid_returns_false()
    {
        var blocked = ProtectedProcesses.IsHardBlocked(12345, "dotnet", out var reason);

        Assert.False(blocked);
        Assert.Equal(string.Empty, reason);
    }

    [Theory]
    [InlineData("svchost", true)]
    [InlineData("explorer", true)]
    [InlineData("notepad", false)]
    public void IsWarned_matches_soft_warn_list(string name, bool expected)
    {
        Assert.Equal(expected, ProtectedProcesses.IsWarned(name));
    }

    [Theory]
    [InlineData("lsass")]
    [InlineData("csrss")]
    [InlineData("dwm")]
    public void IsHardBlocked_blocked_names_return_true(string name)
    {
        Assert.True(ProtectedProcesses.IsHardBlocked(99999, name, out _));
    }
}
