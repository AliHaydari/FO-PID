using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeDynamicPortRangeProvider : IDynamicPortRangeProvider
{
    public IReadOnlyList<DynamicPortRange> Ranges { get; set; } = [];

    public Task<IReadOnlyList<DynamicPortRange>> GetAllAsync(CancellationToken ct) =>
        Task.FromResult(Ranges);
}
