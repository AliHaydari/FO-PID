using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IDynamicPortRangeProvider
{
    Task<IReadOnlyList<DynamicPortRange>> GetAllAsync(CancellationToken ct);
}
