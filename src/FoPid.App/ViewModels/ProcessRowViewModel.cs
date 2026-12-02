using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;
using ProcessModel = FoPid.Core.Model.ProcessInfo;

namespace FoPid.App.ViewModels;

public sealed partial class ProcessRowViewModel : ObservableObject
{
    private readonly ILocalizer _localizer;
    private readonly Func<RemediationOption, Task> _executeRemediationAsync;
    private readonly Action? _onCopied;

    public ProcessRowViewModel(
        ProcessModel process,
        ILocalizer localizer,
        Func<RemediationOption, Task> executeRemediationAsync,
        Action? onCopied = null)
    {
        Process = process;
        _localizer = localizer;
        _executeRemediationAsync = executeRemediationAsync;
        _onCopied = onCopied;
    }

    public ProcessModel Process { get; }

    public string DisplayName => $"{Process.Name} (PID {Process.ProcessId})";

    public string? ExecutablePath => Process.ExecutablePath;

    public string? CommandLine => Process.CommandLine;

    public string? UserName => Process.UserName ?? "—";

    public string StartTimeText => Process.StartTime?.ToString("g") ?? "—";

    public bool IsElevated => Process.IsElevated == true;

    public bool CanEndTask => !Process.IsProtected;

    public bool HasServices => Process.Services.Count > 0;

    public string ServiceBadgesText =>
        string.Join(" · ", Process.Services.Select(s => s.DisplayName));

    public IReadOnlyList<ServiceInfo> StoppableServices =>
        Process.Services.Where(s => s.CanStop).ToList();

    public bool HasStoppableServices => StoppableServices.Count > 0;

    public string EndTaskLabel => _localizer["PortCheck.Action.EndTask"];

    public string EndTreeLabel => _localizer["PortCheck.Action.EndTree"];

    public string StopServiceLabel => _localizer["PortCheck.Action.StopService"];

    public string OpenLocationLabel => _localizer["PortCheck.Action.OpenLocation"];

    public string CopyPidLabel => _localizer["PortCheck.Action.CopyPid"];

    public string CopyCommandLineLabel => _localizer["PortCheck.Action.CopyCommandLine"];

    public string MoreLabel => _localizer["PortCheck.More"];

    [RelayCommand(CanExecute = nameof(CanExecuteEndTask))]
    private Task EndTaskAsync() =>
        _executeRemediationAsync(CreateKillOption(entireTree: false));

    [RelayCommand(CanExecute = nameof(CanExecuteEndTask))]
    private Task EndTreeAsync() =>
        _executeRemediationAsync(CreateKillOption(entireTree: true));

    [RelayCommand]
    private async Task StopServiceAsync(ServiceInfo service)
    {
        var option = new RemediationOption(
            "STOP_SERVICE",
            "Remediation.StopService.Title",
            "Remediation.StopService.Description",
            service.DisplayName,
            RequiresElevation: true,
            RequiresReboot: false,
            Risk: RemediationRisk.Medium,
            "Remediation.StopService.Confirm",
            (string[])[$"sc stop {service.ServiceName}"]);

        await _executeRemediationAsync(option);
    }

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

    private bool CanExecuteEndTask() => !Process.IsProtected;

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
                (string[])[$"taskkill /PID {Process.ProcessId} /T"])
            : new RemediationOption(
                "KILL_PROCESS",
                "Remediation.KillProcess.Title",
                "Remediation.KillProcess.Description",
                $"PID {Process.ProcessId} ({Process.Name})",
                RequiresElevation: Process.IsElevated == true,
                RequiresReboot: false,
                Risk: RemediationRisk.High,
                "Remediation.KillProcess.Confirm",
                (string[])[$"taskkill /PID {Process.ProcessId}"]);
}
