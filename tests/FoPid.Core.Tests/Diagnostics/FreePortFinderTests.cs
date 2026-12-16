using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Fakes;
using Xunit;

namespace FoPid.Core.Tests.Diagnostics;

public sealed class FreePortFinderTests
{
    private readonly FakeSocketTableProvider _sockets = new();
    private readonly FakeExcludedPortRangeProvider _excluded = new();
    private readonly FakeDynamicPortRangeProvider _dynamic = new();
    private readonly FakeReservedPortsProvider _reserved = new();
    private readonly FakePortProxyProvider _proxies = new();
    private readonly FakeSocketProbe _probe = new();

    private FreePortFinder Create() => new(_sockets, _excluded, _dynamic, _reserved, _proxies, _probe);

    private static SocketOwner Listener(int port) =>
        new(PortProtocol.Tcp, "0.0.0.0", port, null, 0, TcpConnState.Listen, 1, false);

    [Fact]
    public async Task Time_wait_port_is_suggested_only_if_bind_succeeds()
    {
        _sockets.Sockets = [Listener(8000) with { State = TcpConnState.TimeWait, ProcessId = 0 }];
        var finder = Create();
        Assert.Equal([8000], await finder.FindNearestAsync(8000, PortProtocol.Tcp, 1, ct: TestContext.Current.CancellationToken));
        _probe.FailingPorts.Add(8000);
        Assert.Equal([7999], await finder.FindNearestAsync(8000, PortProtocol.Tcp, 1, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Alternates_around_start_port()
    {
        Assert.Equal([8000, 7999, 8001], await Create().FindNearestAsync(8000, PortProtocol.Tcp, 3, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Skips_bound_excluded_reserved_and_proxied()
    {
        _sockets.Sockets = [Listener(8000)];
        _excluded.Ranges = [new ExcludedPortRange(PortProtocol.Tcp, false, 7999, 7999, false)];
        _reserved.Ranges = [(8001, 8001)];
        _proxies.Entries = [new PortProxyEntry("v4tov4", "0.0.0.0", 7998, "127.0.0.1", 1)];
        Assert.Equal([8002, 7997], await Create().FindNearestAsync(8000, PortProtocol.Tcp, 2, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Skips_ports_that_fail_the_bind_probe()
    {
        _probe.FailingPorts.Add(8000);
        Assert.Equal([7999, 8001], await Create().FindNearestAsync(8000, PortProtocol.Tcp, 2, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Udp_search_ignores_portproxy_listen_ports()
    {
        _proxies.Entries = [new PortProxyEntry("v4tov4", "0.0.0.0", 8000, "127.0.0.1", 1)];
        Assert.Equal([8000], await Create().FindNearestAsync(8000, PortProtocol.Udp, 1, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Skips_dynamic_range_only_when_requested()
    {
        _dynamic.Ranges = [new DynamicPortRange(PortProtocol.Tcp, false, 49152, 16384)];
        var finder = Create();
        Assert.DoesNotContain(await finder.FindNearestAsync(49152, PortProtocol.Tcp, 5, ct: TestContext.Current.CancellationToken), p => p >= 49152);
        Assert.Contains(49152, await finder.FindNearestAsync(49152, PortProtocol.Tcp, 5, false, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Clamps_at_port_range_limits()
    {
        Assert.Equal([1, 2, 3], await Create().FindNearestAsync(1, PortProtocol.Tcp, 3, ct: TestContext.Current.CancellationToken));
        Assert.Equal([65535, 65534], await Create().FindNearestAsync(65535, PortProtocol.Tcp, 2, ct: TestContext.Current.CancellationToken));
    }
}
