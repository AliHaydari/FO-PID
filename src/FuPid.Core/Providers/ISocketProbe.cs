using System.Net;
using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface ISocketProbe
{
    BindProbeResult Probe(int port, PortProtocol protocol, IPAddress address);
    IReadOnlyList<BindProbeResult> ProbeAll(int port, PortProtocol protocol);
}
