using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Model;
using FoPid.Core.Providers;
using FoPid.Core.Remediation;
using Microsoft.UI.Xaml;
using ProcessModel = FoPid.Core.Model.ProcessInfo;

namespace FoPid.App.ViewModels;

public partial class AllPortsViewModel : ObservableObject
{
    private readonly ISocketTableProvider _socketTable;
    private readonly IProcessInspector _processInspector;
    private readonly IRemediationExecutor _executor;
    private readonly ISettingsStore _settingsStore;
    private readonly IDialogService _dialogService;
    private readonly ShellViewModel _shell;
    private readonly ILocalizer _localizer;
    private List<AllPortsRowViewModel> _allRows = [];
    private bool _loaded;
    private int _copyTicket;
    private Dictionary<string, AllPortsRowViewModel>? _snapshot;
    private DateTime _snapshotTime;
    private int _newCount;
    private int _goneCount;

    public AllPortsViewModel(
        ISocketTableProvider socketTable,
        IProcessInspector processInspector,
        IRemediationExecutor executor,
        ISettingsStore settingsStore,
        IDialogService dialogService,
        ShellViewModel shell,
        ILocalizer localizer)
    {
        _socketTable = socketTable;
        _processInspector = processInspector;
        _executor = executor;
        _settingsStore = settingsStore;
        _dialogService = dialogService;
        _shell = shell;
        _localizer = localizer;

        FilteredRows = new ObservableCollection<AllPortsRowViewModel>();
        _localizer.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is "" or nameof(ILocalizer.Language))
                RefreshLocalizedProperties();
        };
    }

    public ILocalizer Loc => _localizer;

    public FlowDirection FlowDirection => _localizer.FlowDirection;

    public ObservableCollection<AllPortsRowViewModel> FilteredRows { get; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int ProtocolFilterIndex { get; set; }

    [ObservableProperty]
    public partial bool ListeningOnly { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    public partial bool AutoRefresh { get; set; }

    [ObservableProperty]
    public partial bool IsCopyNoticeOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SnapshotLabel))]
    public partial bool HasSnapshot { get; set; }

    [ObservableProperty]
    public partial bool ShowChanges { get; set; }

    public bool IsIdle => !IsRefreshing;

    private bool InChangesView => ShowChanges && _snapshot is not null;

    public string CountText => InChangesView
        ? string.Format(_localizer["AllPorts.ChangesCount"], _newCount, _goneCount, _snapshotTime.ToString("HH:mm:ss"))
        : string.Format(_localizer["AllPorts.Count"], FilteredRows.Count, _allRows.Count);

    public string SnapshotLabel => HasSnapshot ? string.Format(_localizer["AllPorts.Snapshot.Time"], _snapshotTime.ToString("HH:mm:ss")) : string.Empty;

    public string TakeSnapshotLabel => _localizer["AllPorts.Snapshot.Take"];

    public string ShowChangesLabel => _localizer["AllPorts.Snapshot.ShowChanges"];

    public string ClearSnapshotLabel => _localizer["AllPorts.Snapshot.Clear"];

    public string EmptyText => _localizer[
        InChangesView ? "AllPorts.NoChanges" : !string.IsNullOrWhiteSpace(SearchText) || ProtocolFilterIndex != 0 ? "AllPorts.EmptyFiltered" : "AllPorts.Empty"];

    public Visibility EmptyVisibility => _loaded && FilteredRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public string MenuMore => _localizer["AllPorts.Menu.More"];

    public string AutoRefreshLabel => _localizer["AllPorts.AutoRefresh"];

    public string CopiedMessage => _localizer["AllPorts.Copied"];

    public string LoadingLabel => _localizer["AllPorts.Loading"];

    public string HintText => _localizer["AllPorts.Hint"];

    public string HeaderText(string label, string column, string sortColumn, bool descending) =>
        sortColumn == column ? $"{label} {(descending ? "▼" : "▲")}" : label;

    [ObservableProperty]
    public partial string SortColumn { get; set; } = "Port";

    [ObservableProperty]
    public partial bool SortDescending { get; set; }

    public string Title => _localizer["AllPorts.Title"];

    public string SearchPlaceholder => _localizer["AllPorts.Search"];

    public string ProtocolFilterLabel => _localizer["AllPorts.Filter.Protocol"];

    public string FilterAllLabel => _localizer["AllPorts.Filter.All"];

    public string TcpLabel => _localizer["PortCheck.Protocol.Tcp"];

    public string UdpLabel => _localizer["PortCheck.Protocol.Udp"];

    public string ListeningOnlyLabel => _localizer["AllPorts.Filter.ListeningOnly"];

    public string RefreshLabel => _localizer["AllPorts.Refresh"];

    public string ColPort => _localizer["AllPorts.Column.Port"];

    public string ColProtocol => _localizer["AllPorts.Column.Protocol"];

    public string ColAddress => _localizer["AllPorts.Column.Address"];

    public string ColState => _localizer["AllPorts.Column.State"];

    public string ColProcess => _localizer["AllPorts.Column.Process"];

    public string ColPid => _localizer["AllPorts.Column.Pid"];

    public string ColServices => _localizer["AllPorts.Column.Services"];

    public string MenuEndTask => _localizer["AllPorts.Menu.EndTask"];

    public string MenuCopyPid => _localizer["AllPorts.Menu.CopyPid"];

    public IAsyncRelayCommand<int> OpenPidLookupCommand => _shell.OpenPidLookupCommand;

    public string MenuOpenLocation => _localizer["AllPorts.Menu.OpenLocation"];

    partial void OnSearchTextChanged(string value) => ApplyFilterAndSort();

    partial void OnProtocolFilterIndexChanged(int value) => ApplyFilterAndSort();

    partial void OnListeningOnlyChanged(bool value) => ApplyFilterAndSort();

    partial void OnShowChangesChanged(bool value) => ApplyFilterAndSort();

    partial void OnSortColumnChanged(string value) => ApplyFilterAndSort();

    partial void OnSortDescendingChanged(bool value) => ApplyFilterAndSort();

    [RelayCommand]
    private Task RefreshAsync() => LoadSocketsAsync();

    [RelayCommand]
    private void TakeSnapshot()
    {
        _snapshot = new Dictionary<string, AllPortsRowViewModel>();
        foreach (var row in _allRows)
            _snapshot.TryAdd(row.Key, row);

        _snapshotTime = DateTime.Now;
        HasSnapshot = true;
        OnPropertyChanged(nameof(SnapshotLabel));
        ApplyFilterAndSort();
    }

    [RelayCommand]
    private void ClearSnapshot()
    {
        _snapshot = null;
        HasSnapshot = false;
        ShowChanges = false;
        ApplyFilterAndSort();
    }

    [RelayCommand]
    private void SortBy(string column)
    {
        if (SortColumn == column)
            SortDescending = !SortDescending;
        else
        {
            SortColumn = column;
            SortDescending = column is "Port" or "Pid";
        }

        ApplyFilterAndSort();
    }

    [RelayCommand]
    private void OpenPortCheck(AllPortsRowViewModel row) =>
        _shell.NavigateToPortCheck(row.Port, row.Socket.Protocol);

    private static bool CanEndTask(AllPortsRowViewModel? row) =>
        row is { IsGone: false, IsProtected: false, Pid: > 0 };

    [RelayCommand(CanExecute = nameof(CanEndTask))]
    private async Task EndTaskAsync(AllPortsRowViewModel row)
    {
        if (!CanEndTask(row))
            return;

        var option = new RemediationOption(
            "KILL_PROCESS",
            "Remediation.KillProcess.Title",
            "Remediation.KillProcess.Description",
            $"PID {row.Pid} ({row.ProcessName})",
            RequiresElevation: false,
            RequiresReboot: false,
            Risk: RemediationRisk.High,
            "Remediation.KillProcess.Confirm",
            []);

        if (_settingsStore.Load().ConfirmBeforeKill)
        {
            var body = $"{_localizer[option.DescriptionKey]}{Environment.NewLine}{Environment.NewLine}PID {row.Pid} ({row.DisplayName})";
            var showProtected = ProtectedProcesses.IsWarned(row.ProcessName);
            var approved = await _dialogService.ShowRemediationAsync(new RemediationDialogRequest(
                option,
                _localizer[option.TitleKey],
                body,
                _localizer["Dialog.Confirm"],
                _localizer["Dialog.Cancel"],
                showProtected,
                showProtected ? _localizer["Dialog.ProtectedProcessWarning"] : null,
                _localizer["Dialog.CommandsHeader"],
                _localizer["Common.Copy"],
                null));

            if (!approved)
                return;
        }

        var stub = CreateStubDiagnosis(row);
        var result = await _executor.ExecuteAsync(option, stub, CancellationToken.None);
        if (!result.Succeeded)
        {
            await _dialogService.ShowMessageAsync(
                _localizer["Dialog.Error"],
                result.Message,
                _localizer["Dialog.Close"]);
            return;
        }

        await LoadSocketsAsync();
    }

    [RelayCommand]
    private async Task CopyPidAsync(AllPortsRowViewModel row)
    {
        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(row.Pid.ToString());
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);

        var ticket = ++_copyTicket;
        IsCopyNoticeOpen = true;
        await Task.Delay(2000);
        if (ticket == _copyTicket)
            IsCopyNoticeOpen = false;
    }

    [RelayCommand]
    private void OpenLocation(AllPortsRowViewModel row)
    {
        if (string.IsNullOrEmpty(row.ExecutablePath))
            return;

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{row.ExecutablePath}\"",
            UseShellExecute = true,
        });
    }

    public Task EnsureLoadedAsync() => _loaded ? Task.CompletedTask : LoadSocketsAsync();

    public async Task LoadSocketsAsync()
    {
        if (IsRefreshing)
            return;

        IsRefreshing = true;
        try
        {
            _allRows = await Task.Run(BuildRows);
            _loaded = true;
            ApplyFilterAndSort();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private List<AllPortsRowViewModel> BuildRows()
    {
        var sockets = _socketTable.GetAll();
        var pids = sockets.Select(s => s.ProcessId).Distinct().ToList();
        var processes = _processInspector.GetMany(pids)
            .ToDictionary(p => p.ProcessId);
        var labels = processes.Values.ToDictionary(p => p.ProcessId, ProcessLabel.From);

        return sockets.Select(s =>
        {
            var proc = processes.GetValueOrDefault(s.ProcessId);
            var services = proc?.Services.Count > 0
                ? string.Join(" · ", proc.Services.Select(sv => sv.DisplayName))
                : "—";
            return new AllPortsRowViewModel(s, proc?.Name, services)
            {
                Label = labels.GetValueOrDefault(s.ProcessId),
                Loc = _localizer,
                ExecutablePath = proc?.ExecutablePath,
                ProcessStartTime = proc?.StartTime,
                IsProtected = proc?.IsProtected == true,
            };
        }).ToList();
    }

    private void ApplyFilterAndSort()
    {
        var retained = InChangesView ? new HashSet<string>() : null;
        foreach (var row in _allRows)
        {
            row.Change = RowChange.None;
            if (_snapshot is null)
                continue;

            var key = row.Key;
            // A missing start time is not evidence that Windows reused the PID.
            if (!_snapshot.TryGetValue(key, out var previous) ||
                (previous.ProcessStartTime is { } before && row.ProcessStartTime is { } now && before != now))
                row.Change = RowChange.New;
            else
                retained?.Add(key);
        }

        IEnumerable<AllPortsRowViewModel> query = _allRows;
        if (retained is not null)
        {
            var gone = _snapshot!.Where(p => !retained.Contains(p.Key)).Select(p => p.Value).ToList();
            gone.ForEach(r => r.Change = RowChange.Gone);
            query = _allRows.Where(r => r.IsNew).Concat(gone);
        }

        if (ProtocolFilterIndex == 1)
            query = query.Where(r => r.Socket.Protocol == PortProtocol.Tcp);
        else if (ProtocolFilterIndex == 2)
            query = query.Where(r => r.Socket.Protocol == PortProtocol.Udp);

        if (ListeningOnly)
            query = query.Where(r =>
                r.Socket.Protocol == PortProtocol.Udp
                || r.Socket.State == TcpConnState.Listen);

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var term = SearchText.Trim();
            if (term.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                var name = term[..^4];
                query = query.Where(r => r.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase)
                    || r.ProcessName.Equals(term, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                query = query.Where(r => r.Port.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || r.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || r.Pid.ToString().Contains(term, StringComparison.OrdinalIgnoreCase));
            }
        }

        query = SortColumn switch
        {
            "Protocol" => SortDescending
                ? query.OrderByDescending(r => r.ProtocolText)
                : query.OrderBy(r => r.ProtocolText),
            "Address" => SortDescending
                ? query.OrderByDescending(r => r.Address)
                : query.OrderBy(r => r.Address),
            "State" => SortDescending
                ? query.OrderByDescending(r => r.StateText)
                : query.OrderBy(r => r.StateText),
            "Process" => SortDescending
                ? query.OrderByDescending(r => r.DisplayName)
                : query.OrderBy(r => r.DisplayName),
            "Pid" => SortDescending
                ? query.OrderByDescending(r => r.Pid)
                : query.OrderBy(r => r.Pid),
            "Services" => SortDescending
                ? query.OrderByDescending(r => r.ServicesText)
                : query.OrderBy(r => r.ServicesText),
            _ => SortDescending
                ? query.OrderByDescending(r => r.Port)
                : query.OrderBy(r => r.Port),
        };

        var sorted = query.ToList();
        _newCount = sorted.Count(r => r.IsNew);
        _goneCount = sorted.Count(r => r.IsGone);
        var unchanged = sorted.Count == FilteredRows.Count
            && sorted.Zip(FilteredRows).All(p => p.First.Socket == p.Second.Socket && p.First.Label == p.Second.Label
                && p.First.ProcessStartTime == p.Second.ProcessStartTime && p.First.Change == p.Second.Change);

        // Identical results are left untouched so scroll and selection survive auto-refresh ticks.
        if (!unchanged)
        {
            FilteredRows.Clear();
            foreach (var row in sorted)
                FilteredRows.Add(row);
        }

        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(EmptyVisibility));
    }

    private static PortDiagnosis CreateStubDiagnosis(AllPortsRowViewModel row)
    {
        var proc = new ProcessModel(
            row.Pid,
            row.ProcessName,
            row.ExecutablePath,
            null,
            null,
            row.ProcessStartTime,
            null,
            null,
            null,
            null,
            false,
            null,
            row.IsProtected,
            null,
            []);

        return new PortDiagnosis(
            row.Port,
            row.Socket.Protocol,
            PortVerdict.OccupiedByProcess,
            DateTimeOffset.UtcNow,
            TimeSpan.Zero,
            false,
            [],
            (SocketOwner[])[row.Socket],
            (ProcessInfo[])[proc],
            [],
            [],
            [],
            [],
            false,
            null,
            false,
            [],
            [],
            []);
    }

    private void RefreshLocalizedProperties()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(SearchPlaceholder));
        OnPropertyChanged(nameof(ProtocolFilterLabel));
        OnPropertyChanged(nameof(FilterAllLabel));
        OnPropertyChanged(nameof(TcpLabel));
        OnPropertyChanged(nameof(UdpLabel));
        OnPropertyChanged(nameof(ListeningOnlyLabel));
        OnPropertyChanged(nameof(RefreshLabel));
        OnPropertyChanged(nameof(ColPort));
        OnPropertyChanged(nameof(ColProtocol));
        OnPropertyChanged(nameof(ColAddress));
        OnPropertyChanged(nameof(ColState));
        OnPropertyChanged(nameof(ColProcess));
        OnPropertyChanged(nameof(ColPid));
        OnPropertyChanged(nameof(ColServices));
        OnPropertyChanged(nameof(MenuEndTask));
        OnPropertyChanged(nameof(MenuCopyPid));
        OnPropertyChanged(nameof(MenuOpenLocation));
        OnPropertyChanged(nameof(MenuMore));
        OnPropertyChanged(nameof(AutoRefreshLabel));
        OnPropertyChanged(nameof(TakeSnapshotLabel));
        OnPropertyChanged(nameof(ShowChangesLabel));
        OnPropertyChanged(nameof(ClearSnapshotLabel));
        OnPropertyChanged(nameof(SnapshotLabel));
        OnPropertyChanged(nameof(CopiedMessage));
        OnPropertyChanged(nameof(LoadingLabel));
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(EmptyText));
    }
}
