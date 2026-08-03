using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface IPortProxyProvider
{
    Task<IReadOnlyList<PortProxyEntry>> GetAllAsync(CancellationToken ct);
}
