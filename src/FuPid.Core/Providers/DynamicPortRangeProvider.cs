using FuPid.Core.Model;
using FuPid.Core.Parsing;
using FuPid.Core.Platform;

namespace FuPid.Core.Providers;

public sealed class DynamicPortRangeProvider : IDynamicPortRangeProvider
{
    private static readonly TimeSpan NetshTimeout = TimeSpan.FromSeconds(5);

    private readonly INetshRunner _netsh;

    public DynamicPortRangeProvider(INetshRunner netsh) => _netsh = netsh;

    public async Task<IReadOnlyList<DynamicPortRange>> GetAllAsync(CancellationToken ct)
    {
        var tasks = new[]
        {
            RunAsync("int ipv4 show dynamicport tcp", PortProtocol.Tcp, false, ct),
            RunAsync("int ipv4 show dynamicport udp", PortProtocol.Udp, false, ct),
            RunAsync("int ipv6 show dynamicport tcp", PortProtocol.Tcp, true, ct),
            RunAsync("int ipv6 show dynamicport udp", PortProtocol.Udp, true, ct),
        };

        var results = await Task.WhenAll(tasks);
        return results.Where(r => r is not null).Cast<DynamicPortRange>().ToList();
    }

    private async Task<DynamicPortRange?> RunAsync(
        string arguments, PortProtocol protocol, bool isIPv6, CancellationToken ct)
    {
        var result = await _netsh.RunAsync(arguments, NetshTimeout, elevate: false, ct);
        return DynamicPortRangeParser.Parse(result.StandardOutput, protocol, isIPv6);
    }
}
