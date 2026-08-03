using FuPid.Core.Model;
using FuPid.Core.Providers;

namespace FuPid.Core.Tests.Fakes;

public sealed class FakeExcludedPortRangeProvider : IExcludedPortRangeProvider
{
    public IReadOnlyList<ExcludedPortRange> Ranges { get; set; } = [];
    public Exception? ThrowOnGet { get; set; }

    public Task<IReadOnlyList<ExcludedPortRange>> GetAllAsync(CancellationToken ct)
    {
        if (ThrowOnGet is not null)
            throw ThrowOnGet;
        return Task.FromResult(Ranges);
    }
}
