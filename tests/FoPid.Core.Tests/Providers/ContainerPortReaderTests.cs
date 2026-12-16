using System.ComponentModel;
using FoPid.Core.Model;
using FoPid.Core.Platform;
using FoPid.Core.Providers;
using FoPid.Core.Tests.Fakes;
using Xunit;

namespace FoPid.Core.Tests.Providers;

public sealed class ContainerPortReaderTests
{
    private readonly ContainerCommands _commands = new();
    private readonly FakeSocketTableProvider _sockets = new();
    private readonly FakeProcessInspector _processes = new();

    private Task<ContainerSnapshot> Read(CancellationToken ct = default) =>
        new ContainerPortReader(_commands, _sockets, _processes).ReadAsync(ct);

    [Theory]
    [InlineData("ssh://example.invalid")]
    [InlineData("tcp://example.invalid:2376")]
    [InlineData("npipe:////other-host/pipe/docker_engine")]
    [InlineData("")]
    public async Task Port_check_never_queries_containers_outside_a_local_pipe(string endpoint)
    {
        _commands.Endpoint = endpoint;
        _commands.Docker = "abc|remote-db|postgres|0.0.0.0:5432->5432/tcp";
        var hints = await new ContainerOwnerResolver(_commands).ResolveAsync(
            5432, PortProtocol.Tcp, ["postgres"], TestContext.Current.CancellationToken);

        Assert.Empty(hints);
        Assert.Equal(1, _commands.ContextChecks);
        Assert.Null(_commands.PsArgument);
    }

    [Fact]
    public async Task Port_check_pins_the_local_pipe_and_preserves_the_matching_owner()
    {
        _commands.Docker = "abc|dns|bind|0.0.0.0:5353->53/udp";
        var hints = await new ContainerOwnerResolver(_commands).ResolveAsync(
            5353, PortProtocol.Udp, ["com.docker.backend"], TestContext.Current.CancellationToken);

        Assert.Equal(new OwnerHint(OwnerKind.Docker, "dns", "bind (abc) 0.0.0.0:5353->53/udp"), Assert.Single(hints));
        Assert.Equal(1, _commands.ContextChecks);
        Assert.StartsWith($"--host {_commands.Endpoint} ps --format ", _commands.PsArgument);
    }

    [Fact]
    public async Task A_remote_docker_context_does_not_hide_wsl_hints()
    {
        _commands.Endpoint = "ssh://example.invalid";
        _commands.Distros = "Ubuntu\n";
        var hints = await new ContainerOwnerResolver(_commands).ResolveAsync(
            5000, PortProtocol.Tcp, ["wslrelay.exe"], TestContext.Current.CancellationToken);

        var hint = Assert.Single(hints);
        Assert.Equal(OwnerKind.Wsl, hint.Kind);
        Assert.Equal("Ubuntu", hint.Name);
        Assert.Null(_commands.PsArgument);
    }

    [Theory]
    [InlineData(ContainerStatus.Missing)]
    [InlineData(ContainerStatus.TimedOut)]
    public async Task Unavailable_docker_never_reports_an_owner_from_partial_output(ContainerStatus failure)
    {
        _commands.DockerFailure = failure;
        var hints = await new ContainerOwnerResolver(_commands).ResolveAsync(
            5000, PortProtocol.Tcp, ["dotnet"], TestContext.Current.CancellationToken);
        Assert.Empty(hints);
        Assert.Equal(failure == ContainerStatus.Missing ? 1 : 2, _commands.Calls);
    }

    [Fact]
    public async Task Docker_published_ports_preserve_compose_metadata_and_merge_dual_stack_bindings()
    {
        _commands.Docker = """
            a1|shop-db-1|postgres:17|0.0.0.0:15432->5432/tcp, [::]:15432->5432/tcp, 5433/tcp|db|shop
            b2|private|api:1|8080/tcp||
            c3|dns|dns:latest|127.0.0.1:5353->53/udp, 127.0.0.1:5353->53/tcp||
            """;
        var snapshot = await Read(TestContext.Current.CancellationToken);

        Assert.Equal(ContainerStatus.Ready, snapshot.Docker.Status);
        Assert.Equal(["shop-db-1", "private", "dns"], snapshot.Docker.Instances);
        Assert.Equal([
            new ContainerPort(OwnerKind.Docker, "dns", PortProtocol.Tcp, 53, 5353, "127.0.0.1", Image: "dns:latest", ContainerId: "c3"),
            new ContainerPort(OwnerKind.Docker, "dns", PortProtocol.Udp, 53, 5353, "127.0.0.1", Image: "dns:latest", ContainerId: "c3"),
            new ContainerPort(OwnerKind.Docker, "shop-db-1", PortProtocol.Tcp, 5432, 15432, "0.0.0.0 · [::]", "db", "shop", "postgres:17", "a1")
        ], snapshot.Docker.Ports);
        Assert.Empty(snapshot.Wsl.Ports);
        Assert.Contains("com.docker.compose.service", _commands.PsArgument);
        Assert.Contains("com.docker.compose.project", _commands.PsArgument);
        Assert.Empty(_commands.DistroQueries);
    }

