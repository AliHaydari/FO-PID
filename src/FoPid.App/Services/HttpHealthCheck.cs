using System.Diagnostics;
using System.Net.Http;
using FoPid.Core.Model;

namespace FoPid.App.Services;

internal sealed record HttpHealthResult(int? StatusCode, long? ElapsedMs, string? ErrorKey = null)
{
    public bool Healthy => StatusCode is >= 200 and < 300;
}

internal static class HttpHealthCheck
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        // A new listener may have taken over the port since the previous watch round.
        PooledConnectionLifetime = TimeSpan.Zero
    }) { Timeout = TimeSpan.FromSeconds(3) };

    public static bool Enabled(ProfilePort port) => port.Protocol == PortProtocol.Tcp &&
        port.Expectation == PortExpectation.Listening && !string.IsNullOrWhiteSpace(port.HttpHealthPath);

    public static bool ValidPath(string path) => path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal)
        && path.IndexOfAny(['\\', '?', '#']) < 0 && !path.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
        && Uri.IsWellFormedUriString(path, UriKind.Relative);

    public static async Task<HttpHealthResult> CheckAsync(
        ProfilePort port, IEnumerable<SocketOwner> listeners, CancellationToken ct)
    {
        var path = port.HttpHealthPath.Trim();
        if (!ValidPath(path) || port.Port is < 1 or > 65535)
            return new(null, null, "HttpHealth.InvalidPath");

        // Avoid spending most of the timeout trying IPv6 first for an IPv4-only listener.
        var host = listeners.Any(s => s.LocalAddress is "127.0.0.1" or "0.0.0.0") ? "127.0.0.1"
            : listeners.Any(s => s.LocalAddress is "::1" or "::") ? "[::1]" : null;
        if (host is null)
            return new(null, null, "HttpHealth.NoLoopback");
        var scheme = port.HttpHealthUseHttps ? "https" : "http";
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{scheme}://{host}:{port.Port}{path}");
        request.Headers.Host = $"localhost:{port.Port}";
        var timer = Stopwatch.StartNew();
        try
        {
            using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            return new((int)response.StatusCode, timer.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(null, timer.ElapsedMilliseconds, "HttpHealth.Timeout");
        }
        catch (HttpRequestException ex)
        {
            ct.ThrowIfCancellationRequested();
            return new(null, timer.ElapsedMilliseconds, ex.HttpRequestError == HttpRequestError.SecureConnectionError
                ? "HttpHealth.TlsFailed" : "HttpHealth.NoResponse");
        }
    }
}
