using System.Net;
using System.Net.Sockets;
using System.Text;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class HttpHealthCheckTests : IDisposable
{
    private readonly DiagnosticTestHarness _data = new();
    private readonly TcpListener _server = new(IPAddress.Loopback, 0);
    private readonly PortCheckViewModel _vm;
    private readonly ProfilePort _target;

    public HttpHealthCheckTests()
    {
        _server.Start();
        var port = ((IPEndPoint)_server.LocalEndpoint).Port;
        _target = new ProfilePort
        {
            Port = port, ServiceName = "Orders", Expectation = PortExpectation.Listening,
            ExpectedProcess = "orders.dll", HttpHealthPath = "/health/ready"
        };
        _data.SocketTable.Sockets = [new(PortProtocol.Tcp, "127.0.0.1", port, null, 0, TcpConnState.Listen, 42, false)];
        _data.ProcessInspector.Processes[42] = _data.ProcessInspector.Get(42) with { Name = "dotnet", CommandLine = "dotnet orders.dll" };
        var settings = new InMemorySettingsStore();
        var lists = new EmptyPortLists();
        _vm = new(_data.CreateEngine(), null!, lists, settings, null!, new Localizer(settings), null!, lists, null!, null!);
        _vm.SelectedProfile = new() { Ports = [_target] };
    }

    public void Dispose() => _server.Stop();

    private async Task<ProfileResultRow> RespondAsync(int status, TcpListener? server = null)
    {
        server ??= _server;
        var check = _vm.CheckProfileCommand.ExecuteAsync(null);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        using var client = await server.AcceptTcpClientAsync(deadline.Token);
        var stream = client.GetStream();
        using var reader = new StreamReader(stream);
        Assert.Equal("GET /health/ready HTTP/1.1", await reader.ReadLineAsync(deadline.Token));
        var headers = new List<string>();
        while (await reader.ReadLineAsync(deadline.Token) is { Length: > 0 } header)
            headers.Add(header);
        Assert.Contains($"Host: localhost:{_target.Port}", headers);
        var reply = $"HTTP/1.1 {status} Test\r\nLocation: /other\r\nContent-Length: 0\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(reply), deadline.Token);
        await check.WaitAsync(deadline.Token);
        Assert.False(server.Pending());
        return Assert.Single(_vm.ProfileResults);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(299, true)]
    [InlineData(300, false)]
    [InlineData(302, false)]
    [InlineData(503, false)]
    public async Task Check_all_uses_local_get_and_only_accepts_2xx_without_following_redirects(int status, bool healthy)
    {
        var row = await RespondAsync(status);

        Assert.Equal(healthy ? PortHealth.Passed : PortHealth.Failed, row.Health);
        Assert.Equal(healthy ? "Healthy" : "Unhealthy", row.HealthText);
        Assert.Equal($"Must be listening · orders.dll{Environment.NewLine}HTTP /health/ready", row.ExpectedText);
        Assert.Equal("orders.dll · dotnet (PID 42)", row.Owner);
        Assert.Matches($@"^HTTP {status} · \d+ ms$", row.HttpText);
        Assert.Contains(row.HttpText, row.AccessibleName);
        Assert.Equal($"{row.HealthText} · {row.HttpText}", row.WatchResult);
        Assert.Equal(healthy ? InfoBarSeverity.Success : InfoBarSeverity.Error, _vm.ProfileSeverity);
        Assert.Equal(healthy ? "1/1 checks passed" : "0/1 checks passed", _vm.CompactProjectSummary);

        _vm.Loc.Language = AppLanguage.Persian;
        Assert.Equal(healthy ? "سالم" : "ناسالم", row.HealthText);
        Assert.EndsWith("میلی‌ثانیه", row.HttpText);
    }

    [Fact]
    public async Task Shared_port_checks_the_ipv6_listener_owned_by_the_expected_process()
    {
        if (!System.Net.Sockets.Socket.OSSupportsIPv6)
            return;

        using var ipv6 = new TcpListener(IPAddress.IPv6Loopback, 0);
        ipv6.Start();
        _target.Port = ((IPEndPoint)ipv6.LocalEndpoint).Port;
        _data.SocketTable.Sockets = [
            new(PortProtocol.Tcp, "0.0.0.0", _target.Port, null, 0, TcpConnState.Listen, 41, false),
            new(PortProtocol.Tcp, "::1", _target.Port, null, 0, TcpConnState.Listen, 42, true)
        ];
        _data.ProcessInspector.Processes[41] = _data.ProcessInspector.Get(41) with { Name = "other" };
        var row = await RespondAsync(200, ipv6);
        Assert.True(row.Passed);
    }

    [Fact]
    public async Task A_service_bound_only_to_a_network_interface_is_not_contacted()
    {
        _target.ExpectedProcess = "";
        _data.SocketTable.Sockets = [
            new(PortProtocol.Tcp, "192.0.2.1", _target.Port, null, 0, TcpConnState.Listen, 42, false)
        ];
        await _vm.CheckProfileCommand.ExecuteAsync(null);
        var row = Assert.Single(_vm.ProfileResults);
        Assert.True(row.Failed);
        Assert.Equal("No listener on localhost", row.HttpText);
        Assert.False(_server.Pending());
    }

    [Fact]
    public async Task Watch_compares_response_codes_even_when_health_and_owner_stay_the_same()
    {
        var first = await RespondAsync(503);
        var again = await RespondAsync(503);
        var different = await RespondAsync(500);
        var recovered = await RespondAsync(204);
        Assert.True(first.SameState(again));
        Assert.False(first.SameState(different));
        Assert.False(different.SameState(recovered));
        Assert.True(recovered.Passed);
    }

    [Fact]
    public async Task A_silent_listener_times_out_and_fails_readiness()
    {
        await _vm.CheckProfileCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        var row = Assert.Single(_vm.ProfileResults);
        Assert.True(_server.Pending());
        Assert.True(row.Failed);
        Assert.Matches(@"^HTTP timeout · \d+ ms$", row.HttpText);
        Assert.Equal(InfoBarSeverity.Error, _vm.ProfileSeverity);
    }

    [Fact]
    public async Task Switching_profile_during_http_request_cancels_the_check_without_publishing_a_timeout()
    {
        var check = _vm.CheckProfileCommand.ExecuteAsync(null);
        var ct = TestContext.Current.CancellationToken;
        using var client = await _server.AcceptTcpClientAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(8), ct);
        using var reader = new StreamReader(client.GetStream());
        Assert.Equal("GET /health/ready HTTP/1.1", await reader.ReadLineAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), ct));

        _vm.SelectedProfile = null;
        await check.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Empty(_vm.ProfileResults);
        Assert.False(_vm.IsProfileChecking);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Broken_responses_and_failed_tls_handshakes_are_unhealthy(bool https)
    {
        _target.HttpHealthUseHttps = https;
        var check = _vm.CheckProfileCommand.ExecuteAsync(null);
        var ct = TestContext.Current.CancellationToken;
        using var client = await _server.AcceptTcpClientAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(8), ct);
        var stream = client.GetStream();
        var buffer = new byte[4096];
        Assert.True(await stream.ReadAsync(buffer, ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), ct) > 0);
        await stream.WriteAsync("Invalid response\r\n\r\n"u8.ToArray(), ct);
        await check.WaitAsync(TimeSpan.FromSeconds(8), ct);

        var row = Assert.Single(_vm.ProfileResults);
        Assert.True(row.Failed);
        Assert.StartsWith(https ? "TLS connection failed · " : "No HTTP response · ", row.HttpText);
        Assert.EndsWith(https ? "HTTPS /health/ready" : "HTTP /health/ready", row.ExpectedText);
    }

    [Theory]
    [InlineData("health")]
    [InlineData("//localhost/health")]
    [InlineData("https://localhost/health")]
    [InlineData("/bad path")]
    [InlineData("/health?option=true")]
    [InlineData("/health#section")]
    [InlineData(@"/\localhost")]
    public async Task Invalid_saved_paths_fail_without_making_a_request(string path)
    {
        _target.HttpHealthPath = path;
        await _vm.CheckProfileCommand.ExecuteAsync(null);
        var row = Assert.Single(_vm.ProfileResults);
        Assert.True(row.Failed);
        Assert.Equal(_vm.Loc["HttpHealth.InvalidPath"], row.HttpText);
        Assert.False(_server.Pending());
    }

    [Theory]
    [InlineData("blank", PortHealth.Passed)]
    [InlineData("report", PortHealth.ReportOnly)]
    [InlineData("free", PortHealth.Failed)]
    [InlineData("udp", PortHealth.Passed)]
    [InlineData("absent", PortHealth.Failed)]
    [InlineData("wrong", PortHealth.Failed)]
    [InlineData("unknown", PortHealth.Unknown)]
    public async Task Only_a_configured_and_verified_tcp_listener_receives_a_request(string scenario, PortHealth expected)
    {
        switch (scenario)
        {
            case "blank": _target.HttpHealthPath = " "; break;
            case "report": _target.Expectation = PortExpectation.ReportOnly; break;
            case "free": _target.Expectation = PortExpectation.Free; break;
            case "udp":
                _target.Protocol = PortProtocol.Udp;
                _data.SocketTable.Sockets = [new(PortProtocol.Udp, "127.0.0.1", _target.Port, null, 0, TcpConnState.Unknown, 42, false)];
                break;
            case "absent": _data.SocketTable.Sockets = []; break;
            case "wrong": _target.ExpectedProcess = "other.dll"; break;
            case "unknown": _data.ProcessInspector.Processes.Clear(); break;
        }

        await _vm.CheckProfileCommand.ExecuteAsync(null);
        var row = Assert.Single(_vm.ProfileResults);
        Assert.Equal(expected, row.Health);
        Assert.Empty(row.HttpText);
        Assert.False(_server.Pending());
    }
}
