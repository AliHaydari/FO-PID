using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Diagnostics;

public interface IFreePortFinder
{
    Task<IReadOnlyList<int>> FindNearestAsync(int port, PortProtocol protocol, int count = 5, bool avoidDynamicRange = true, CancellationToken ct = default);
}

public sealed class FreePortFinder(
    ISocketTableProvider sockets,
    IExcludedPortRangeProvider excluded,
    IDynamicPortRangeProvider dynamicRanges,
    IReservedPortsProvider reserved,
    IPortProxyProvider portProxies,
    ISocketProbe probe) : IFreePortFinder
{
    public async Task<IReadOnlyList<int>> FindNearestAsync(int port, PortProtocol protocol, int count = 5, bool avoidDynamicRange = true, CancellationToken ct = default)
    {
        var bound = sockets.GetAll().Where(s => s.Protocol == protocol && !s.IsTimeWait()).Select(s => s.LocalPort).ToHashSet();
        var exclusions = (await excluded.GetAllAsync(ct).ConfigureAwait(false))
            .Where(r => r.Protocol == protocol).ToList();
        var dynamic = avoidDynamicRange
            ? (await dynamicRanges.GetAllAsync(ct).ConfigureAwait(false))
                .Where(r => r.Protocol == protocol).ToList()
            : [];
        var reservedRanges = reserved.GetReservedRanges();
        // portproxy is TCP-only
        var proxied = protocol == PortProtocol.Tcp
            ? (await portProxies.GetAllAsync(ct).ConfigureAwait(false)).Select(p => p.ListenPort).ToHashSet()
            : [];

        bool IsFree(int p) =>
            IsFreeInTables(p) && probe.ProbeAll(p, protocol).All(r => r.Succeeded);

        bool IsFreeInTables(int p) =>
            p is >= 1 and <= 65535
            && !bound.Contains(p)
            && !proxied.Contains(p)
            && !exclusions.Any(r => r.Contains(p))
            && !dynamic.Any(r => r.Contains(p))
            && !reservedRanges.Any(r => p >= r.Start && p <= r.End);

        var result = new List<int>();
        for (var delta = 0; result.Count < count && (port - delta >= 1 || port + delta <= 65535); delta++)
        {
            if (IsFree(port - delta) && result.Count < count)
                result.Add(port - delta);
            if (delta > 0 && IsFree(port + delta) && result.Count < count)
                result.Add(port + delta);
        }

        return result;
    }
}
