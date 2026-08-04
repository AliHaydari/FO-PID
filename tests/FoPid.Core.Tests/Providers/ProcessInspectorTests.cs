using FoPid.Core.Providers;
using Xunit;

namespace FoPid.Core.Tests.Providers;

public sealed class ProcessInspectorTests
{
    private readonly ProcessInspector _inspector = new(new ServiceInspector());

    [Fact]
    public void Get_current_process_resolves_path_command_line_and_elevation()
    {
        var pid = Environment.ProcessId;
        var info = _inspector.Get(pid);

        Assert.Equal(pid, info.ProcessId);
        Assert.False(string.IsNullOrWhiteSpace(info.Name));
        Assert.NotEqual("<exited>", info.Name);
        Assert.False(string.IsNullOrWhiteSpace(info.ExecutablePath));
        Assert.True(File.Exists(info.ExecutablePath));
        Assert.NotNull(info.CommandLine);
        Assert.NotEmpty(info.CommandLine);
        Assert.NotNull(info.IsElevated);
    }

    [Fact]
    public void GetMany_current_process_batch_returns_same_pid()
    {
        var pid = Environment.ProcessId;
        var results = _inspector.GetMany(new[] { pid, pid });

        Assert.Single(results);
        Assert.Equal(pid, results[0].ProcessId);
    }

    [Fact]
    public void Get_exited_pid_returns_minimal_record()
    {
        // PID 2 is reserved and never a live user process on Windows
        var info = _inspector.Get(2);

        Assert.Equal(2, info.ProcessId);
        Assert.Equal("<exited>", info.Name);
    }

    [Fact]
    public void Get_never_throws_for_invalid_pid()
    {
        var exception = Record.Exception(() => _inspector.Get(int.MaxValue));
        Assert.Null(exception);
    }
}
