using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface IHttpSysInspector
{
    Task<IReadOnlyList<HttpSysRegistration>> GetRegistrationsAsync(CancellationToken ct);
}
