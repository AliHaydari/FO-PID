using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Model;
using FoPid.Core.Providers;
using FoPid.Core.Tests.Fakes;
using FoPid.Core.Tests.Providers;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class ContainerDashboardTests
{
    private readonly ContainerCommands _commands = new()
    {
        Docker = """
            ab123|cart-api-1|registry/orders:1|0.0.0.0:8080->80/tcp|orders|cart
            cd456|cache|redis:7|127.0.0.1:6380->6379/tcp||
            """,
        Distros = "Ubuntu\ndocker-desktop"
    };
    private readonly PortCheckNavigationState _navigation = new();
    private readonly InMemorySettingsStore _settings = new();
    private readonly ShellViewModel _shell;
    private readonly ContainerDashboardViewModel _vm;

    public ContainerDashboardTests()
    {
        _commands.Linux["Ubuntu"] = """udp UNCONN 0 0 *:5353 *:* users:(("dns",pid=620,fd=8))""";
        var loc = new Localizer(_settings);
        _shell = new(loc, null!, null!, _navigation, _settings, null!, null!, new(null!, null!, null!, loc));
        _vm = new(new ContainerPortReader(_commands, new FakeSocketTableProvider(), new FakeProcessInspector()), loc, _shell);
    }

    [Fact]
    public async Task Dashboard_shows_source_totals_and_copies_mapping_without_losing_service_or_protocol()
    {
        Assert.False(_vm.IsEmpty);
        await _vm.RefreshCommand.ExecuteAsync(null);

        Assert.Equal("Running containers  2   ·   Published ports  2", _vm.DockerStatus);
        Assert.Equal("Running distros  1   ·   Listeners  1", _vm.WslStatus);
        Assert.False(_vm.DockerWarning);
        Assert.False(_vm.WslWarning);
        Assert.Equal("3 of 3", _vm.CountText);
        Assert.StartsWith("Updated at ", _vm.UpdatedText);
        var docker = _vm.Rows.Single(r => r.Port.Name == "cart-api-1");
        Assert.Equal("Windows 8080 (0.0.0.0)  ·  Docker · cart  ·  cart-api-1  ·  orders  ·  registry/orders:1  ·  80/TCP", docker.Mapping);
        Assert.Equal("redis:7", _vm.Rows[0].Service);
        Assert.Equal("cd456", _vm.Rows[0].ServiceDetail);
        var linux = _vm.Rows.Single(r => !r.IsDocker);
        Assert.Equal("Windows — (Unconfirmed)  ·  WSL  ·  Ubuntu  ·  dns  ·  PID 620  ·  5353/UDP  ·  *", linux.Mapping);
        Assert.True(linux.Unmapped);
        Assert.False(linux.CanCheck);
    }

    [Theory]
    [InlineData(" ۸۰۸۰ ")]
    [InlineData("80/tcp")]
    [InlineData("CART-API")]
    [InlineData("ab123")]
    [InlineData("registry")]
    [InlineData("orders")]
    public async Task Filters_combine_source_protocol_and_normalized_search_without_requerying(string query)
    {
        await _vm.RefreshCommand.ExecuteAsync(null);
        int calls = _commands.Calls;
        _vm.SourceIndex = 1;
        _vm.ProtocolIndex = 1;
        _vm.SearchText = query;
        Assert.Equal("cart-api-1", Assert.Single(_vm.Rows).Port.Name);
        Assert.Equal("1 of 3", _vm.CountText);
        _vm.ProtocolIndex = 2;
        Assert.True(_vm.IsEmpty);
        Assert.Equal(_vm.Loc["Containers.NoMatch"], _vm.EmptyText);
        _vm.SearchText = "";
        _vm.SourceIndex = 2;
        Assert.Equal("Ubuntu", Assert.Single(_vm.Rows).Port.Name);
        _vm.ProtocolIndex = 0;
        _vm.SourceIndex = 0;
        Assert.Equal(3, _vm.Rows.Length);
        Assert.Equal(calls, _commands.Calls);
    }

    [Fact]
    public async Task Check_uses_the_published_port_with_its_protocol_and_ignores_linux_only_sockets()
    {
        _commands.Docker = "a|dns|bind|127.0.0.1:1053->53/udp||";
        var pages = new List<string>();
        _shell.RequestNavSelection += pages.Add;
        await _vm.RefreshCommand.ExecuteAsync(null);

        _vm.CheckPortCommand.Execute(_vm.Rows.Single(r => !r.IsDocker));
        Assert.False(_navigation.TryConsume(out _, out _));
        Assert.Empty(pages);
        _vm.CheckPortCommand.Execute(_vm.Rows.Single(r => r.IsDocker));
        Assert.Equal(["PortCheck"], pages);
        Assert.True(_navigation.TryConsume(out int port, out var protocol));
        Assert.Equal(1053, port);
        Assert.Equal(PortProtocol.Udp, protocol);
    }

    [Fact]
    public async Task Wsl_relay_is_only_a_possible_match_and_can_open_the_windows_listener()
    {
        var sockets = new FakeSocketTableProvider
        {
            Sockets = [new(PortProtocol.Udp, "::1", 5353, null, 0, TcpConnState.Unknown, 77, true)]
        };
        var processes = new FakeProcessInspector();
        processes.Processes[77] = processes.Get(77) with { Name = "wslhost" };
        var vm = new ContainerDashboardViewModel(new ContainerPortReader(_commands, sockets, processes), _vm.Loc, _shell);
        vm.OpenForPort(5353, PortProtocol.Udp);
        await vm.RefreshCommand.ExecuteAsync(null);

        var row = Assert.Single(vm.Rows);
        Assert.True(row.CanCheck);
        Assert.Equal("Possible relay · PID 77", row.Binding);
        Assert.Equal("PID 620", row.ServiceDetail);
        vm.CheckPortCommand.Execute(row);
        Assert.True(_navigation.TryConsume(out var port, out var protocol));
        Assert.Equal(5353, port);
        Assert.Equal(PortProtocol.Udp, protocol);
    }

    [Fact]
    public async Task Port_check_link_resets_filters_and_matches_only_the_exact_windows_endpoint()
    {
        _commands.Docker = """
            a|other|web|127.0.0.1:8080->80/tcp||
            b|dns|bind|127.0.0.1:80->53/udp||
            c|public|web|127.0.0.1:80->8000/tcp||
            """;
        var pages = new List<string>();
        _shell.RequestNavSelection += pages.Add;
        _vm.SourceIndex = 2;
        _vm.SearchText = "Ubuntu";
        _vm.OpenForPort(80, PortProtocol.Tcp);
        await _vm.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(["Containers"], pages);
        Assert.Equal(":80", _vm.SearchText);
        Assert.Equal("public", Assert.Single(_vm.Rows).Port.Name);
        _vm.OpenForPort(80, PortProtocol.Udp);
        _vm.SearchText = ":۸۰";
        Assert.Equal("dns", Assert.Single(_vm.Rows).Port.Name);
    }

    [Fact]
    public async Task Refresh_replaces_stale_results_keeps_filters_and_explains_failures_in_both_languages()
    {
        await _vm.RefreshCommand.ExecuteAsync(null);
        _vm.SourceIndex = 1;
        _vm.SearchText = "cache";
        _commands.DockerFailure = ContainerStatus.Missing;
        _commands.Distros = "Ubuntu\nDebian";
        await _vm.RefreshCommand.ExecuteAsync(null);
        Assert.Equal("cache", _vm.SearchText);
        Assert.Equal(1, _vm.SourceIndex);
        Assert.Equal("0 of 1", _vm.CountText);
        Assert.True(_vm.DockerWarning);
        Assert.True(_vm.WslWarning);
        Assert.Equal("Docker CLI was not found on PATH.", _vm.DockerStatus);
        Assert.EndsWith("Couldn’t read listeners with ss in Debian.", _vm.WslStatus);

        _vm.Loc.Language = AppLanguage.Persian;
        Assert.Equal("داکر و WSL", _vm.Title);
        Assert.Equal("داکر و WSL (Ctrl+5)", _shell.NavContainersTip);
        Assert.Contains("در PATH پیدا نشد", _vm.DockerStatus);
        Assert.Contains("در Debian", _vm.WslStatus);
        Assert.Equal("0 از 1", _vm.CountText);
        Assert.Contains(new SettingsViewModel(_vm.Loc, _settings, null!, null!, null!).Shortcuts,
            item => item.Keys == "Ctrl+5" && item.Description == _vm.Title);
        _commands.DockerFailure = null;
        _commands.Distros = "";
        await _vm.RefreshCommand.ExecuteAsync(null);
        Assert.Equal("cache", Assert.Single(_vm.Rows).Port.Name);
        Assert.False(_vm.WslWarning);
        Assert.False(_vm.DockerWarning);
    }

    [Fact]
    public async Task Empty_dashboard_distinguishes_unavailable_sources_from_no_matches()
    {
        _commands.DockerFailure = ContainerStatus.TimedOut;
        _commands.ListFailed = true;
        await _vm.RefreshCommand.ExecuteAsync(null);
        Assert.True(_vm.IsEmpty);
        Assert.Equal("0 of 0", _vm.CountText);
        Assert.Equal(_vm.Loc["Containers.Empty"], _vm.EmptyText);
        Assert.Equal(_vm.Loc["Containers.TimedOut"], _vm.DockerStatus);
        Assert.Equal(_vm.Loc["Containers.Wsl.Unavailable"], _vm.WslStatus);

        _commands.DockerFailure = null;
        _commands.Endpoint = "ssh://example.invalid";
        await _vm.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(_vm.Loc["Containers.Remote"], _vm.DockerStatus);
    }
}
