using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface IDynamicPortRangeProvider
{
    Task<IReadOnlyList<DynamicPortRange>> GetAllAsync(CancellationToken ct);
}
