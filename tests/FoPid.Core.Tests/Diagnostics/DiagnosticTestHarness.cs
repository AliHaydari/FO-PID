using FoPid.Core.Diagnostics;
using FoPid.Core.Platform;
using FoPid.Core.Providers;
using FoPid.Core.Tests.Fakes;

namespace FoPid.Core.Tests.Diagnostics;

internal sealed class DiagnosticTestHarness
{
    public FakeSocketProbe Probe { get; } = new();
    public FakeSocketTableProvider SocketTable { get; } = new();
    public FakeExcludedPortRangeProvider Exclusions { get; } = new();
    public FakeDynamicPortRangeProvider DynamicRanges { get; } = new();
    public FakeReservedPortsProvider ReservedPorts { get; } = new();
    public FakeHttpSysInspector HttpSys { get; } = new();
    public FakeUrlAclProvider UrlAcls { get; } = new();
    public FakePortProxyProvider PortProxies { get; } = new();
    public FakeProcessInspector ProcessInspector { get; } = new();
    public FakeFirewallInspector Firewall { get; } = new();
    public FakeContainerOwnerResolver Owners { get; } = new();
    public bool IsElevated { get; set; } = true;

    public PortDiagnosticEngine CreateEngine() =>
        new(
            Probe,
            SocketTable,
            Exclusions,
            DynamicRanges,
            ReservedPorts,
            HttpSys,
            UrlAcls,
            PortProxies,
            ProcessInspector,
            Firewall,
            Owners,
            new FakeElevationContext(IsElevated),
            new RemediationPlanner(),
            new SystemHealthChecker());

    private sealed class FakeElevationContext : IElevationContext
    {
        public FakeElevationContext(bool isElevated) => IsElevated = isElevated;
        public bool IsElevated { get; }
        public bool TryRelaunchElevated(string? argumentsToPreserve) => false;
    }
}
