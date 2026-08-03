using FuPid.Core.Model;
using FuPid.Core.Providers;

namespace FuPid.Core.Tests.Fakes;

public sealed class FakeDynamicPortRangeProvider : IDynamicPortRangeProvider
{
    public IReadOnlyList<DynamicPortRange> Ranges { get; set; } = [];

    public Task<IReadOnlyList<DynamicPortRange>> GetAllAsync(CancellationToken ct) =>
        Task.FromResult(Ranges);
}
