using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IFirewallInspector
{
    Task<FirewallInfo> InspectAsync(int port, PortProtocol protocol, CancellationToken ct, IReadOnlyCollection<string>? ownerPaths = null);
}
