using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Services;

namespace FoPid.App.ViewModels;

public partial class PortCheckViewModel
{
    private CancellationTokenSource? _profileCts;
    private DateTimeOffset? _lastProjectCheck;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleProjectWatchCommand), nameof(CheckProfileCommand))]
    [NotifyPropertyChangedFor(nameof(ProjectWatchLabel), nameof(ProjectWatchStatus), nameof(ShowCompactPort))]
    public partial bool IsProjectWatching { get; private set; }

    public bool ShowCompactPort => !IsProjectWatching;
    public string ProjectWatchLabel => _localizer[IsProjectWatching ? "ProjectWatch.Stop" : "ProjectWatch.Start"];
    public string ProjectWatchStatus => !IsProjectWatching ? string.Empty : _lastProjectCheck is { } time
        ? _localizer.Format("Watch.Status", time.ToString("HH:mm:ss"))
        : _localizer["Watch.Starting"];

    public string CompactProjectSummary
    {
        get
        {
            var required = ProfileResults.Count(r => !r.ReportOnly);
            return required == 0
                ? _localizer.Format("ProjectWatch.ReportOnly", ProfileResults.Length)
                : _localizer.Format("ProjectWatch.Progress", ProfileResults.Count(r => r.Passed), required);
        }
    }

    private bool CanCheckProfile => SelectedProfile is { Ports.Count: > 0 } && !IsProfileChecking && !IsProjectWatching;
    private bool CanToggleProjectWatch => IsProjectWatching || CanCheckProfile;

    [RelayCommand(CanExecute = nameof(CanCheckProfile))]
    private Task CheckProfileAsync() => CanCheckProfile
        ? RunProfileAsync(SelectedProfile!, watch: false)
        : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanToggleProjectWatch))]
    private void ToggleProjectWatch()
    {
        if (IsProjectWatching)
            StopProfileCheck();
        else if (CanCheckProfile)
            _ = RunProfileAsync(SelectedProfile!, watch: true);
    }

    internal void StopProfileCheck()
    {
        var session = _profileCts;
        _profileCts = null;
        session?.Cancel();
        _lastProjectCheck = null;
        IsProjectWatching = false;
        IsProfileChecking = false;
    }

    private async Task RunProfileAsync(ProjectProfile profile, bool watch)
    {
        using var session = new CancellationTokenSource();
        _profileCts = session;
        var ct = session.Token;
        ProfileResults = [];
        IsProjectWatching = watch;
        try
        {
            while (true)
            {
                IsProfileChecking = true;
                var rows = await DiagnosePortsAsync(profile.Ports, ct);
                ct.ThrowIfCancellationRequested();

                if (watch && HasProfileResults)
                    NotifyProjectChanges(profile.Name, rows);

                ProfileResults = rows;
                if (!watch)
                    return;

                _lastProjectCheck = DateTimeOffset.Now;
                IsProfileChecking = false;
                OnPropertyChanged(nameof(ProjectWatchStatus));
                // Leave a full gap after slow batches instead of queuing more checks.
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Stopped or switched profiles.
        }
        finally
        {
            if (_profileCts == session)
                StopProfileCheck();
        }
    }

    private void NotifyProjectChanges(string name, ProfileResultRow[] rows)
    {
        // Task.WhenAll keeps the profile order even when diagnoses complete out of order.
        var changed = rows.Where((row, i) => i >= ProfileResults.Length || !row.SameState(ProfileResults[i])).ToArray();
        if (changed.Length == 0)
            return;

        var lines = changed.Take(3).Select(row =>
            $"{row.ServiceLabel} · {row.WatchResult}" + (row.Owner.Length == 0 ? "" : $" · {row.Owner}"));
        if (changed.Length > 3)
            lines = lines.Append(_localizer.Format("ProjectWatch.More", changed.Length - 3));
        _toast.Show($"FO-PID · {name}", string.Join(Environment.NewLine, lines));
    }
}
