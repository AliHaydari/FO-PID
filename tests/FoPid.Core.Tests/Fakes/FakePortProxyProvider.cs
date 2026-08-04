using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakePortProxyProvider : IPortProxyProvider
{
    public IReadOnlyList<PortProxyEntry> Entries { get; set; } = [];

    public Task<IReadOnlyList<PortProxyEntry>> GetAllAsync(CancellationToken ct) =>
        Task.FromResult(Entries);
}
