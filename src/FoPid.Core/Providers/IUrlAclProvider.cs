using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IUrlAclProvider
{
    Task<IReadOnlyList<UrlAclEntry>> GetAllAsync(CancellationToken ct);
}
