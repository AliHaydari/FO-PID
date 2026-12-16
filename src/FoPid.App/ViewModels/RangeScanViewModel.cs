using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Model;
using FoPid.Core.Providers;
using Microsoft.UI.Xaml;

namespace FoPid.App.ViewModels;

public partial class RangeScanViewModel : ObservableObject
{
    private const int DeepProbeMaxPorts = 2000;

    private readonly ISocketTableProvider _socketTable;
    private readonly IExcludedPortRangeProvider _exclusions;
    private readonly ISocketProbe _probe;
    private readonly ShellViewModel _shell;
    private readonly ILocalizer _localizer;
    private CancellationTokenSource? _scanCts;

    public RangeScanViewModel(
        ISocketTableProvider socketTable,
        IExcludedPortRangeProvider exclusions,
        ISocketProbe probe,
        ShellViewModel shell,
        ILocalizer localizer)
    {
        _socketTable = socketTable;
        _exclusions = exclusions;
        _probe = probe;
        _shell = shell;
        _localizer = localizer;

        Results = new ObservableCollection<RangeScanResultViewModel>();
        _localizer.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ILocalizer.Language))
                RefreshLocalizedProperties();
        };
    }

    public ILocalizer Loc => _localizer;

    public FlowDirection FlowDirection => _localizer.FlowDirection;

    public ObservableCollection<RangeScanResultViewModel> Results { get; }

    [ObservableProperty]
    public partial double FromPort { get; set; } = 1000;

    [ObservableProperty]
    public partial double ToPort { get; set; } = 1999;

    [ObservableProperty]
    public partial int ProtocolIndex { get; set; }

    [ObservableProperty]
    public partial bool DeepProbe { get; set; }

    [ObservableProperty]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasResults { get; set; }

    [ObservableProperty]
    public partial string? DeepProbeCapWarning { get; set; }

    [ObservableProperty]
    public partial bool ShowOnlyProblems { get; set; } = true;

    [ObservableProperty]
    public partial string ProgressText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowEmptyState { get; set; }

    private readonly List<(int Port, RangeScanStatus Status)> _all = new();
    private bool _deepScan;
    private PortProtocol _scannedProtocol;
    private int _freeCount;
    private int _occupiedCount;
    private int _excludedCount;

    public string OnlyProblemsLabel => _localizer["RangeScan.OnlyProblems"];

    public string NoProblemsText => _localizer["RangeScan.NoProblems"];

    public string RangeErrorText => _localizer["RangeScan.RangeError"];

    public string ProgressName => _localizer["RangeScan.ProgressName"];

    public string FreeLegend => $"{FreeStatusText} ({_freeCount})";

    // Quick scans only rule out active sockets and exclusions.
    private string FreeStatusText => _localizer[_deepScan ? "RangeScan.Status.Free" : "RangeScan.Status.NotListed"];

    public string OccupiedLegend => $"{_localizer["RangeScan.Status.Occupied"]} ({_occupiedCount})";

    public string ExcludedLegend => $"{_localizer["RangeScan.Status.Excluded"]} ({_excludedCount})";

    public bool HasRangeError => double.IsNaN(FromPort) || double.IsNaN(ToPort) || FromPort > ToPort;

    public string Title => _localizer["RangeScan.Title"];

    public string FromLabel => _localizer["RangeScan.From"];

    public string ToLabel => _localizer["RangeScan.To"];

    public string ProtocolLabel => _localizer["RangeScan.Protocol"];

    public string TcpLabel => _localizer["PortCheck.Protocol.Tcp"];

    public string UdpLabel => _localizer["PortCheck.Protocol.Udp"];

    public string ScanLabel => _localizer["RangeScan.Scan"];

    public string CancelLabel => _localizer["RangeScan.Cancel"];

    public string DeepProbeLabel => _localizer["RangeScan.DeepProbe"];

    public string DeepProbeWarning => _localizer["RangeScan.DeepProbeWarning"];

    public bool CanScan => !IsScanning && !HasRangeError;

    public bool CanCancel => IsScanning;

    public PortProtocol SelectedProtocol =>
        ProtocolIndex == 1 ? PortProtocol.Udp : PortProtocol.Tcp;

    partial void OnIsScanningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanScan));
        OnPropertyChanged(nameof(CanCancel));
    }

    partial void OnDeepProbeChanged(bool value) => UpdateDeepProbeCapWarning();

    partial void OnShowOnlyProblemsChanged(bool value) => RefreshVisible();

    partial void OnFromPortChanged(double value)
    {
        UpdateDeepProbeCapWarning();
        NotifyRangeChanged();
    }

    partial void OnToPortChanged(double value)
    {
        UpdateDeepProbeCapWarning();
        NotifyRangeChanged();
    }

    private void NotifyRangeChanged()
    {
        OnPropertyChanged(nameof(HasRangeError));
        OnPropertyChanged(nameof(CanScan));
    }

    private void RefreshVisible()
    {
        Results.Clear();
        // Display only: a run of adjacent excluded ports becomes one range tile; counts stay per port.
        var visible = _all.Where(r => !ShowOnlyProblems || r.Status != RangeScanStatus.Free).ToList();
        for (var i = 0; i < visible.Count; i++)
        {
            var item = visible[i];
            var j = i;
            if (item.Status == RangeScanStatus.Excluded)
                while (j + 1 < visible.Count && visible[j + 1].Status == RangeScanStatus.Excluded && visible[j + 1].Port == visible[j].Port + 1)
                    j++;
            if (j > i)
            {
                Results.Add(CreateRangeResult(item.Port, visible[j].Port));
                i = j;
            }
            else
                Results.Add(CreateResult(item.Port, item.Status));
        }

        ShowEmptyState = HasResults && Results.Count == 0;
    }

    private void UpdateSummary()
    {
        _freeCount = _all.Count(r => r.Status == RangeScanStatus.Free);
        _occupiedCount = _all.Count(r => r.Status == RangeScanStatus.Occupied);
        _excludedCount = _all.Count(r => r.Status == RangeScanStatus.Excluded);
        SummaryText = _localizer.Format(_deepScan ? "RangeScan.Summary" : "RangeScan.SummaryQuick", _freeCount, _occupiedCount, _excludedCount);
        OnPropertyChanged(nameof(FreeLegend));
        OnPropertyChanged(nameof(OccupiedLegend));
        OnPropertyChanged(nameof(ExcludedLegend));
    }

    [RelayCommand]
    private async Task ScanAsync()
    {
        if (!CanScan)
            return;

        var from = (int)Math.Clamp(Math.Round(FromPort), 1, 65535);
        var to = (int)Math.Clamp(Math.Round(ToPort), 1, 65535);
        if (from > to)
            (from, to) = (to, from);

        FromPort = from;
        ToPort = to;

        _deepScan = DeepProbe;
        if (_deepScan && to - from + 1 > DeepProbeMaxPorts)
            to = from + DeepProbeMaxPorts - 1;

        _scanCts?.Cancel();
        _scanCts = new CancellationTokenSource();
        var ct = _scanCts.Token;

        try
        {
            IsScanning = true;
            Progress = 0;
            ProgressText = string.Empty;
            _all.Clear();
            Results.Clear();
            HasResults = false;
            ShowEmptyState = false;
            SummaryText = string.Empty;

            var protocol = SelectedProtocol;
            _scannedProtocol = protocol;
            var sockets = _socketTable.GetAll();
            var exclusions = await _exclusions.GetAllAsync(ct);

            var occupied = sockets
                .Where(s => s.Protocol == protocol && s.LocalPort >= from && s.LocalPort <= to && !s.IsTimeWait())
                .Select(s => s.LocalPort)
                .ToHashSet();

            var excluded = new HashSet<int>();
            foreach (var range in exclusions.Where(e => e.Protocol == protocol))
            {
                var start = Math.Max(from, range.StartPort);
                var end = Math.Min(to, range.EndPort);
                for (var p = start; p <= end; p++)
                    excluded.Add(p);
            }

            var total = to - from + 1;
            var resultBag = new List<(int Port, RangeScanStatus Status)>(total);
            IProgress<int> progress = new Progress<int>(done =>
            {
                if (!IsScanning || ct.IsCancellationRequested)
                    return;

                Progress = done * 100.0 / total;
                ProgressText = $"{done} / {total}";
            });

            if (!_deepScan)
            {
                var step = Math.Max(1, Math.Min(256, total / 100));
                var scanned = await Task.Run(() =>
                {
                    var list = new List<(int Port, RangeScanStatus Status)>(total);
                    for (var p = from; p <= to; p++)
                    {
                        ct.ThrowIfCancellationRequested();
                        list.Add((p, ClassifyPort(p, occupied, excluded)));
                        var done = p - from + 1;
                        if (done % step == 0 || done == total)
                            progress.Report(done);
                    }

                    return list;
                }, ct);
                resultBag.AddRange(scanned);
            }
            else
            {
                var ports = Enumerable.Range(from, total).ToArray();
                var completed = 0;
                await Parallel.ForEachAsync(
                    ports,
                    new ParallelOptions { MaxDegreeOfParallelism = 32, CancellationToken = ct },
                    (p, token) =>
                    {
                        var status = ClassifyPort(p, occupied, excluded);
                        if (status == RangeScanStatus.Free)
                        {
                            var probes = _probe.ProbeAll(p, protocol);
                            if (probes.Any(pr => !pr.Succeeded))
                                status = RangeScanStatus.Occupied;
                        }

                        lock (resultBag)
                        {
                            resultBag.Add((p, status));
                            progress.Report(++completed);
                        }

                        return ValueTask.CompletedTask;
                    });
            }

            _all.AddRange(resultBag.OrderBy(r => r.Port));
            UpdateSummary();
            HasResults = true;
            RefreshVisible();
            Progress = 100;
            ProgressText = $"{total} / {total}";
        }
        catch (OperationCanceledException)
        {
            // Leave partial results visible.
        }
        finally
        {
            IsScanning = false;
        }
    }

    [RelayCommand]
    private void CancelScan()
    {
        _scanCts?.Cancel();
    }

    [RelayCommand]
    private void OpenPortCheck(RangeScanResultViewModel result) =>
        _shell.NavigateToPortCheck(result.Port, _scannedProtocol);

    private RangeScanStatus ClassifyPort(int port, HashSet<int> occupied, HashSet<int> excluded)
    {
        if (excluded.Contains(port))
            return RangeScanStatus.Excluded;
        if (occupied.Contains(port))
            return RangeScanStatus.Occupied;
        return RangeScanStatus.Free;
    }

    private RangeScanResultViewModel CreateRangeResult(int start, int end)
    {
        var text = _localizer.Format("RangeScan.Status.ExcludedRange", end - start + 1);
        return new RangeScanResultViewModel(start, RangeScanStatus.Excluded, text,
            _localizer.Format("RangeScan.RangeTileName", $"{start}–{end}", text), end);
    }

    private RangeScanResultViewModel CreateResult(int port, RangeScanStatus status)
    {
        var text = status switch
        {
            RangeScanStatus.Occupied => _localizer["RangeScan.Status.Occupied"],
            RangeScanStatus.Excluded => _localizer["RangeScan.Status.Excluded"],
            _ => FreeStatusText,
        };
        return new RangeScanResultViewModel(port, status, text, _localizer.Format("RangeScan.TileName", port, text));
    }

    private void UpdateDeepProbeCapWarning()
    {
        if (!DeepProbe)
        {
            DeepProbeCapWarning = null;
            return;
        }

        var from = (int)Math.Clamp(Math.Round(FromPort), 1, 65535);
        var to = (int)Math.Clamp(Math.Round(ToPort), 1, 65535);
        var count = Math.Abs(to - from) + 1;
        DeepProbeCapWarning = count > DeepProbeMaxPorts
            ? _localizer["RangeScan.DeepProbeWarning"]
            : _localizer["RangeScan.DeepProbeWarning"];
    }

    private void RefreshLocalizedProperties()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(FromLabel));
        OnPropertyChanged(nameof(ToLabel));
        OnPropertyChanged(nameof(ProtocolLabel));
        OnPropertyChanged(nameof(TcpLabel));
        OnPropertyChanged(nameof(UdpLabel));
        OnPropertyChanged(nameof(ScanLabel));
        OnPropertyChanged(nameof(CancelLabel));
        OnPropertyChanged(nameof(DeepProbeLabel));
        OnPropertyChanged(nameof(DeepProbeWarning));
        OnPropertyChanged(nameof(OnlyProblemsLabel));
        OnPropertyChanged(nameof(NoProblemsText));
        OnPropertyChanged(nameof(RangeErrorText));
        OnPropertyChanged(nameof(ProgressName));

        if (HasResults)
        {
            UpdateSummary();
            RefreshVisible();
        }
    }
}
