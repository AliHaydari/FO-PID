using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IExcludedPortRangeProvider
{
    Task<IReadOnlyList<ExcludedPortRange>> GetAllAsync(CancellationToken ct);
}
