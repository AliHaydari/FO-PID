using FuPid.Core.Model;
using FuPid.Core.Parsing;
using FuPid.Core.Platform;

namespace FuPid.Core.Providers;

public sealed class ExcludedPortRangeProvider : IExcludedPortRangeProvider
{
    private static readonly TimeSpan NetshTimeout = TimeSpan.FromSeconds(5);

    private readonly INetshRunner _netsh;

    public ExcludedPortRangeProvider(INetshRunner netsh) => _netsh = netsh;

    public async Task<IReadOnlyList<ExcludedPortRange>> GetAllAsync(CancellationToken ct)
    {
        var tasks = new[]
        {
            RunAsync("interface ipv4 show excludedportrange protocol=tcp", PortProtocol.Tcp, false, ct),
            RunAsync("interface ipv4 show excludedportrange protocol=udp", PortProtocol.Udp, false, ct),
            RunAsync("interface ipv6 show excludedportrange protocol=tcp", PortProtocol.Tcp, true, ct),
            RunAsync("interface ipv6 show excludedportrange protocol=udp", PortProtocol.Udp, true, ct),
        };

        var results = await Task.WhenAll(tasks);
        return results.SelectMany(r => r).ToList();
    }

    private async Task<IReadOnlyList<ExcludedPortRange>> RunAsync(
        string arguments, PortProtocol protocol, bool isIPv6, CancellationToken ct)
    {
        var result = await _netsh.RunAsync(arguments, NetshTimeout, elevate: false, ct);
        return ExcludedPortRangeParser.Parse(result.StandardOutput, protocol, isIPv6);
    }
}
