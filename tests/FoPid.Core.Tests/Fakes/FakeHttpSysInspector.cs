using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeHttpSysInspector : IHttpSysInspector
{
    public IReadOnlyList<HttpSysRegistration> Registrations { get; set; } = [];

    public Task<IReadOnlyList<HttpSysRegistration>> GetRegistrationsAsync(CancellationToken ct) =>
        Task.FromResult(Registrations);
}
