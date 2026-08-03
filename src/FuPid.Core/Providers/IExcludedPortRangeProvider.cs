using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface IExcludedPortRangeProvider
{
    Task<IReadOnlyList<ExcludedPortRange>> GetAllAsync(CancellationToken ct);
}
