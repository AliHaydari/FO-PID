using FoPid.Core.Model;

namespace FoPid.App.Services;

public sealed class FavoritePort
{
    public int Port { get; set; }

    public PortProtocol Protocol { get; set; } = PortProtocol.Tcp;

    public string Label { get; set; } = string.Empty;
}
