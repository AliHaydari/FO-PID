namespace FoPid.Core.Model;

public sealed record ExcludedPortRange(
    PortProtocol Protocol, bool IsIPv6,
    int StartPort, int EndPort,
    bool IsAdministered)          // the trailing '*' — user-created, therefore deletable
{
    public bool Contains(int port) => port >= StartPort && port <= EndPort;
    public int Count => EndPort - StartPort + 1;
}
