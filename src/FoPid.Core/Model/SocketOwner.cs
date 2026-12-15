namespace FoPid.Core.Model;

public sealed record SocketOwner(
    PortProtocol Protocol,
    string LocalAddress,
    int LocalPort,
    string? RemoteAddress,        // null for UDP and listeners
    int RemotePort,
    TcpConnState State,           // Listen for UDP rows
    int ProcessId,
    bool IsIPv6)
{
    public bool IsTimeWait() => Protocol == PortProtocol.Tcp && State == TcpConnState.TimeWait;
}