    [Fact]
    public async Task Range_offsets_survive_invalid_rows_without_inventing_mappings()
    {
        _commands.Docker = """
            incomplete
            a|api|image|:::65533-65535->7001-7003/tcp, 65535->7003/tcp||
            b|bad|image|0->80/tcp, 80->65536/tcp, 82-81->1-2/tcp, 55-57->77/tcp, 8->90/sctp, ->80/tcp||
            """;
        var docker = (await Read(TestContext.Current.CancellationToken)).Docker;

        Assert.Equal(ContainerStatus.Partial, docker.Status);
        Assert.Equal([(65533, 7001), (65534, 7002), (65535, 7003)],
            docker.Ports.Select(p => (p.WindowsPort!.Value, p.GuestPort)));
        Assert.Equal(":: · *", docker.Ports[2].Address);
        Assert.Equal("api", Assert.Single(ContainerOwnerResolver.ParseDockerPs(
            "a|api|image|:::65533-65535->7001-7003/tcp", 65534, PortProtocol.Tcp)).Name);
    }

    [Fact]
    public async Task Only_running_user_distros_are_queried_and_missing_process_details_stay_unknown()
    {
        _commands.Distros = "Dev Ubuntu\r\ndocker-desktop\ndocker-desktop-data\nDev Ubuntu\n";
        _commands.Linux["Dev Ubuntu"] = """
            tcp LISTEN 0 128 127.0.0.1:8888 0.0.0.0:* users:(("my app",pid=21,fd=5))
            tcp LISTEN 0 128 [::1]:8888 [::]:* users:(("my app",pid=21,fd=6))
            udp UNCONN 0 0 127.0.0.53%lo:53 0.0.0.0:*
            tcp ESTAB 0 0 127.0.0.1:8080 127.0.0.1:53
            udp UNCONN 0 0 *:* *:*
            """;
        _sockets.Sockets = [
            new(PortProtocol.Tcp, "127.0.0.1", 8888, null, 0, TcpConnState.Listen, 50, false),
            new(PortProtocol.Udp, "127.0.0.1", 53, null, 0, TcpConnState.Unknown, 51, false)
        ];
        _processes.Processes[50] = _processes.Get(50) with { Name = "wslrelay.exe" };
        _processes.Processes[51] = _processes.Get(51) with { Name = "other" };

        var wsl = (await Read(TestContext.Current.CancellationToken)).Wsl;
        Assert.Equal(ContainerStatus.Ready, wsl.Status);
        Assert.Equal(["Dev Ubuntu"], wsl.Instances);
        Assert.Equal(["Dev Ubuntu"], _commands.DistroQueries);
        Assert.Equal([
            new ContainerPort(OwnerKind.Wsl, "Dev Ubuntu", PortProtocol.Udp, 53, null, "127.0.0.53%lo"),
            new ContainerPort(OwnerKind.Wsl, "Dev Ubuntu", PortProtocol.Tcp, 8888, 8888, "127.0.0.1 · [::1]", "my app", LinuxPid: 21, RelayPid: 50)
        ], wsl.Ports);
    }

    [Fact]
    public async Task Wrong_protocol_or_established_client_is_not_a_relay_and_multiple_owners_are_preserved()
    {
        _commands.Distros = "Debian";
        _commands.Linux["Debian"] = """tcp LISTEN 0 10 *:53 *:* users:(("dns",pid=3,fd=9),("worker",pid=4,fd=5))""";
        _sockets.Sockets = [
            new(PortProtocol.Udp, "0.0.0.0", 53, null, 0, TcpConnState.Unknown, 50, false),
            new(PortProtocol.Tcp, "0.0.0.0", 53, null, 0, TcpConnState.Established, 50, false)
        ];
        _processes.Processes[50] = _processes.Get(50) with { Name = "wslhost" };

        var rows = (await Read(TestContext.Current.CancellationToken)).Wsl.Ports;
        Assert.Equal(["dns", "worker"], rows.Select(p => p.Service));
        Assert.All(rows, p => Assert.Null(p.WindowsPort));
    }

    [Theory]
    [InlineData("ssh://example.invalid")]
    [InlineData("tcp://127.0.0.1:2376")]
    [InlineData("npipe:////./pipe/docker_engine --context other")]
    public async Task Non_local_or_invalid_context_never_runs_ps(string endpoint)
    {
        _commands.Endpoint = endpoint;
        var snapshot = await Read(TestContext.Current.CancellationToken);
        Assert.Equal(ContainerStatus.Remote, snapshot.Docker.Status);
        Assert.Null(_commands.PsArgument);
        Assert.Equal(ContainerStatus.Ready, snapshot.Wsl.Status);
    }

