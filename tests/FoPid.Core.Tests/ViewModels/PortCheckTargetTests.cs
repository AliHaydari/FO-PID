using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class PortCheckTargetTests
{
    private static Task<PortDiagnosis> Diagnose(int port, PortProtocol protocol) =>
        new DiagnosticTestHarness().CreateEngine().DiagnoseAsync(port, protocol, CancellationToken.None);

    [Fact]
    public async Task Same_port_and_protocol_is_same_target() =>
        Assert.True(PortCheckViewModel.IsSameTarget(await Diagnose(8081, PortProtocol.Tcp), 8081, PortProtocol.Tcp));

    [Fact]
    public async Task Different_port_protocol_or_missing_diagnosis_is_not_same_target()
    {
        var tcp8081 = await Diagnose(8081, PortProtocol.Tcp);

        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, 135, PortProtocol.Tcp));
        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, 8081, PortProtocol.Udp));
        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, double.NaN, PortProtocol.Tcp));
        Assert.False(PortCheckViewModel.IsSameTarget(null, 8081, PortProtocol.Tcp));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Check_ignores_late_results_after_the_port_or_protocol_changes(bool changePort)
    {
        var occupied = (await Diagnose(8081, PortProtocol.Tcp)) with { Verdict = PortVerdict.OccupiedByProcess };
        var pending = new TaskCompletionSource<PortDiagnosis>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = Create(pending.Task);

        var check = vm.CheckCommand.ExecuteAsync(null);
        if (changePort)
            vm.PortValue = 8082;
        else
            vm.SelectedProtocolIndex = 1;
        pending.SetResult(occupied);
        await check;

        Assert.Null(vm.Diagnosis);
        Assert.Empty(vm.FreePorts);
        Assert.False(vm.ShowFreePorts);
    }

    [Fact]
    public async Task Changing_the_target_disables_the_report_commands()
    {
        var vm = Create(Task.FromResult(await Diagnose(8081, PortProtocol.Tcp)));
        await vm.CheckCommand.ExecuteAsync(null);
        Assert.True(vm.CopyMarkdownCommand.CanExecute(null));

        vm.PortValue = 8082;

        Assert.False(vm.CopyMarkdownCommand.CanExecute(null));
        Assert.False(vm.CopyReportCommand.CanExecute(null));
        Assert.False(vm.CopyJsonCommand.CanExecute(null));
        Assert.False(vm.SaveReportCommand.CanExecute(null));
    }

    [Fact]
    public async Task Late_free_port_search_is_ignored_when_returning_to_a_previous_diagnosis()
    {
        var suggestions = new TaskCompletionSource<IReadOnlyList<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = Create(Task.FromResult(await Diagnose(8081, PortProtocol.Tcp)), suggestions.Task);
        await vm.CheckCommand.ExecuteAsync(null);
        vm.PortValue = 8082;
        var search = vm.FindFreePortCommand.ExecuteAsync(null);
        vm.PortValue = 8081;
        suggestions.SetResult([8083]);
        await search;

        Assert.Empty(vm.FreePorts);
        Assert.False(vm.ShowFreePorts);
    }

    private static PortCheckViewModel Create(Task<PortDiagnosis> diagnosis, Task<IReadOnlyList<int>>? suggestions = null)
    {
        var settings = new InMemorySettingsStore();
        var lists = new EmptyPortLists();
        return new PortCheckViewModel(new PendingDiagnosis(diagnosis), null!, lists, settings, null!,
            new Localizer(settings), new PendingSuggestions(suggestions ?? Task.FromResult<IReadOnlyList<int>>([8083])),
            lists, null!) { PortValue = 8081 };
    }

    private sealed class PendingDiagnosis(Task<PortDiagnosis> result) : IPortDiagnosticEngine
    {
        public Task<PortDiagnosis> DiagnoseAsync(int port, PortProtocol protocol, CancellationToken ct) => result;
    }

    private sealed class PendingSuggestions(Task<IReadOnlyList<int>> result) : IFreePortFinder
    {
        public Task<IReadOnlyList<int>> FindNearestAsync(
            int port, PortProtocol protocol, int count, bool avoidDynamicRange, CancellationToken ct) => result;
    }

    private sealed class EmptyPortLists : IFavoritesStore, IProfilesStore
    {
        IReadOnlyList<FavoritePort> IFavoritesStore.Load() => [];
        List<ProjectProfile> IProfilesStore.Load() => [];
        public void Save(IReadOnlyList<FavoritePort> favorites) => throw new NotSupportedException();
        public void Save(IEnumerable<ProjectProfile> profiles) => throw new NotSupportedException();
    }
}
