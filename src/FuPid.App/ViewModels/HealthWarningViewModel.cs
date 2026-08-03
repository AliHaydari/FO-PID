using CommunityToolkit.Mvvm.Input;
using FuPid.Core.Model;

namespace FuPid.App.ViewModels;

public sealed class HealthWarningViewModel
{
    public HealthWarningViewModel(
        SystemHealthWarning warning,
        string title,
        string detail,
        string? actionTitle,
        IAsyncRelayCommand<RemediationOption> executeCommand)
    {
        Warning = warning;
        Title = title;
        Detail = detail;
        ActionTitle = actionTitle;
        Fix = warning.Fix;
        ExecuteCommand = warning.Fix is null
            ? null
            : new AsyncRelayCommand(() => executeCommand.ExecuteAsync(warning.Fix!));
    }

    public SystemHealthWarning Warning { get; }

    public string Title { get; }

    public string Detail { get; }

    public string? ActionTitle { get; }

    public RemediationOption? Fix { get; }

    public IAsyncRelayCommand? ExecuteCommand { get; }

    public bool HasAction => Fix is not null;
}
