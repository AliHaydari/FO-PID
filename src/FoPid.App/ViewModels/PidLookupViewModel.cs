using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Remediation;
using Microsoft.UI.Xaml;

namespace FoPid.App.ViewModels;

public sealed record ProcessDetail(string Label, string Value);
public sealed record ProcessLink(int Pid, string Title, string ListeningPorts, string? Target, DateTime? Started,
    Thickness Indent, IAsyncRelayCommand<int> OpenCommand, bool CanOpen, ILocalizer Loc)
{
    public string Ports => ListeningPorts.Length == 0 ? Loc["PidLookup.NoListeners"] : ListeningPorts;
    public int InstanceCount { get; init; }
    public bool IsDuplicate => InstanceCount > 1;
    public bool IsOlder { get; init; }
    public bool IsRelativeMatch { get; init; }
    public bool PossibleLeftover { get; init; }
    public int? ParentPid { get; init; }
    public bool ParentExited { get; init; }
    public string? ParentTitle { get; init; }
    public string? Uptime { get; init; }
    private string ParentText => ParentTitle ?? (ParentPid is not { } id ? Loc["PidLookup.Unavailable"]
        : ParentExited ? Loc.Format("PidLookup.ParentExited", id) : $"PID {id} · {Loc["PidLookup.Unavailable"]}");
    public string? Context => InstanceCount == 0 ? null
        : $"{Loc.Format("PidLookup.Runtime", Uptime ?? Loc["PidLookup.Unavailable"])}  ·  {Loc["PidLookup.Parent"]} · {ParentText}";
    public string? Finding
    {
        get
        {
            if (!IsDuplicate)
                return PossibleLeftover ? Loc["PidLookup.Leftover"] : null;
            var label = Loc.Format(IsRelativeMatch ? "PidLookup.RelativeMatch" : "PidLookup.SamePath", InstanceCount);
            if (IsOlder)
                label += $" · {Loc["PidLookup.Older"]}";
            if (PossibleLeftover)
                label += $" · {Loc["PidLookup.Leftover"]}";
            return label;
        }
    }
    public string Summary => Started is { } time ? $"{Ports}  ·  {time:g}" : Ports;
    public string AccessibleName => $"{Title} · {Summary} {Context} {Target} {Finding}".TrimEnd();
    public override string ToString() => $"{Title} · {Summary}";
}
public sealed record ProcessSocket(SocketOwner Socket, string Text, string CheckLabel)
{
    public override string ToString() => Text;
}

