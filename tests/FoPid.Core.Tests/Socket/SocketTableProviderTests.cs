using FoPid.Core.Model;
using FoPid.Core.Providers;
using Xunit;

namespace FoPid.Core.Tests.Socket;

public sealed class SocketTableProviderTests
{
    [Fact]
    public void GetAll_returns_without_throwing()
    {
        var provider = new SocketTableProvider();
        var owners = provider.GetAll();

        Assert.NotNull(owners);
    }

    [Fact]
    public void GetAll_contains_at_least_one_listen_row()
    {
        var provider = new SocketTableProvider();
        var owners = provider.GetAll();

        Assert.Contains(owners, o =>
            o.State == TcpConnState.Listen ||
            o.Protocol == PortProtocol.Udp);
    }

    [Fact]
    public void GetAll_ports_are_in_valid_range()
    {
        var provider = new SocketTableProvider();
        var owners = provider.GetAll();

        Assert.All(owners, o =>
        {
            Assert.InRange(o.LocalPort, 1, 65535);
            if (o.RemotePort != 0)
                Assert.InRange(o.RemotePort, 1, 65535);
        });
    }
}
