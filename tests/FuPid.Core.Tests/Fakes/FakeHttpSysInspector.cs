using FuPid.Core.Model;
using FuPid.Core.Providers;

namespace FuPid.Core.Tests.Fakes;

public sealed class FakeHttpSysInspector : IHttpSysInspector
{
    public IReadOnlyList<HttpSysRegistration> Registrations { get; set; } = [];

    public Task<IReadOnlyList<HttpSysRegistration>> GetRegistrationsAsync(CancellationToken ct) =>
        Task.FromResult(Registrations);
}
