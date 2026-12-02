using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeFirewallInspector : IFirewallInspector
{
    public FirewallInfo Info { get; set; } = new(FirewallStatus.Allowed, "Private", false, [], null);

    public Task<FirewallInfo> InspectAsync(int port, PortProtocol protocol, CancellationToken ct, IReadOnlyCollection<string>? ownerPaths = null) =>
        Task.FromResult(Info);
}
