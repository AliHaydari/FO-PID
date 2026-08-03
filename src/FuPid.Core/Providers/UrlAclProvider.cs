using FuPid.Core.Model;
using FuPid.Core.Parsing;
using FuPid.Core.Platform;

namespace FuPid.Core.Providers;

public sealed class UrlAclProvider : IUrlAclProvider
{
    private static readonly TimeSpan NetshTimeout = TimeSpan.FromSeconds(5);

    private readonly INetshRunner _netsh;

    public UrlAclProvider(INetshRunner netsh) => _netsh = netsh;

    public async Task<IReadOnlyList<UrlAclEntry>> GetAllAsync(CancellationToken ct)
    {
        var result = await _netsh.RunAsync("http show urlacl", NetshTimeout, elevate: false, ct);
        return UrlAclParser.Parse(result.StandardOutput);
    }
}
