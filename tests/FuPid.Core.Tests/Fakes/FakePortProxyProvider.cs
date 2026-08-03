using FuPid.Core.Model;
using FuPid.Core.Providers;

namespace FuPid.Core.Tests.Fakes;

public sealed class FakePortProxyProvider : IPortProxyProvider
{
    public IReadOnlyList<PortProxyEntry> Entries { get; set; } = [];

    public Task<IReadOnlyList<PortProxyEntry>> GetAllAsync(CancellationToken ct) =>
        Task.FromResult(Entries);
}
