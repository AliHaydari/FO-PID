using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Remediation;

namespace FoPid.App.ViewModels;

public sealed record ProcessDetail(string Label, string Value);

public sealed partial class PidLookupViewModel(
    ProcessLookup lookup, IRemediationExecutor executor, IDialogService dialogs, ILocalizer localizer) : ObservableObject
{
    private string? _statusKey;
    private int _statusPid;

    public ILocalizer Loc => localizer;
    public string Title => Loc["Shell.Nav.PidLookup"];
    public string PidLabel => Loc["PidLookup.Pid"];
    public string SearchLabel => Loc["PidLookup.Search"];
    public string SocketsLabel => Loc["PidLookup.Sockets"];
    public string CloseLabel => Loc["PidLookup.Close"];
    public string ForceLabel => Loc["PidLookup.Force"];

    [ObservableProperty]
    public partial string PidText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLookup), nameof(CanClose), nameof(CanForceEnd))]
    public partial bool IsBusy { get; set; }

    public string? StatusText => _statusKey is { } key ? Loc.Format(key, _statusPid) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(Heading), nameof(Details), nameof(SocketRows),
        nameof(SocketNotice), nameof(ActionNotice), nameof(CanClose), nameof(CanForceEnd))]
    public partial ProcessLookupResult? Result { get; set; }

    public bool HasResult => Result is not null;
    public bool CanLookup => !IsBusy;
    public bool CanForceEnd => !IsBusy && Result?.Process is { StartTime: not null, IsProtected: false } process
        && process.ProcessId != Environment.ProcessId;
    public bool CanClose => CanForceEnd && Result!.Process.HasMainWindow;
    public string? Heading => Result is { Process: var process } ? $"{process.Name} (PID {process.ProcessId})" : null;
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
        new(Loc["PidLookup.Path"], process.ExecutablePath ?? Loc["PidLookup.Unavailable"]),
        new(Loc["PidLookup.Started"], process.StartTime?.ToString("g") ?? Loc["PidLookup.Unavailable"]),
        new(Loc["PidLookup.User"], process.UserName ?? Loc["PidLookup.Unavailable"]),
        new(Loc["PidLookup.Services"], process.Services.Count == 0
            ? Loc["PidLookup.NoServices"]
            : string.Join(" · ", process.Services.Select(service => service.DisplayName))),
    ];

    public string[] SocketRows => Result?.Sockets.Select(FormatSocket).ToArray() ?? [];

    partial void OnPidTextChanged(string value)
    {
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
        var digits = string.Concat(PidText.Trim().Select(c => char.IsDigit(c) ? (char)('0' + char.GetNumericValue(c)) : c));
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
            var body = Loc.Format(force ? "PidLookup.ConfirmForce" : "PidLookup.ConfirmClose", target.Name, target.ProcessId);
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
