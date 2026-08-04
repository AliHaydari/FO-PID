using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeUrlAclProvider : IUrlAclProvider
{
    public IReadOnlyList<UrlAclEntry> Entries { get; set; } = [];

    public Task<IReadOnlyList<UrlAclEntry>> GetAllAsync(CancellationToken ct) =>
        Task.FromResult(Entries);
}
