using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeContainerOwnerResolver : IContainerOwnerResolver
{
    public IReadOnlyList<OwnerHint> Hints { get; set; } = [];

    public Task<IReadOnlyList<OwnerHint>> ResolveAsync(
        int port, PortProtocol protocol, IReadOnlyList<string> ownerProcessNames, CancellationToken ct) =>
        Task.FromResult(Hints);
}
