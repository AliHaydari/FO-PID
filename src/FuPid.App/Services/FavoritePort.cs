using FuPid.Core.Model;

namespace FuPid.App.Services;

public sealed class FavoritePort
{
    public int Port { get; set; }

    public PortProtocol Protocol { get; set; } = PortProtocol.Tcp;

    public string Label { get; set; } = string.Empty;
}
