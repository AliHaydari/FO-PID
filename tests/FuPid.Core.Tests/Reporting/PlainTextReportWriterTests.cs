using FuPid.Core.Model;
using FuPid.Core.Reporting;
using Xunit;

namespace FuPid.Core.Tests.Reporting;

public sealed class PlainTextReportWriterTests
{
    [Fact]
    public void Write_sample_diagnosis_produces_non_empty_text()
    {
        var diagnosis = new PortDiagnosis(
            8283,
            PortProtocol.Tcp,
            PortVerdict.OccupiedByProcess,
            DateTimeOffset.Parse("2026-08-03T12:00:00Z"),
            TimeSpan.FromMilliseconds(42),
            true,
            [
                new BindProbeResult(false, 10048, "AddressAlreadyInUse", "0.0.0.0:8283")
            ],
            [
                new SocketOwner(
                    PortProtocol.Tcp,
                    "0.0.0.0",
                    8283,
                    null,
                    0,
                    TcpConnState.Listen,
                    1234,
                    false)
            ],
            [
                new ProcessInfo(
                    1234,
                    "dotnet",
                    @"C:\apps\sample\dotnet.exe",
                    "dotnet run --urls http://localhost:8283",
                    @"DESKTOP\dev",
                    DateTime.UtcNow,
                    false,
                    "dotnet",
                    "Microsoft",
                    null,
                    false,
                    null,
                    false,
                    null,
                    [])
            ],
            [],
            [],
            [],
            [],
            false,
            new DynamicPortRange(PortProtocol.Tcp, false, 49152, 16384),
            true,
            [
                new RemediationOption(
                    "KILL_PROCESS",
                    "Remediation.KillProcess.Title",
                    "Remediation.KillProcess.Description",
                    "PID 1234 (dotnet)",
                    false,
                    false,
                    RemediationRisk.High,
                    "Remediation.KillProcess.Confirm",
                    ["taskkill /PID 1234"])
            ],
            [],
            []);

        var report = PlainTextReportWriter.Write(diagnosis);

        Assert.False(string.IsNullOrWhiteSpace(report));
        Assert.Contains("FU-PID Port Diagnosis Report", report);
        Assert.Contains("8283", report);
        Assert.Contains("OccupiedByProcess", report);
        Assert.Contains("dotnet", report);
        Assert.Contains("KILL_PROCESS", report);
    }
}
