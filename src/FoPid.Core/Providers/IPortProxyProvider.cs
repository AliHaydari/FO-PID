using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IPortProxyProvider
{
    Task<IReadOnlyList<PortProxyEntry>> GetAllAsync(CancellationToken ct);
}
