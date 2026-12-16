using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Model;
using FoPid.Core.Providers;
using Microsoft.UI.Xaml;

namespace FoPid.App.ViewModels;

public sealed record ContainerPortRow(ContainerPort Port, ILocalizer Loc)
{
    public bool IsDocker => Port.Kind == OwnerKind.Docker;
    public string Source => IsDocker ? "Docker" : "WSL";
    public TextAlignment ValueAlignment => Loc.Language == AppLanguage.Persian ? TextAlignment.Right : TextAlignment.Left;
    public string Protocol => Port.Protocol == PortProtocol.Tcp ? "TCP" : "UDP";
    public string Windows => Port.WindowsPort?.ToString() ?? "—";
    public bool CanCheck => Port.WindowsPort.HasValue;
    public bool Unmapped => !CanCheck;
    public string Binding => IsDocker ? Port.Address : Port.RelayPid is int pid
        ? Loc.Format("Containers.Relay", pid) : Loc["Containers.Unknown"];
    public string Target => $"{Port.GuestPort}/{Protocol}";
    public string Detail => IsDocker && Port.Project is not null ? $"Docker · {Port.Project}" : Source;
    public string Service => Port.Service ?? Port.Image ?? Loc["PidLookup.Unavailable"];
    public string ServiceDetail => IsDocker
        ? (Port.Service is null ? Port.ContainerId : Port.Image) ?? ""
        : Port.LinuxPid is int pid ? $"PID {pid}" : "";
    public string LinuxAddress => IsDocker ? "" : Port.Address;
    public string Mapping => string.Join("  ·  ", new[] { $"Windows {Windows} ({Binding})", Detail,
        Port.Name, Service, ServiceDetail, Target, LinuxAddress }.Where(text => text.Length > 0));
    public string CheckLabel => $"{Loc["Shell.Nav.PortCheck"]} {Windows}/{Protocol}";
    public string CopyLabel => Loc["Containers.Copy"];
}

public sealed partial class ContainerDashboardViewModel(
    ContainerPortReader reader, ILocalizer loc, ShellViewModel shell) : ObservableObject
{
    private ContainerSnapshot? _snapshot;
    private ContainerPortRow[] _all = [];
    private DateTime _updated;

    public ILocalizer Loc => loc;
    public string Title => loc["Shell.Nav.Containers"];
    public string RefreshLabel => loc["AllPorts.Refresh"];
    public string SearchLabel => loc["Containers.Search"];
    public string SourcesLabel => loc["Containers.Sources"];
    public string ProtocolLabel => loc["AllPorts.Filter.Protocol"];
    public string AllProtocolsLabel => loc["Containers.Protocols"];
    public string HostLabel => loc["Containers.Host"];
    public string InstanceLabel => loc["Containers.Instance"];
    public string ServiceLabel => loc["Containers.Service"];
    public string TargetLabel => loc["Containers.Target"];
    public string Hint => loc["Containers.Hint"];
    public string Copied => loc["PortCheck.Copied"];
    public string CopyFailed => loc["Containers.CopyFailed"];

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial int SourceIndex { get; set; }

    [ObservableProperty]
    public partial int ProtocolIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText), nameof(IsEmpty), nameof(EmptyText))]
    public partial ContainerPortRow[] Rows { get; private set; } = [];

    public bool IsEmpty => _snapshot is not null && Rows.Length == 0;
    public string CountText => _snapshot is null ? "" : loc.Format("Containers.Count", Rows.Length, _all.Length);
    public string EmptyText => loc[_all.Length == 0 ? "Containers.Empty" : "Containers.NoMatch"];
    public string UpdatedText => _snapshot is null ? "" : loc.Format("Containers.Updated", _updated.ToString("HH:mm:ss"));
    public string DockerStatus => Describe(_snapshot?.Docker, "Docker");
    public string WslStatus => Describe(_snapshot?.Wsl, "Wsl");
    public bool DockerWarning => _snapshot?.Docker.Status is not (null or ContainerStatus.Ready);
    public bool WslWarning => _snapshot?.Wsl.Status is not (null or ContainerStatus.Ready);

    private string Describe(ContainerSource? data, string source)
    {
        if (data is null)
            return loc["AllPorts.Loading"];
        if (data.Status == ContainerStatus.TimedOut)
            return loc["Containers.TimedOut"];
        if (data.Status == ContainerStatus.Remote)
            return loc["Containers.Remote"];
        if (data.Status is ContainerStatus.Missing or ContainerStatus.Unavailable)
            return loc[$"Containers.{source}.{data.Status}"];

        var text = loc.Format($"Containers.{source}.Summary", data.Instances.Length, data.Ports.Length);
        if (data.FailedInstances is { Length: > 0 } failed)
            return $"{text}\n{loc.Format("Containers.Wsl.Failed", string.Join(", ", failed))}";
        return data.Status == ContainerStatus.Partial ? $"{text}\n{loc["Containers.Partial"]}" : text;
    }

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken ct)
    {
        var result = await Task.Run(() => reader.ReadAsync(ct), ct);
        if (ct.IsCancellationRequested)
            return;

        _snapshot = result;
        _updated = DateTime.Now;
        _all = result.Docker.Ports.Concat(result.Wsl.Ports)
            .Select(port => new ContainerPortRow(port, loc)).ToArray();
        Filter();
        OnPropertyChanged(string.Empty);
    }

    partial void OnSearchTextChanged(string value) => Filter();
    partial void OnSourceIndexChanged(int value) => Filter();
    partial void OnProtocolIndexChanged(int value) => Filter();

    public void OpenForPort(int port, PortProtocol protocol)
    {
        SourceIndex = 0;
        ProtocolIndex = protocol == PortProtocol.Tcp ? 1 : 2;
        SearchText = $":{port}";
        shell.SelectPage("Containers");
    }

    private void Filter()
    {
        var query = SmartSearchQuery.NormalizeDigits(SearchText.Trim());
        int? host = query.StartsWith(':') && int.TryParse(query.AsSpan(1), out var port) ? port : null;
        Rows = _all.Where(r =>
            (SourceIndex == 0 || SourceIndex == (r.IsDocker ? 1 : 2)) &&
            (ProtocolIndex == 0 || ProtocolIndex == (r.Port.Protocol == PortProtocol.Tcp ? 1 : 2)) &&
            (host.HasValue ? r.Port.WindowsPort == host : query.Length == 0 || r.Mapping.Contains(query, StringComparison.OrdinalIgnoreCase)
                || r.Port.ContainerId?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)).ToArray();
    }

    [RelayCommand]
    private void CheckPort(ContainerPortRow row)
    {
        if (row.Port.WindowsPort is int port)
            shell.NavigateToPortCheck(port, row.Port.Protocol);
    }
}
