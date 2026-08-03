namespace FuPid.Core.Model;

public sealed record DynamicPortRange(
    PortProtocol Protocol, bool IsIPv6, int StartPort, int NumberOfPorts)
{
    public int EndPort => StartPort + NumberOfPorts - 1;
    public bool Contains(int port) => port >= StartPort && port <= EndPort;
    public bool IsWindowsDefault => StartPort == 49152 && NumberOfPorts == 16384;
}
