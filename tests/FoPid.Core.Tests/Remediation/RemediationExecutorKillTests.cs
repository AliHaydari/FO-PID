using System.Diagnostics;
using System.Text;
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
    public void CloseProcess_never_forces_a_windowless_worker_when_only_asked_to_close()
    {
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add("Start-Sleep -Seconds 30");

        using var worker = Process.Start(start);
        Assert.NotNull(worker);
        try
        {
            var inspector = new ProcessInspector(new ServiceInspector());
            var runner = new ProcessRunner();
            var executor = new RemediationExecutor(runner, new NetshRunner(runner), new ElevationContext(), inspector);
            var target = inspector.Get(worker.Id);

            Assert.Equal(ProcessCloseOutcome.TargetChanged,
                executor.CloseProcess(target with { Name = "another-process" }, force: true));
            Assert.False(worker.HasExited);

            Assert.Equal(ProcessCloseOutcome.NoWindow, executor.CloseProcess(target, force: false));
            Assert.False(worker.HasExited);

            Assert.Equal(ProcessCloseOutcome.Exited, executor.CloseProcess(target, force: true));
            Assert.True(worker.WaitForExit(5000));
        }
        finally
        {
            if (!worker.HasExited)
            {
                try { worker.Kill(); } catch (InvalidOperationException) { }
            }
        }
    }

    [Fact]
    public async Task ExecuteAsync_kill_process_terminates_the_spawned_loopback_listener()
    {
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        const string script = """
            $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
            $listener.Start()
            [Console]::WriteLine($listener.LocalEndpoint.Port)
            Start-Sleep -Seconds 30
            """;
        foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand",
                     Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) })
            start.ArgumentList.Add(arg);

        using var worker = Process.Start(start);
        Assert.NotNull(worker);
        try
        {
            var ct = TestContext.Current.CancellationToken;
            var output = await worker.StandardOutput.ReadLineAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(10), ct);
            Assert.True(int.TryParse(output, out var port), $"Expected a loopback port, got '{output}'.");
            var inspector = new ProcessInspector(new ServiceInspector());
            var sockets = new SocketTableProvider();
            var owner = inspector.Get(worker.Id);
            var binding = Assert.Single(sockets.GetAll(), s => s.ProcessId == worker.Id
                && s.LocalPort == port && s.Protocol == PortProtocol.Tcp && s.State == TcpConnState.Listen);

            var executor = new RemediationExecutor(
                new ProcessRunner(),
                new NetshRunner(new ProcessRunner()),
                new ElevationContext(),
                inspector,
                socketTable: sockets);

            var option = new RemediationOption(
                "KILL_PROCESS",
                "Remediation.KillProcess.Title",
                "Remediation.KillProcess.Description",
                $"PID {worker.Id} ({owner.Name})",
                RequiresElevation: false,
                RequiresReboot: false,
                RemediationRisk.High,
                "Remediation.KillProcess.Confirm",
                []);

            var diagnosis = EmptyDiagnosis() with
            {
                Port = port, Verdict = PortVerdict.OccupiedByProcess, Processes = [owner], SocketOwners = [binding]
            };
            var result = await executor.ExecuteAsync(option, diagnosis, CancellationToken.None);

            Assert.True(result.Succeeded, result.Message);
            await worker.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(5), ct);
        }
        finally
        {
            if (!worker.HasExited)
            {
                try { worker.Kill(); } catch (InvalidOperationException) { }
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
