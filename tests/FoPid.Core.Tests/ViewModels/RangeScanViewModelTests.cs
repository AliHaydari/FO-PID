using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Model;
using FoPid.Core.Providers;
using FoPid.Core.Tests.Fakes;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class RangeScanViewModelTests
{
    [Theory]
    [InlineData(false, "Not listed")]
    [InlineData(true, "Free")]
    public async Task Time_wait_does_not_hide_a_reusable_port_or_override_a_listener(bool deep, string status)
    {
        var closed = new SocketOwner(PortProtocol.Tcp, "127.0.0.1", 8080, "127.0.0.1", 9000, TcpConnState.TimeWait, 0, false);
        var table = new FakeSocketTableProvider
        {
            Sockets = [closed, closed with { LocalPort = 8081 },
                closed with { LocalPort = 8081, State = TcpConnState.Listen, ProcessId = 42 }]
        };
        var vm = new RangeScanViewModel(table, new FakeExcludedPortRangeProvider(), new FakeSocketProbe(),
            null!, new Localizer(new InMemorySettingsStore()))
        {
            FromPort = 8080, ToPort = 8081, DeepProbe = deep, ShowOnlyProblems = false
        };

        await vm.ScanCommand.ExecuteAsync(null);

        Assert.Equal(status, vm.Results[0].StatusText);
        Assert.True(vm.Results[1].IsOccupied);
    }

    [Theory]
    [InlineData(PortProtocol.Tcp)]
    [InlineData(PortProtocol.Udp)]
    public async Task Opening_a_range_uses_the_scanned_protocol_after_editing_the_input(PortProtocol protocol)
    {
        var nav = new PortCheckNavigationState();
        var loc = new Localizer(new InMemorySettingsStore());
        var shell = new ShellViewModel(loc, null!, null!, nav, null!, null!, null!, new(null!, null!, null!, loc));
        var ranges = new FakeExcludedPortRangeProvider { Ranges = [new(protocol, false, 8080, 8081, false)] };
        var vm = new RangeScanViewModel(new FakeSocketTableProvider(), ranges, new FakeSocketProbe(), shell, loc)
        {
            FromPort = 8080, ToPort = 8081, ProtocolIndex = protocol == PortProtocol.Tcp ? 0 : 1
        };
        await vm.ScanCommand.ExecuteAsync(null);
        vm.ProtocolIndex = 1 - vm.ProtocolIndex;
        vm.ShowOnlyProblems = false;
        vm.OpenPortCheckCommand.Execute(Assert.Single(vm.Results));

        Assert.True(nav.TryConsume(out var port, out var selected));
        Assert.Equal(8080, port);
        Assert.Equal(protocol, selected);
    }

    [Theory]
    [InlineData(true, "In use", "0 free · 1 in use · 0 excluded")]
    [InlineData(false, "Not listed", "1 not listed · 0 in use · 0 excluded")]
    public async Task Scan_uses_the_starting_probe_mode_even_when_the_toggle_changes(
        bool deep, string status, string summary)
    {
        var exclusions = new PendingExclusions();
        var probe = new FakeSocketProbe();
        probe.FailingPorts.Add(8081);
        var vm = new RangeScanViewModel(
            new FakeSocketTableProvider(), exclusions, probe, null!, new Localizer(new InMemorySettingsStore()))
        {
            FromPort = 8081,
            ToPort = 8081,
            DeepProbe = deep,
            ShowOnlyProblems = false,
        };

        var scan = vm.ScanCommand.ExecuteAsync(null);
        vm.DeepProbe = !deep;
        exclusions.Result.SetResult([]);
        await scan;

        Assert.Equal(status, Assert.Single(vm.Results).StatusText);
        Assert.Equal(summary, vm.SummaryText);
    }

    private static async Task<RangeScanViewModel> ScanAsync(int from, int to, int exFrom, int exTo, bool onlyProblems, params int[] occupiedPorts)
    {
        var vm = new RangeScanViewModel(
            new FakeSocketTableProvider
            {
                Sockets = [.. occupiedPorts.Select(p => new SocketOwner(PortProtocol.Tcp, "0.0.0.0", p, null, 0, TcpConnState.Listen, 100, false))],
            },
            new FakeExcludedPortRangeProvider { Ranges = [new ExcludedPortRange(PortProtocol.Tcp, false, exFrom, exTo, false)] },
            new FakeSocketProbe(), null!, new Localizer(new InMemorySettingsStore()))
        {
            FromPort = from,
            ToPort = to,
            ShowOnlyProblems = onlyProblems,
        };
        await vm.ScanCommand.ExecuteAsync(null);
        return vm;
    }

    [Fact]
    public async Task Changing_language_refreshes_existing_tiles_and_hidden_results_without_rescanning()
    {
        var vm = await ScanAsync(8080, 8083, 8081, 8082, onlyProblems: true, 8083);
        vm.DeepProbe = true;
        vm.Loc.Language = AppLanguage.Persian;

        Assert.Equal(["مستثنی · 2 پورت", "در حال استفاده"], vm.Results.Select(r => r.StatusText));
        vm.ShowOnlyProblems = false;
        Assert.Equal("در جدول نیست", vm.Results[0].StatusText);
        Assert.Equal("پورت 8080، در جدول نیست", vm.Results[0].AutomationName);

        vm.Loc.Language = AppLanguage.English;
        Assert.Equal(["Not listed", "Excluded · 2 ports", "In use"], vm.Results.Select(r => r.StatusText));
    }

    [Fact]
    public async Task Excluded_run_is_one_range_tile_while_counts_stay_per_port()
    {
        var vm = await ScanAsync(8080, 8095, 8081, 8090, onlyProblems: true, 8093);

        Assert.Collection(vm.Results,
            r => { Assert.Equal("8081–8090", r.PortLabel); Assert.Equal(8081, r.Port); Assert.True(r.IsRange); Assert.Equal("Excluded · 10 ports", r.StatusText); },
            r => { Assert.Equal("8093", r.PortLabel); Assert.True(r.IsOccupied); });
        Assert.Equal("5 not listed · 1 in use · 10 excluded", vm.SummaryText);
    }

    [Fact]
    public async Task Free_tiles_stay_individual_around_the_range_when_problems_are_not_filtered()
    {
        var vm = await ScanAsync(8080, 8095, 8081, 8090, onlyProblems: false, 8093);

        Assert.Equal(7, vm.Results.Count);
        Assert.Equal(["8080", "8081–8090", "8091", "8092", "8093", "8094", "8095"], vm.Results.Select(r => r.PortLabel));
    }

    [Fact]
    public async Task Single_excluded_port_stays_a_normal_tile()
    {
        var vm = await ScanAsync(8080, 8085, 8082, 8082, onlyProblems: true);

        var tile = Assert.Single(vm.Results);
        Assert.False(tile.IsRange);
        Assert.Equal("8082", tile.PortLabel);
        Assert.Equal("Excluded", tile.StatusText);
    }

    private sealed class PendingExclusions : IExcludedPortRangeProvider
    {
        public TaskCompletionSource<IReadOnlyList<ExcludedPortRange>> Result { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<ExcludedPortRange>> GetAllAsync(CancellationToken ct) => Result.Task;
    }
}

internal sealed class InMemorySettingsStore : ISettingsStore
{
    private AppSettings _settings = new();

    public AppSettings Load() => _settings;

    public void Save(AppSettings settings) => _settings = settings;
}
