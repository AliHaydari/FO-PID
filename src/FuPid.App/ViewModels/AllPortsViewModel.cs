using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuPid.App.Localization;
using FuPid.App.Services;
using FuPid.Core.Model;
using FuPid.Core.Providers;
using FuPid.Core.Remediation;
using Microsoft.UI.Xaml;
using ProcessModel = FuPid.Core.Model.ProcessInfo;

namespace FuPid.App.ViewModels;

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
    private string _searchText = string.Empty;

    [ObservableProperty]
    private int _protocolFilterIndex;

    [ObservableProperty]
    private bool _listeningOnly = true;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _sortColumn = "Port";

    [ObservableProperty]
    private bool _sortDescending;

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

    public string MenuOpenLocation => _localizer["AllPorts.Menu.OpenLocation"];

    partial void OnSearchTextChanged(string value) => ApplyFilterAndSort();

    partial void OnProtocolFilterIndexChanged(int value) => ApplyFilterAndSort();

    partial void OnListeningOnlyChanged(bool value) => ApplyFilterAndSort();

    partial void OnSortColumnChanged(string value) => ApplyFilterAndSort();

    partial void OnSortDescendingChanged(bool value) => ApplyFilterAndSort();

    [RelayCommand]
    private void Refresh() => LoadSockets();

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

    [RelayCommand]
    private async Task EndTaskAsync(AllPortsRowViewModel row)
    {
        if (row.IsProtected)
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
            [$"taskkill /PID {row.Pid}"]);

        if (_settingsStore.Load().ConfirmBeforeKill)
        {
            var body = $"{_localizer[option.DescriptionKey]}{Environment.NewLine}{Environment.NewLine}{option.Argument}";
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

        LoadSockets();
    }

    [RelayCommand]
    private void CopyPid(AllPortsRowViewModel row)
    {
        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(row.Pid.ToString());
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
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

    public void LoadSockets()
    {
        IsRefreshing = true;
        try
        {
            var sockets = _socketTable.GetAll();
            var pids = sockets.Select(s => s.ProcessId).Distinct().ToList();
            var processes = _processInspector.GetMany(pids)
                .ToDictionary(p => p.ProcessId);

            _allRows = sockets.Select(s =>
            {
                var proc = processes.GetValueOrDefault(s.ProcessId);
                var services = proc?.Services.Count > 0
                    ? string.Join(" · ", proc.Services.Select(sv => sv.DisplayName))
                    : "—";
                return new AllPortsRowViewModel(s, proc?.Name, services)
                {
                    ExecutablePath = proc?.ExecutablePath,
                    IsProtected = proc?.IsProtected == true,
                };
            }).ToList();

            ApplyFilterAndSort();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private void ApplyFilterAndSort()
    {
        IEnumerable<AllPortsRowViewModel> query = _allRows;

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
            query = query.Where(r =>
                r.Port.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.ProcessName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.Pid.ToString().Contains(term, StringComparison.OrdinalIgnoreCase));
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
                ? query.OrderByDescending(r => r.ProcessName)
                : query.OrderBy(r => r.ProcessName),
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

        FilteredRows.Clear();
        foreach (var row in query)
            FilteredRows.Add(row);
    }

    private static PortDiagnosis CreateStubDiagnosis(AllPortsRowViewModel row)
    {
        var proc = new ProcessModel(
            row.Pid,
            row.ProcessName,
            row.ExecutablePath,
            null,
            null,
            null,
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
            [row.Socket],
            [proc],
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
    }
}