    [Fact]
    public async Task Failed_distro_and_unsafe_names_do_not_hide_healthy_siblings()
    {
        _commands.Distros = "Ubuntu\nMissingSS\nBad\"Name\n-trick\n";
        _commands.Linux["Ubuntu"] = "tcp LISTEN 0 10 0.0.0.0:5000 *:*";
        _commands.DockerFailure = ContainerStatus.Missing;
        var snapshot = await Read(TestContext.Current.CancellationToken);
        Assert.Equal(ContainerStatus.Missing, snapshot.Docker.Status);
        Assert.Equal(ContainerStatus.Partial, snapshot.Wsl.Status);
        Assert.NotNull(snapshot.Wsl.FailedInstances);
        Assert.Equal(["MissingSS", "Bad\"Name", "-trick"], snapshot.Wsl.FailedInstances);
        Assert.Equal(["Ubuntu", "MissingSS"], _commands.DistroQueries);
        Assert.Equal(5000, Assert.Single(snapshot.Wsl.Ports).GuestPort);
    }

    [Fact]
    public async Task Cli_timeout_or_nonzero_exit_does_not_display_stale_or_partial_output()
    {
        _commands.DockerFailure = ContainerStatus.TimedOut;
        _commands.ListFailed = true;
        var snapshot = await Read(TestContext.Current.CancellationToken);
        Assert.Equal(ContainerStatus.TimedOut, snapshot.Docker.Status);
        Assert.Equal(ContainerStatus.Unavailable, snapshot.Wsl.Status);
        Assert.Empty(snapshot.Docker.Ports);
        Assert.Empty(snapshot.Wsl.Ports);
    }

    [Fact]
    public async Task Denied_windows_socket_access_keeps_linux_rows_and_reports_partial_status()
    {
        _commands.Distros = "Dev";
        _commands.Linux["Dev"] = "tcp LISTEN 0 128 [::]:6000 [::]:*";
        var reader = new ContainerPortReader(_commands, new DeniedSockets(), _processes);

        var wsl = (await reader.ReadAsync(CancellationToken.None)).Wsl;
        Assert.Equal(ContainerStatus.Partial, wsl.Status);
        Assert.Equal(new ContainerPort(OwnerKind.Wsl, "Dev", PortProtocol.Tcp, 6000, null, "[::]"),
            Assert.Single(wsl.Ports));
    }

    private sealed class DeniedSockets : ISocketTableProvider
    {
        public IReadOnlyList<SocketOwner> GetAll() => throw new UnauthorizedAccessException();
    }

    [Fact]
    public async Task Cancelled_read_does_not_start_commands()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Read(new CancellationToken(true)));
        Assert.Equal(0, _commands.Calls);
    }
}

internal sealed class ContainerCommands : IProcessRunner
{
    public string Endpoint { get; set; } = "npipe:////./pipe/dockerDesktopLinuxEngine";
    public string Docker { get; set; } = "";
    public string Distros { get; set; } = "docker-desktop\n";
    public Dictionary<string, string> Linux { get; } = [];
    public ContainerStatus? DockerFailure { get; set; }
    public bool ListFailed { get; set; }
    public string? PsArgument { get; private set; }
    public int ContextChecks { get; private set; }
    public List<string> DistroQueries { get; } = [];
    public int Calls { get; private set; }

    public Task<CommandResult> RunAsync(string file, string args, TimeSpan timeout, bool elevate, CancellationToken ct)
    {
        Calls++;
        Assert.False(elevate);
        Assert.InRange(timeout.TotalSeconds, 1, 10);
        if (file == "docker.exe")
        {
            if (DockerFailure == ContainerStatus.Missing)
                throw new Win32Exception(2);
            if (args.StartsWith("context inspect ", StringComparison.Ordinal))
            {
                ContextChecks++;
                return Ok(Endpoint);
            }
            PsArgument = args;
            Assert.StartsWith($"--host {Endpoint} ps --format ", args);
            return DockerFailure == ContainerStatus.TimedOut
                ? Task.FromResult(new CommandResult(-1, "a|api|img|5000->80/tcp||", "", true)) : Ok(Docker);
        }

        Assert.Equal("wsl.exe", file);
        if (args == "--list --quiet --running")
            return ListFailed ? Failed() : Ok(Distros);
        const string prefix = "--distribution \"";
        const string suffix = "\" --exec ss -H -lntup";
        Assert.StartsWith(prefix, args);
        Assert.EndsWith(suffix, args);
        var name = args[prefix.Length..^suffix.Length];
        DistroQueries.Add(name);
        return Linux.TryGetValue(name, out var output) ? Ok(output) : Failed();
    }

    private static Task<CommandResult> Ok(string output) => Task.FromResult(new CommandResult(0, output, "", false));
    private static Task<CommandResult> Failed() => Task.FromResult(new CommandResult(1, "error", "", false));
}
