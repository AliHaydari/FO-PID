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

    private FreePortFinder Create() => new(_sockets, _excluded, _dynamic, _reserved, _proxies);

    private static SocketOwner Listener(int port) =>
        new(PortProtocol.Tcp, "0.0.0.0", port, null, 0, TcpConnState.Listen, 1, false);

    [Fact]
    public void Alternates_around_start_port()
    {
        Assert.Equal([8000, 7999, 8001], Create().FindNearestAsync(8000, PortProtocol.Tcp, 3).Result);
    }

    [Fact]
    public void Skips_bound_excluded_reserved_and_proxied()
    {
        _sockets.Sockets = [Listener(8000)];
        _excluded.Ranges = [new ExcludedPortRange(PortProtocol.Tcp, false, 7999, 7999, false)];
        _reserved.Ranges = [(8001, 8001)];
        _proxies.Entries = [new PortProxyEntry("v4tov4", "0.0.0.0", 7998, "127.0.0.1", 1)];
        Assert.Equal([8002, 7997], Create().FindNearestAsync(8000, PortProtocol.Tcp, 2).Result);
    }

   
    [Fact]
    public void Skips_dynamic_range_only_when_requested()
    {
        _dynamic.Ranges = [new DynamicPortRange(PortProtocol.Tcp, false, 49152, 16384)];
        var finder = Create();
        Assert.DoesNotContain(finder.FindNearestAsync(49152, PortProtocol.Tcp, 5).Result, p => p >= 49152);
        Assert.Contains(49152, finder.FindNearestAsync(49152, PortProtocol.Tcp, 5, false).Result);
    }

    [Fact]
    public void Clamps_at_port_range_limits()
    {
        Assert.Equal([1, 2, 3], Create().FindNearestAsync(1, PortProtocol.Tcp, 3).Result);
        Assert.Equal([65535, 65534], Create().FindNearestAsync(65535, PortProtocol.Tcp, 2).Result);
    }
}
