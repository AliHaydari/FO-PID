using System.Net;
using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeSocketProbe : ISocketProbe
{
    public IReadOnlyList<BindProbeResult> ProbeAllResults { get; set; } = [];

    public HashSet<int> FailingPorts { get; } = [];

    public BindProbeResult Probe(int port, PortProtocol protocol, IPAddress address) =>
        ProbeAll(port, protocol).FirstOrDefault()
        ?? new BindProbeResult(true, 0, "Success", $"{address}:{port}");

    public IReadOnlyList<BindProbeResult> ProbeAll(int port, PortProtocol protocol) =>
        FailingPorts.Contains(port) ? [new BindProbeResult(false, 10048, "AddressAlreadyInUse", $"0.0.0.0:{port}")] :
        ProbeAllResults.Count > 0 ? ProbeAllResults : [
            new BindProbeResult(true, 0, "Success", $"0.0.0.0:{port}"),
            new BindProbeResult(true, 0, "Success", $"[::]:{port}"),
            new BindProbeResult(true, 0, "Success", $"127.0.0.1:{port}")
        ];
}
