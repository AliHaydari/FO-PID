using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IContainerOwnerResolver
{
    Task<IReadOnlyList<OwnerHint>> ResolveAsync(
        int port, PortProtocol protocol, IReadOnlyList<string> ownerProcessNames, CancellationToken ct);
}
