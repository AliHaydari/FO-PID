namespace FuPid.Core.Model;

public sealed record BindProbeResult(
    bool Succeeded,
    int NativeErrorCode,          // 0 | 10048 WSAEADDRINUSE | 10013 WSAEACCES
    string SocketErrorName,       // "Success" | "AddressAlreadyInUse" | "AccessDenied" | ...
    string Endpoint);             // "0.0.0.0:8283" | "[::]:8283" | "127.0.0.1:8283"
