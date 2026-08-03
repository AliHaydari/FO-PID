namespace FuPid.Core.Model;

public sealed record PortProxyEntry(
    string Kind,                  // "v4tov4" | "v4tov6" | "v6tov4" | "v6tov6"
    string ListenAddress, int ListenPort,
    string ConnectAddress, int ConnectPort);
