using System.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Platform;
using FoPid.Core.Providers;
using FoPid.Core.Remediation;
using Xunit;

namespace FoPid.Core.Tests.Remediation;

[Trait("Category", "Integration")]
public sealed class RemediationExecutorKillTests
{
    [Fact]
    public async Task ExecuteAsync_kill_process_terminates_spawned_notepad()
    {
        using var notepad = Process.Start(new ProcessStartInfo
        {
            FileName = "notepad.exe",
            UseShellExecute = true,
        });

        Assert.NotNull(notepad);
        try
        {
            notepad.Refresh();
            Assert.False(notepad.HasExited);

            var executor = new RemediationExecutor(
                new ProcessRunner(),
                new NetshRunner(new ProcessRunner()),
                new ElevationContext(),
                new ProcessInspector(new ServiceInspector()));

            var option = new RemediationOption(
                "KILL_PROCESS",
                "Remediation.KillProcess.Title",
                "Remediation.KillProcess.Description",
                $"PID {notepad.Id} (notepad)",
                RequiresElevation: false,
                RequiresReboot: false,
                RemediationRisk.High,
                "Remediation.KillProcess.Confirm",
                [$"taskkill /PID {notepad.Id}"]);

            var result = await executor.ExecuteAsync(option, EmptyDiagnosis(), CancellationToken.None);

            Assert.True(result.Succeeded, result.Message);
            notepad.Refresh();
            Assert.True(notepad.HasExited);
        }
        finally
        {
            if (!notepad.HasExited)
            {
                try { notepad.Kill(entireProcessTree: true); } catch { }
            }
        }
    }

    private static PortDiagnosis EmptyDiagnosis() =>
        new(
            8283,
            PortProtocol.Tcp,
            PortVerdict.Free,
            DateTimeOffset.UtcNow,
            TimeSpan.Zero,
            true,
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            false,
            null,
            false,
            [],
            [],
            []);
}
