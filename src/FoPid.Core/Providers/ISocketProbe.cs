using System.Net;
using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface ISocketProbe
{
    BindProbeResult Probe(int port, PortProtocol protocol, IPAddress address);
    IReadOnlyList<BindProbeResult> ProbeAll(int port, PortProtocol protocol);
}
