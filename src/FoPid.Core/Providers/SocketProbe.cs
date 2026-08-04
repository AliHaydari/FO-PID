using System.Net;
using System.Net.Sockets;
using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public sealed class SocketProbe : ISocketProbe
{
    public BindProbeResult Probe(int port, PortProtocol protocol, IPAddress address)
    {
        var endpoint = FormatEndpoint(address, port);

        try
        {
            using var socket = new Socket(
                address.AddressFamily,
                protocol == PortProtocol.Tcp ? SocketType.Stream : SocketType.Dgram,
                protocol == PortProtocol.Tcp ? ProtocolType.Tcp : ProtocolType.Udp);

            socket.ExclusiveAddressUse = true;

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
                socket.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, false);

            socket.Bind(new IPEndPoint(address, port));
            return new BindProbeResult(true, 0, "Success", endpoint);
        }
        catch (SocketException ex)
        {
            return new BindProbeResult(false, ex.ErrorCode, ex.SocketErrorCode.ToString(), endpoint);
        }
        catch (Exception ex)
        {
            return new BindProbeResult(false, -1, ex.GetType().Name, endpoint);
        }
    }

    public IReadOnlyList<BindProbeResult> ProbeAll(int port, PortProtocol protocol)
    {
        var results = new List<BindProbeResult>
        {
            Probe(port, protocol, IPAddress.Any)
        };

        if (Socket.OSSupportsIPv6)
            results.Add(Probe(port, protocol, IPAddress.IPv6Any));

        results.Add(Probe(port, protocol, IPAddress.Loopback));
        return results;
    }

    private static string FormatEndpoint(IPAddress address, int port)
    {
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return $"[{address}]:{port}";

        return $"{address}:{port}";
    }
}
