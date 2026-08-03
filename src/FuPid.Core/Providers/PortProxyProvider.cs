using FuPid.Core.Model;
using FuPid.Core.Parsing;
using FuPid.Core.Platform;

namespace FuPid.Core.Providers;

public sealed class PortProxyProvider : IPortProxyProvider
{
    private static readonly TimeSpan NetshTimeout = TimeSpan.FromSeconds(5);

    private readonly INetshRunner _netsh;

    public PortProxyProvider(INetshRunner netsh) => _netsh = netsh;

    public async Task<IReadOnlyList<PortProxyEntry>> GetAllAsync(CancellationToken ct)
    {
        var result = await _netsh.RunAsync(
            "interface portproxy show all",
            NetshTimeout,
            elevate: false,
            ct);
        return PortProxyParser.Parse(result.StandardOutput);
    }
}
