using FuPid.Core.Model;

namespace FuPid.App.Services;

public sealed class PortCheckNavigationState
{
    private int? _port;
    private PortProtocol? _protocol;

    public void Set(int port, PortProtocol protocol)
    {
        _port = port;
        _protocol = protocol;
    }

    public bool TryConsume(out int port, out PortProtocol protocol)
    {
        if (_port is null || _protocol is null)
        {
            port = 0;
            protocol = PortProtocol.Tcp;
            return false;
        }

        port = _port.Value;
        protocol = _protocol.Value;
        _port = null;
        _protocol = null;
        return true;
    }
}
