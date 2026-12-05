using FoPid.App.ViewModels;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class PortCheckTargetTests
{
    private static Task<PortDiagnosis> Diagnose(int port, PortProtocol protocol) =>
        new DiagnosticTestHarness().CreateEngine().DiagnoseAsync(port, protocol, CancellationToken.None);

    [Fact]
    public async Task Same_port_and_protocol_is_same_target() =>
        Assert.True(PortCheckViewModel.IsSameTarget(await Diagnose(8081, PortProtocol.Tcp), 8081, PortProtocol.Tcp));

    [Fact]
    public async Task Different_port_protocol_or_missing_diagnosis_is_not_same_target()
    {
        var tcp8081 = await Diagnose(8081, PortProtocol.Tcp);

        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, 135, PortProtocol.Tcp));
        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, 8081, PortProtocol.Udp));
        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, double.NaN, PortProtocol.Tcp));
        Assert.False(PortCheckViewModel.IsSameTarget(null, 8081, PortProtocol.Tcp));
    }
}
