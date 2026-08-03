using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface IUrlAclProvider
{
    Task<IReadOnlyList<UrlAclEntry>> GetAllAsync(CancellationToken ct);
}