public sealed partial class PidLookupViewModel(
    ProcessLookup lookup, IRemediationExecutor executor, IDialogService dialogs, ILocalizer localizer) : ObservableObject
{
    private string? _statusKey;
    private int _statusPid;
    private bool _showingListeners;

    public ILocalizer Loc => localizer;
    public string Title => Loc["Shell.Nav.PidLookup"];
    public string PidLabel => Loc["PidLookup.Pid"];
    public string SearchLabel => Loc["PidLookup.Search"];
    public string SocketsLabel => Loc["PidLookup.Sockets"];
    public string DotnetLabel => Loc["PidLookup.Dotnet"];
    public string ListenersLabel => Loc["PidLookup.Listeners"];
    public string ReviewHint => Loc["PidLookup.ReviewHint"];
    public string FilterLabel => Loc["PidLookup.Filter"];
    public string TreeLabel => Loc["PidLookup.Tree"];
    public string CloseLabel => Loc["PidLookup.Close"];
    public string ForceLabel => Loc["PidLookup.Force"];

    [ObservableProperty]
    public partial string PidText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLookup), nameof(CanClose), nameof(CanForceEnd))]
    public partial bool IsBusy { get; set; }

    public string? StatusText => _statusKey is { } key ? Loc.Format(key, _statusPid) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(Heading), nameof(Details), nameof(SocketRows), nameof(Tree),
        nameof(SocketNotice), nameof(ActionNotice), nameof(CanClose), nameof(CanForceEnd))]
    public partial ProcessLookupResult? Result { get; set; }

    public bool HasResult => Result is not null;
    public bool CanLookup => !IsBusy;
    public bool CanForceEnd => !IsBusy && Result?.Process is { StartTime: not null, IsProtected: false } process
        && process.ProcessId != Environment.ProcessId;
    public bool CanClose => CanForceEnd && Result!.Process.HasMainWindow;
    public string? Heading => Result is { Process: var process } ? ProcessLabel.From(process).Heading(process.ProcessId) : null;
    public string? SocketNotice => Result?.Sockets.Count == 0 ? Loc["PidLookup.NoSockets"] : null;
    public string? ActionNotice => Result?.Process switch
    {
        { IsProtected: true } => Loc["PidLookup.Outcome.Blocked"],
        { ProcessId: var pid } when pid == Environment.ProcessId => Loc["PidLookup.Outcome.Blocked"],
        { StartTime: null } => Loc["PidLookup.IdentityUnavailable"],
        { HasMainWindow: false } => Loc["PidLookup.Outcome.NoWindow"],
        _ => null,
    };

    public ProcessDetail[] Details => Result is not { Process: var process } ? [] :
    [
        .. ProcessLabel.From(process).Target is { } path
            ? new[] { new ProcessDetail(Loc["PidLookup.Target"], path) } : [],
        new(Loc["PidLookup.Path"], process.ExecutablePath ?? Loc["PidLookup.Unavailable"]),
        new(Loc["PidLookup.Started"], process.StartTime?.ToString("g") ?? Loc["PidLookup.Unavailable"]),
        new(Loc["PidLookup.User"], process.UserName ?? Loc["PidLookup.Unavailable"]),
        new(Loc["PidLookup.Services"], process.Services.Count == 0
            ? Loc["PidLookup.NoServices"]
            : string.Join(" · ", process.Services.Select(service => service.DisplayName))),
    ];

    public ProcessSocket[] SocketRows => Result?.Sockets.Select(s =>
        new ProcessSocket(s, FormatSocket(s), Loc["Shell.Nav.PortCheck"])).ToArray() ?? [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHosts), nameof(FilteredHosts), nameof(FilterNotice),
        nameof(AllHostsLabel), nameof(DuplicatesLabel), nameof(LeftoversLabel))]
    public partial ProcessLink[] Hosts { get; private set; } = [];

    public bool HasHosts => Hosts.Length > 0;
    public string AllHostsLabel => Loc.Format(_showingListeners ? "PidLookup.AllOwners" : "PidLookup.AllDotnet", Hosts.Length);
    public string DuplicatesLabel => Loc.Format("PidLookup.Duplicates", Hosts.Count(h => h.IsDuplicate));
    public string LeftoversLabel => Loc.Format("PidLookup.Leftovers", Hosts.Count(h => h.PossibleLeftover));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredHosts), nameof(FilterNotice))]
    public partial int ReviewFilterIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredHosts), nameof(FilterNotice))]
    public partial string HostFilter { get; set; } = string.Empty;

    public ProcessLink[] FilteredHosts
    {
        get
        {
            var term = SmartSearchQuery.NormalizeDigits(HostFilter.Trim());
            var rows = ReviewFilterIndex switch
            {
                1 => Hosts.Where(h => h.IsDuplicate),
                2 => Hosts.Where(h => h.PossibleLeftover),
                _ => Hosts.AsEnumerable()
            };
            return rows.Where(h => term.Length == 0 || h.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || h.Target?.Contains(term, StringComparison.OrdinalIgnoreCase) == true
                || h.Ports.Contains(term, StringComparison.OrdinalIgnoreCase)
                || h.ParentTitle?.Contains(term, StringComparison.OrdinalIgnoreCase) == true
                || h.ParentPid?.ToString(CultureInfo.InvariantCulture) == term).ToArray();
        }
    }

    public string? FilterNotice => HasHosts && FilteredHosts.Length == 0 ? Loc["PidLookup.NoMatch"] : null;

    public ProcessLink[] Tree
    {
        get
        {
            if (Result is not { } current)
                return [];
            var rows = new List<ProcessLink>();
            if (current.Parent is { } parent)
                rows.Add(Link(parent, "Parent"));
            int depth = rows.Count;
            rows.Add(Link(current, "Current", depth));
            rows.AddRange(current.Children.Select(child => Link(child, "Child", depth + 1)));
            return rows.ToArray();
        }
    }

    private ProcessLink Link(ProcessLookupResult result, string? relation = null, int depth = 0, ProcessLabel? label = null)
    {
        var process = result.Process;
        label ??= ProcessLabel.From(process);
        var title = label.Heading(process.ProcessId);
        if (relation is not null)
            title = $"{Loc[$"PidLookup.{relation}"]} · {title}";
        var ports = result.Sockets.Where(s => PortDiagnosticEngine.IsListener(s, s.Protocol))
            .Select(s => $"{s.LocalPort}/{s.Protocol.ToString().ToUpperInvariant()}").Distinct();
        var summary = string.Join(", ", ports);
        var path = relation is null && label.Target != Path.GetFileName(label.Target) ? label.Target : null;
        return new(process.ProcessId, title, summary, path, process.StartTime,
            new Thickness(depth * 20, 0, 0, 0), OpenProcessCommand, relation != "Current", Loc);
    }

    [RelayCommand]
    private async Task OpenProcessAsync(int pid)
    {
        if (IsBusy)
            return;
        PidText = pid.ToString(CultureInfo.InvariantCulture);
        await LookupAsync();
    }

    [RelayCommand]
    private Task ListDotnetAsync() => ListHostsAsync(listeners: false);

    [RelayCommand]
    private Task ListListenersAsync() => ListHostsAsync(listeners: true);

    private async Task ListHostsAsync(bool listeners)
    {
        if (IsBusy)
            return;

        PidText = string.Empty;
        Result = null;
        Hosts = [];
        HostFilter = string.Empty;
        ReviewFilterIndex = 0;
        SetStatus(null);
        IsBusy = true;
        try
        {
            var hosts = await Task.Run(() => listeners ? lookup.FindListeners() : lookup.FindDotnet());
            _showingListeners = listeners;
            Hosts = ReviewHosts(hosts, DateTime.Now);
            if (!HasHosts)
                SetStatus(listeners ? "PidLookup.NoOwners" : "PidLookup.NoDotnet");
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or System.Management.ManagementException
            or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            SetStatus("PidLookup.SearchFailed");
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnPidTextChanged(string value)
    {
        Hosts = [];
        Result = null;
        SetStatus(null);
    }

    [RelayCommand]
    private async Task LookupAsync()
    {
        if (IsBusy)
            return;

        Result = null;
        SetStatus(null);
        var digits = SmartSearchQuery.NormalizeDigits(PidText.Trim());
        if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) || pid <= 0)
        {
            SetStatus("PidLookup.InvalidPid");
            return;
        }

        IsBusy = true;
        try
        {
            Result = await Task.Run(() => lookup.Find(pid));
            if (Result is null)
                SetStatus("PidLookup.NotFound", pid);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            SetStatus("PidLookup.SearchFailed");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task CloseAsync() => ChangeProcessAsync(force: false);

    [RelayCommand]
    private Task ForceEndAsync() => ChangeProcessAsync(force: true);

    private async Task ChangeProcessAsync(bool force)
    {
        if (!(force ? CanForceEnd : CanClose) || Result is not { Process: var target })
            return;

        IsBusy = true;
        try
        {
            var label = force ? ForceLabel : CloseLabel;
            var body = Loc.Format(force ? "PidLookup.ConfirmForce" : "PidLookup.ConfirmClose", ProcessLabel.From(target).Name, target.ProcessId);
            if (target.Services.Count > 0 || ProtectedProcesses.IsWarned(target.Name))
                body += "\n\n" + Loc["PidLookup.ServiceWarning"];

            if (!await dialogs.ShowConfirmationAsync(label, body, label, Loc["Dialog.Cancel"]))
                return;

            var outcome = await Task.Run(() => executor.CloseProcess(target, force));
            if (outcome is ProcessCloseOutcome.Exited or ProcessCloseOutcome.TargetChanged)
                Result = null;
            SetStatus($"PidLookup.Outcome.{outcome}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetStatus(string? key, int pid = 0)
    {
        _statusKey = key;
        _statusPid = pid;
        OnPropertyChanged(nameof(StatusText));
    }

    private static string FormatSocket(SocketOwner socket)
    {
        static string Endpoint(string address, int port, bool ipv6) =>
            ipv6 ? $"[{address}]:{port}" : $"{address}:{port}";

        var row = $"{socket.Protocol.ToString().ToUpperInvariant()}  {Endpoint(socket.LocalAddress, socket.LocalPort, socket.IsIPv6)}";
        if (socket.RemoteAddress is { } remote)
            row += $" → {Endpoint(remote, socket.RemotePort, socket.IsIPv6)}";
        return socket.Protocol == PortProtocol.Tcp ? $"{row}  ·  {socket.State}" : row;
    }
}
