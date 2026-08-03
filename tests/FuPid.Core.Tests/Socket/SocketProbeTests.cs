using System.Net;
using System.Net.Sockets;
using FuPid.Core.Model;
using FuPid.Core.Providers;
using Xunit;

namespace FuPid.Core.Tests.Socket;

public sealed class SocketProbeTests
{
    [Fact]
    public void ProbeAll_probes_any_ipv6_and_loopback_in_order()
    {
        var probe = new SocketProbe();
        var results = probe.ProbeAll(45001, PortProtocol.Tcp);

        Assert.True(results.Count >= 2);
        Assert.Contains("0.0.0.0:45001", results[0].Endpoint);
        Assert.Contains("127.0.0.1:45001", results[^1].Endpoint);

        if (System.Net.Sockets.Socket.OSSupportsIPv6)
            Assert.Equal(3, results.Count);
    }

    [Fact]
    public void Probe_succeeds_on_free_port()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var freePort = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var probe = new SocketProbe();
        var result = probe.Probe(freePort, PortProtocol.Tcp, IPAddress.Loopback);

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.NativeErrorCode);
        Assert.Equal("Success", result.SocketErrorName);
    }

    [Fact]
    public void Probe_detects_address_already_in_use()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var probe = new SocketProbe();
        var result = probe.Probe(port, PortProtocol.Tcp, IPAddress.Loopback);

        Assert.False(result.Succeeded);
        Assert.Equal(10048, result.NativeErrorCode);
        Assert.Equal("AddressAlreadyInUse", result.SocketErrorName);
    }
}
