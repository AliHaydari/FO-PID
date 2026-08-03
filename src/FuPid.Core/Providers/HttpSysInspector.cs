using FuPid.Core.Model;
using FuPid.Core.Parsing;
using FuPid.Core.Platform;

namespace FuPid.Core.Providers;

public sealed class HttpSysInspector : IHttpSysInspector
{
    private static readonly TimeSpan NetshTimeout = TimeSpan.FromSeconds(5);

    private readonly INetshRunner _netsh;

    public HttpSysInspector(INetshRunner netsh) => _netsh = netsh;

    public async Task<IReadOnlyList<HttpSysRegistration>> GetRegistrationsAsync(CancellationToken ct)
    {
        var result = await _netsh.RunAsync(
            "http show servicestate view=requestq",
            NetshTimeout,
            elevate: false,
            ct);
        return HttpSysStateParser.Parse(result.StandardOutput);
    }
}
