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
