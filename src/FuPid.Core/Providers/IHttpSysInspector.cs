using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface IHttpSysInspector
{
    Task<IReadOnlyList<HttpSysRegistration>> GetRegistrationsAsync(CancellationToken ct);
}
