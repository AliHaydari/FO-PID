using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Remediation;
using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;
using ProcessModel = FoPid.Core.Model.ProcessInfo;

namespace FoPid.App.ViewModels;

public sealed partial class ProcessRowViewModel : ObservableObject
{
    private readonly ILocalizer _localizer;
    private readonly Func<RemediationOption, Task> _executeRemediationAsync;
    private readonly Action? _onCopied;
    private readonly bool _canKill; // false for rows that do not hold the port (e.g. an outbound client on the same local port)

    public ProcessRowViewModel(
        ProcessModel process,
        ILocalizer localizer,
        Func<RemediationOption, Task> executeRemediationAsync,
        IAsyncRelayCommand<int> openPidLookupCommand,
        Action? onCopied = null,
        bool canKill = true)
    {
        _canKill = canKill;
        Process = process;
        _localizer = localizer;
        _executeRemediationAsync = executeRemediationAsync;
        OpenPidLookupCommand = openPidLookupCommand;
        _onCopied = onCopied;
    }

    public ProcessModel Process { get; }

    public string DisplayName => ProcessLabel.From(Process).Heading(Process.ProcessId);

    public string? ExecutablePath => Process.ExecutablePath;

    public string? CommandLine => Process.CommandLine;

    public string? UserName => Process.UserName;

    public string? StartTimeText => Process.StartTime?.ToString("g");

    public bool HasExecutablePath => !string.IsNullOrEmpty(Process.ExecutablePath);

    public bool HasCommandLine => !string.IsNullOrEmpty(Process.CommandLine);

    public bool HasUserName => !string.IsNullOrEmpty(Process.UserName);

    public bool HasStartTime => Process.StartTime is not null;

    public bool HasUserOrStartTime => HasUserName || HasStartTime;

    public bool IsExecutablePathMissing => !HasExecutablePath;

    public string DetailsUnavailableText => _localizer["PortCheck.Process.DetailsUnavailable"];

    public bool IsElevated => Process.IsElevated == true;

    public bool CanEndTask => _canKill && !Process.IsProtected;

    // Sensitive but killable processes (svchost, explorer) keep End task behind the "..." menu.
    public bool ShowKillInMenu => CanEndTask && ProtectedProcesses.IsWarned(Process.Name);

    public bool ShowKillButtons => _canKill && !ShowKillInMenu;

    public bool HasServices => Process.Services.Count > 0;

    public string ServiceBadgesText =>
        string.Join(" · ", Process.Services.Select(s => s.DisplayName));

    public string EndTaskLabel => _localizer["PortCheck.Action.EndTask"];

    public string EndTreeLabel => _localizer["PortCheck.Action.EndTree"];

    public string OpenLocationLabel => _localizer["PortCheck.Action.OpenLocation"];

    public string CopyPidLabel => _localizer["PortCheck.Action.CopyPid"];

    public string PidLookupLabel => _localizer["Shell.Nav.PidLookup"];

    public IAsyncRelayCommand<int> OpenPidLookupCommand { get; }

    public string CopyCommandLineLabel => _localizer["PortCheck.Action.CopyCommandLine"];

    public string MoreLabel => _localizer["PortCheck.More"];

    [RelayCommand(CanExecute = nameof(CanExecuteEndTask))]
    private Task EndTaskAsync() =>
        _executeRemediationAsync(CreateKillOption(entireTree: false));

    [RelayCommand(CanExecute = nameof(CanExecuteEndTask))]
    private Task EndTreeAsync() =>
        _executeRemediationAsync(CreateKillOption(entireTree: true));

    [RelayCommand]
    private void OpenLocation()
    {
        if (string.IsNullOrEmpty(Process.ExecutablePath))
            return;

        System.Diagnostics.Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{Process.ExecutablePath}\"",
            UseShellExecute = true,
        });
    }

    [RelayCommand]
    private void CopyPid()
    {
        var package = new DataPackage();
        package.SetText(Process.ProcessId.ToString());
        Clipboard.SetContent(package);
        _onCopied?.Invoke();
    }

    [RelayCommand]
    private void CopyCommandLine()
    {
        if (string.IsNullOrEmpty(Process.CommandLine))
            return;

        var package = new DataPackage();
        package.SetText(Process.CommandLine);
        Clipboard.SetContent(package);
        _onCopied?.Invoke();
    }

    private bool CanExecuteEndTask() => CanEndTask;

    private RemediationOption CreateKillOption(bool entireTree) =>
        entireTree
            ? new RemediationOption(
                "KILL_PROCESS_TREE",
                "Remediation.KillProcessTree.Title",
                "Remediation.KillProcessTree.Description",
                $"PID {Process.ProcessId} ({Process.Name})",
                RequiresElevation: Process.IsElevated == true,
                RequiresReboot: false,
                Risk: RemediationRisk.High,
                "Remediation.KillProcessTree.Confirm",
                [])
            : new RemediationOption(
                "KILL_PROCESS",
                "Remediation.KillProcess.Title",
                "Remediation.KillProcess.Description",
                $"PID {Process.ProcessId} ({Process.Name})",
                RequiresElevation: Process.IsElevated == true,
                RequiresReboot: false,
                Risk: RemediationRisk.High,
                "Remediation.KillProcess.Confirm",
                []);
}
