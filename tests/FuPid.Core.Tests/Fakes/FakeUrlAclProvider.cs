using FuPid.Core.Model;
using FuPid.Core.Providers;

namespace FuPid.Core.Tests.Fakes;

public sealed class FakeUrlAclProvider : IUrlAclProvider
{
    public IReadOnlyList<UrlAclEntry> Entries { get; set; } = [];

    public Task<IReadOnlyList<UrlAclEntry>> GetAllAsync(CancellationToken ct) =>
        Task.FromResult(Entries);
}
