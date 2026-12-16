using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Remediation;
using FoPid.Core.Reporting;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;

namespace FoPid.App.ViewModels;

public sealed record RecentCheck(int Port, PortProtocol Protocol)
{
    public string Label => $"{Port}/{(Protocol == PortProtocol.Udp ? "UDP" : "TCP")}";
}

public sealed record ExclusionRow(string Range, string Protocol, string IpVersion, string Administered);

public partial class PortCheckViewModel : ObservableObject
{
    private const int MaxRecents = 8;
    private int _copyNoticeVersion;
    private readonly IPortDiagnosticEngine _engine;
    private readonly IRemediationExecutor _executor;
    private readonly IFavoritesStore _favoritesStore;
    private readonly ISettingsStore _settingsStore;
    private readonly IDialogService _dialogService;
    private readonly ILocalizer _localizer;
    private readonly ShellViewModel _shell;
    private CancellationTokenSource? _checkCts;
    private PortDiagnosis? _previousDiagnosis;

    public PortCheckViewModel(
        IPortDiagnosticEngine engine,
        IRemediationExecutor executor,
        IFavoritesStore favoritesStore,
        ISettingsStore settingsStore,
        IDialogService dialogService,
        ILocalizer localizer,
        IFreePortFinder freePortFinder,
        IProfilesStore profilesStore,
        IToastService toast,
        ShellViewModel shell)
    {
        _shell = shell;
        _freePortFinder = freePortFinder;
        _profilesStore = profilesStore;
        _toast = toast;
        Profiles = new ObservableCollection<ProjectProfile>(_profilesStore.Load());
        _engine = engine;
        _executor = executor;
        _favoritesStore = favoritesStore;
        _settingsStore = settingsStore;
        _dialogService = dialogService;
        _localizer = localizer;

        Favorites = new ObservableCollection<FavoritePort>(_favoritesStore.Load());
        UpdateFavoriteState();
        ProcessRows = new ObservableCollection<ProcessRowViewModel>();
        HealthWarnings = new ObservableCollection<HealthWarningViewModel>();
        SystemWarnings = new ObservableCollection<HealthWarningViewModel>();
        RemediationActions = new ObservableCollection<RemediationOptionViewModel>();

        _localizer.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ILocalizer.Language))
                RefreshLocalizedProperties();
        };
    }

    public ILocalizer Loc => _localizer;

    public FlowDirection FlowDirection => _localizer.FlowDirection;

    public ObservableCollection<FavoritePort> Favorites { get; }

    private bool CanEditFavorites => !_favoritesStore.LoadFailed;
    private bool CanEditProfiles => !_profilesStore.LoadFailed;
    public bool HasStorageWarning => !CanEditProfiles || !CanEditFavorites;
    public string StorageWarning => HasStorageWarning
        ? _localizer.Format("PortCheck.ListLoadFailed", string.Join(", ", new[]
            { CanEditProfiles ? null : "profiles.json", CanEditFavorites ? null : "favorites.json" }
            .OfType<string>()))
        : "";

    public ObservableCollection<ProcessRowViewModel> ProcessRows { get; }

    public ObservableCollection<HealthWarningViewModel> HealthWarnings { get; }

    public ObservableCollection<HealthWarningViewModel> SystemWarnings { get; }

    public bool HasSystemWarnings => SystemWarnings.Count > 0;

    public string SystemStatusHeader => _localizer.Format("PortCheck.SystemStatus", SystemWarnings.Count);

    public string SystemStatusHint => _localizer["PortCheck.SystemStatus.Hint"];

    public ObservableCollection<RemediationOptionViewModel> RemediationActions { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecents))]
    public partial RecentCheck[] Recents { get; private set; } = [];

    public bool HasRecents => Recents.Length > 0;

    [ObservableProperty]
    public partial bool IsCopied { get; set; }

    [ObservableProperty]
    public partial double PortValue { get; set; } = 8081;

    [ObservableProperty]
    public partial int SelectedProtocolIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CompactStatus))]
    public partial bool IsChecking { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CompactStatus))]
    [NotifyCanExecuteChangedFor(nameof(CopyReportCommand), nameof(CopyMarkdownCommand),
        nameof(CopyJsonCommand), nameof(SaveReportCommand))]
    public partial bool HasDiagnosis { get; set; }

    [ObservableProperty]
    public partial PortDiagnosis? Diagnosis { get; set; }

    [ObservableProperty]
    public partial string? BeforeAfterText { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CompactStatus))]
    public partial string VerdictHeadline { get; set; } = string.Empty;

    public string CompactStatus => IsChecking ? CheckingLabel :
        HasDiagnosis ? VerdictHeadline : _localizer["Compact.Hint"];

    [ObservableProperty]
    public partial string? VerdictSubtitle { get; set; }

    [ObservableProperty]
    public partial bool IsFavorite { get; set; }

    public string Title => _localizer["PortCheck.Title"];

    public string PortLabel => _localizer["PortCheck.PortLabel"];

    public string ProtocolLabel => _localizer["PortCheck.Protocol"];

    public string TcpLabel => _localizer["PortCheck.Protocol.Tcp"];

    public string UdpLabel => _localizer["PortCheck.Protocol.Udp"];

    public string CheckButtonLabel => _localizer["PortCheck.CheckButton"];

    public string FavoriteLabel => _localizer["PortCheck.FavoriteToggle"];

    public string CopyReportLabel => _localizer["PortCheck.CopyReport"];

    public string EvidenceProcesses => _localizer["PortCheck.Evidence.Processes"];

    public string EvidenceSockets => _localizer["PortCheck.Evidence.Sockets"];

    public string EvidenceBindProbe => _localizer["PortCheck.Evidence.BindProbe"];

    public string EvidenceExclusions => _localizer["PortCheck.Evidence.Exclusions"];

    public string EvidenceHttpSys => _localizer["PortCheck.Evidence.HttpSys"];

    public string EvidenceUrlAclPortProxy => _localizer["PortCheck.Evidence.UrlAclPortProxy"];

    public string EvidenceDiagnostics => _localizer["PortCheck.Evidence.Diagnostics"];

    public string CopiedText => _localizer["PortCheck.Copied"];

    public string RecentLabel => _localizer["PortCheck.Recent"];

    public string CheckingLabel => _localizer["PortCheck.Checking"];

    public string DurationLabel => _localizer["PortCheck.Duration"];

    public string ElevationLabel => _localizer["PortCheck.Elevation"];

    public string RegistryReservedLabel => _localizer["PortCheck.RegistryReserved"];

    public string ColProtocol => _localizer["PortCheck.Column.Protocol"];

    public string ColLocal => _localizer["PortCheck.Column.Local"];

    public string ColRemote => _localizer["PortCheck.Column.Remote"];

    public string ColState => _localizer["PortCheck.Column.State"];

    public string ColPid => _localizer["PortCheck.Column.Pid"];

    public string ColEndpoint => _localizer["PortCheck.Column.Endpoint"];

    public string ColResult => _localizer["PortCheck.Column.Result"];

    public string ColNativeError => _localizer["PortCheck.Column.NativeError"];

    public string ColRange => _localizer["PortCheck.Column.Range"];

    public string ColIpVersion => _localizer["PortCheck.Column.IpVersion"];

    public string ColAdministered => _localizer["PortCheck.Column.Administered"];

    public string AdministeredYes => _localizer["Common.Administered.Yes"];

    public bool CanCheck => !IsChecking;

    partial void OnIsCheckingChanged(bool value) => OnPropertyChanged(nameof(CanCheck));

    public string AdministeredNo => _localizer["Common.Administered.No"];

    public string DiagnosticsDurationText =>
        Diagnosis is null ? string.Empty : $"{Diagnosis.Duration.TotalMilliseconds:F0} ms";

    public string DiagnosticsElevationText =>
        Diagnosis is null
            ? string.Empty
            : Diagnosis.WasElevated
                ? _localizer["Settings.Elevation.Admin"]
                : _localizer["Settings.Elevation.Standard"];

    public bool HasProcesses => Diagnosis?.Processes.Count > 0;

    public bool HasSockets => Diagnosis?.SocketOwners.Count > 0;

    public bool HasProbes => Diagnosis?.Probes.Count > 0;

    public bool HasExclusions => Diagnosis?.MatchingExclusions.Count > 0;

    public bool HasHttpSys => Diagnosis?.HttpSysRegistrations.Count > 0;

    public bool HasUrlAclPortProxyRegistry =>
        (Diagnosis?.MatchingUrlAcls.Count > 0)
        || (Diagnosis?.MatchingPortProxies.Count > 0)
        || Diagnosis?.IsInRegistryReservedPorts == true;

    public bool HasDiagnosticsDetails =>
        Diagnosis is not null
        && (Diagnosis.CollectionErrors.Count > 0 || Diagnosis.Duration > TimeSpan.Zero);

    public IReadOnlyList<SocketOwner>? SocketOwners => Diagnosis?.SocketOwners;

    public IReadOnlyList<BindProbeResult>? Probes => Diagnosis?.Probes;

    public IReadOnlyList<ExcludedPortRange>? MatchingExclusions => Diagnosis?.MatchingExclusions;

    public IReadOnlyList<ExclusionRow>? ExclusionRows =>
        Diagnosis?.MatchingExclusions
            .Select(r => new ExclusionRow(
                ExclusionRangeText(r),
                ExclusionProtocolText(r),
                ExclusionIpVersionText(r),
                ExclusionAdministeredText(r)))
            .ToList();

    public IReadOnlyList<string>? HttpSysLines =>
        Diagnosis?.HttpSysRegistrations
            .Select(r => $"{_localizer["PortCheck.Pid"]} {r.ProcessId} ({r.ImageName})")
            .ToList();

    public IReadOnlyList<UrlAclEntry>? MatchingUrlAcls => Diagnosis?.MatchingUrlAcls;

    public IReadOnlyList<PortProxyEntry>? MatchingPortProxies => Diagnosis?.MatchingPortProxies;

    public IReadOnlyList<string>? CollectionErrors => Diagnosis?.CollectionErrors;

    public bool IsRegistryReserved => Diagnosis?.IsInRegistryReservedPorts == true;

    public PortProtocol SelectedProtocol =>
        SelectedProtocolIndex == 1 ? PortProtocol.Udp : PortProtocol.Tcp;

    public static bool IsSameTarget(PortDiagnosis? diagnosis, double port, PortProtocol protocol) =>
        diagnosis is not null && diagnosis.Port == Math.Round(port) && diagnosis.Protocol == protocol;

    private void HideDiagnosisIfTargetChanged()
    {
        HasDiagnosis = IsSameTarget(Diagnosis, PortValue, SelectedProtocol);
        if (!HasDiagnosis)
            BeforeAfterText = null;

        _freePortsVersion++;
        ShowFreePorts = false;
        FreePorts.Clear();
    }

    partial void OnPortValueChanged(double value)
    {
        HideDiagnosisIfTargetChanged();
        UpdateFavoriteState();
        StopWatchIfTargetChanged();
    }

    partial void OnSelectedProtocolIndexChanged(int value)
    {
        HideDiagnosisIfTargetChanged();
        UpdateFavoriteState();
        StopWatchIfTargetChanged();
    }

    [RelayCommand]
    private async Task CheckAsync()
    {
        var port = (int)Math.Clamp(Math.Round(PortValue), 1, 65535);
        PortValue = port;
        var protocol = SelectedProtocol;

        _checkCts?.Cancel();
        using var checkCts = new CancellationTokenSource();
        _checkCts = checkCts;
        var ct = checkCts.Token;

        try
        {
            IsChecking = true;
            var result = await _engine.DiagnoseAsync(port, protocol, ct);
            if (!ct.IsCancellationRequested && ApplyDiagnosis(result))
                AddRecent(new RecentCheck(port, protocol));
        }
        catch (OperationCanceledException)
        {
            // Ignore
        }
        finally
        {
            if (_checkCts == checkCts)
            {
                _checkCts = null;
                IsChecking = false;
            }
        }
    }

    [RelayCommand]
    private async Task CheckFavoriteAsync(FavoritePort favorite)
    {
        PortValue = favorite.Port;
        SelectedProtocolIndex = favorite.Protocol == PortProtocol.Udp ? 1 : 0;
        await CheckCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task CheckRecentAsync(RecentCheck recent)
    {
        PortValue = recent.Port;
        SelectedProtocolIndex = recent.Protocol == PortProtocol.Udp ? 1 : 0;
        await CheckCommand.ExecuteAsync(null);
    }

    private void AddRecent(RecentCheck recent)
    {
        if (Recents.FirstOrDefault() == recent)
            return;

        // A detached ItemsRepeater can fail on a remove/insert pair after page navigation.
        Recents = [recent, .. Recents.Where(r => r != recent).Take(MaxRecents - 1)];
    }

    public async void ShowCopied()
    {
        IsCopied = true;
        var version = ++_copyNoticeVersion;
        await Task.Delay(2000);
        if (version == _copyNoticeVersion)
            IsCopied = false;
    }

    [RelayCommand(CanExecute = nameof(CanEditFavorites))]
    private async Task ToggleFavoriteAsync()
    {
        var port = (int)Math.Clamp(Math.Round(PortValue), 1, 65535);
        var protocol = SelectedProtocol;
        var existing = Favorites.FirstOrDefault(f => f.Port == port && f.Protocol == protocol);

        var updated = Favorites.ToList();
        if (existing is not null)
            updated.Remove(existing);
        else
        {
            var label = await _dialogService.PromptTextAsync(
                _localizer["PortCheck.FavoriteToggle"],
                _localizer["PortCheck.FavoriteLabelPrompt"],
                $"Port {port}",
                _localizer["Dialog.Confirm"],
                _localizer["Dialog.Cancel"]);
            if (string.IsNullOrWhiteSpace(label))
            {
                OnPropertyChanged(nameof(IsFavorite));
                return;
            }
            updated.Add(new FavoritePort { Port = port, Protocol = protocol, Label = label });
        }

        try
        {
            _favoritesStore.Save(updated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            OnPropertyChanged(nameof(IsFavorite));
            await _dialogService.ShowMessageAsync(
                _localizer["Dialog.Error"], _localizer["Favorite.SaveFailed"], _localizer["Dialog.Close"]);
            return;
        }
        if (existing is not null)
            Favorites.Remove(existing);
        else
            Favorites.Add(updated[^1]);
        UpdateFavoriteState();
    }

    [RelayCommand(CanExecute = nameof(HasDiagnosis))]
    private void CopyReport()
    {
        if (HasDiagnosis && Diagnosis is { } diagnosis)
            CopyText(PlainTextReportWriter.Write(diagnosis));
    }

    [RelayCommand]
    private Task ExecuteRemediationAsync(RemediationOption option) =>
        ExecuteRemediationInternalAsync(option);

    public Task ExecuteRemediationForProcessAsync(RemediationOption option) =>
        ExecuteRemediationInternalAsync(option);

    private async Task ExecuteRemediationInternalAsync(RemediationOption option)
    {
        var diagnosis = Diagnosis;
        if (diagnosis is null || !HasDiagnosis)
            return;

        if (option.Id == "COPY_COMMANDS")
        {
            var commands = string.Join(Environment.NewLine, option.EquivalentCommands);
            var package = new DataPackage();
            package.SetText(commands);
            Clipboard.SetContent(package);
            ShowCopied();
            return;
        }

        if (option.RequiresElevation && !_settingsStore.Load().AlwaysRunAsAdministrator)
        {
            // Elevation is handled by executor failure message when needed.
        }

        var confirm = _settingsStore.Load().ConfirmBeforeKill
            || option.Risk is RemediationRisk.High or RemediationRisk.Medium;

        if (confirm)
        {
            var targetName = option.Argument ?? string.Empty;
            if (option.Id is "KILL_PROCESS" or "KILL_PROCESS_TREE" && TryParseRemediationPid(targetName, out var pid)
                && diagnosis.Processes.FirstOrDefault(p => p.ProcessId == pid) is { } target)
                targetName = $"PID {pid} ({ProcessLabel.From(target).Name})";
            var processName = ResolveRemediationTargetProcessName(option, diagnosis);
            var showProtected = option.Id is "KILL_PROCESS" or "KILL_PROCESS_TREE"
                && ProtectedProcesses.IsWarned(processName);

            var body = $"{_localizer[option.DescriptionKey]}{Environment.NewLine}{Environment.NewLine}{targetName}";
            var approved = await _dialogService.ShowRemediationAsync(new RemediationDialogRequest(
                option,
                _localizer[option.TitleKey],
                body,
                _localizer["Dialog.Confirm"],
                option.Risk == RemediationRisk.High ? _localizer["Dialog.Close"] : _localizer["Dialog.Cancel"],
                showProtected,
                showProtected ? _localizer["Dialog.ProtectedProcessWarning"] : null,
                _localizer["Dialog.CommandsHeader"],
                _localizer["Common.Copy"],
                option.Risk == RemediationRisk.High ? _localizer["Dialog.RiskHigh"] : null));

            if (!approved || !IsSameTarget(diagnosis, PortValue, SelectedProtocol))
                return;
        }

        var before = diagnosis.Verdict;
        RemediationResult result;
        try
        {
            result = await _executor.ExecuteAsync(option, diagnosis, CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            await _dialogService.ShowMessageAsync(
                _localizer["Dialog.Error"],
                _localizer["Dialog.UacCancelled"],
                _localizer["Dialog.Close"]);
            return;
        }

        if (!result.Succeeded)
        {
            await _dialogService.ShowMessageAsync(
                _localizer["Dialog.Error"],
                result.Message,
                _localizer["Dialog.Close"]);
            return;
        }

        if (option.RequiresReboot)
        {
            await _dialogService.ShowMessageAsync(
                _localizer[option.TitleKey],
                _localizer["Dialog.RebootRequired"],
                _localizer["Dialog.Close"]);
        }

        if (result.RequiresReDiagnosis && IsSameTarget(diagnosis, PortValue, SelectedProtocol))
        {
            await CheckCommand.ExecuteAsync(null);
            if (HasDiagnosis && Diagnosis is { } after
                && IsSameTarget(after, diagnosis.Port, diagnosis.Protocol))
            {
                BeforeAfterText = _localizer.Format(
                    "PortCheck.BeforeAfter",
                    _localizer[$"Verdict.{before}.Short"],
                    _localizer[$"Verdict.{after.Verdict}.Short"]);
            }
        }
    }

    private bool ApplyDiagnosis(PortDiagnosis diagnosis, bool fromWatch = false)
    {
        if (!IsSameTarget(diagnosis, PortValue, SelectedProtocol))
            return false;

        var entry = IsWatching ? new TimelineEntry(diagnosis, _localizer, _lastWatch is null) : null;
        var previous = _lastWatch;
        if (entry is not null && previous is null && IsSameTarget(Diagnosis, diagnosis.Port, diagnosis.Protocol))
            previous = new TimelineEntry(Diagnosis!, _localizer, false);
        var changed = entry is not null && previous is not null && !entry.SameState(previous);

        var sameTarget = IsSameTarget(_previousDiagnosis, diagnosis.Port, diagnosis.Protocol);
        BeforeAfterText = sameTarget && diagnosis.Verdict != _previousDiagnosis!.Verdict
            ? _localizer.Format(
                "PortCheck.BeforeAfter",
                _localizer[$"Verdict.{_previousDiagnosis.Verdict}.Short"],
                _localizer[$"Verdict.{diagnosis.Verdict}.Short"])
            : null;

        _previousDiagnosis = diagnosis;
        Diagnosis = diagnosis;
        HasDiagnosis = true;

        VerdictHeadline = BuildHeadline(diagnosis);
        VerdictSubtitle = diagnosis.Verdict == PortVerdict.BlockedByExclusion
            ? _localizer["Verdict.BlockedByExclusion.Subtitle"]
            : null;

        ProcessRows.Clear();
        foreach (var proc in diagnosis.Processes)
        {
            ProcessRows.Add(new ProcessRowViewModel(
                proc,
                _localizer,
                ExecuteRemediationForProcessAsync,
                _shell.OpenPidLookupCommand,
                ShowCopied,
                canKill: RemediationPlanner.IsKillTarget(diagnosis, proc.ProcessId)));
        }

        RebuildWarnings(diagnosis);
        RebuildRemediations();
        NotifyEvidenceProperties();
        if (!fromWatch || previous is null || changed)
            RefreshSuggestions(diagnosis);
        NotifyExtraEvidence();

        if (entry is not null)
        {
            _lastWatch = entry;
            if (entry.IsInitial || changed)
                Timeline = [entry, .. Timeline.Take(TimelineLimit - 1)];
            if (changed)
                NotifyWatchChange(entry);
            OnPropertyChanged(nameof(WatchStatusText));
        }
        return true;
    }

    private void RebuildWarnings(PortDiagnosis diagnosis)
    {
        HealthWarnings.Clear();
        SystemWarnings.Clear();
        foreach (var original in diagnosis.Warnings)
        {
            // A fix already offered as a remediation card is not repeated on the warning.
            var warning = original.Fix is { } fix && diagnosis.Remediations.Any(r => r.Id == fix.Id)
                ? original with { Fix = null }
                : original;
            (IsSystemWide(warning.Id) ? SystemWarnings : HealthWarnings).Add(new HealthWarningViewModel(
                warning,
                WarningTitle(warning),
                WarningDetail(warning),
                warning.Fix is null ? null : RemediationTitle(warning.Fix),
                ExecuteRemediationCommand));
        }

        OnPropertyChanged(nameof(HasSystemWarnings));
        OnPropertyChanged(nameof(SystemStatusHeader));
    }

    private void RebuildRemediations()
    {
        RemediationActions.Clear();
        if (Diagnosis is null)
            return;

        var options = BuildCards(Diagnosis.Remediations);
        var primary = PickPrimary(options, Diagnosis.Verdict);

        foreach (var option in options)
        {
            RemediationActions.Add(new RemediationOptionViewModel(
                option,
                _localizer,
                ExecuteRemediationInternalAsync,
                option == primary));
        }
    }

    // Deleting a URL ACL or adding a firewall rule never frees a port, so neither is the recommended action.
    // The cause of an unexplained 10013 is unknown, so nothing is recommended for it.
    public static RemediationOption? PickPrimary(IReadOnlyList<RemediationOption> options, PortVerdict verdict) =>
        verdict is PortVerdict.Free or PortVerdict.BlockedPrivileged
            ? null
            : options
                .Where(o => o.Id is not ("COPY_COMMANDS" or "DELETE_URLACL" or "ADD_FIREWALL_RULE"))
                .OrderBy(o => o.Risk)
                .FirstOrDefault(o => o.Risk is RemediationRisk.Low or RemediationRisk.Medium);

    public static bool IsSystemWide(string warningId) =>
        warningId is "TCP_DYNAMIC_RANGE_ABNORMAL" or "MANY_HYPERV_EXCLUSIONS";

    // Killing lives in the process row, which has the process context; the CLI and reports still list it.
    public static IReadOnlyList<RemediationOption> BuildCards(IReadOnlyList<RemediationOption> remediations) =>
        AugmentRemediations(remediations.Where(r => r.Id is not ("KILL_PROCESS" or "KILL_PROCESS_TREE")).ToList());

    private static IReadOnlyList<RemediationOption> AugmentRemediations(
        IReadOnlyList<RemediationOption> remediations)
    {
        var list = remediations.ToList();
        var commands = remediations
            .SelectMany(r => r.EquivalentCommands)
            .Distinct()
            .ToList();

        if (commands.Count > 0 && list.All(r => r.Id != "COPY_COMMANDS"))
        {
            list.Add(new RemediationOption(
                "COPY_COMMANDS",
                "Remediation.CopyCommands.Title",
                "Remediation.CopyCommands.Description",
                null,
                RequiresElevation: false,
                RequiresReboot: false,
                Risk: RemediationRisk.Low,
                "Remediation.CopyCommands.Confirm",
                commands));
        }

        return list;
    }

    private string BuildHeadline(PortDiagnosis diagnosis)
    {
        var port = diagnosis.Port;
        if (diagnosis.Verdict == PortVerdict.OccupiedByProcess)
        {
            var owners = PortDiagnosticEngine.GetOwnerPids(diagnosis);
            if (owners.Length > 1)
                return _localizer.Format("Verdict.OccupiedByProcess.Shared", port, owners.Length);
            if (owners is [var pid] && diagnosis.Processes.FirstOrDefault(p => p.ProcessId == pid) is { } owner)
                return _localizer.Format("Verdict.OccupiedByProcess.Headline", port, ProcessLabel.From(owner).Name, pid);
            return _localizer.Format("Verdict.OccupiedByProcess.HeadlineUnknownOwner", port);
        }

        return diagnosis.Verdict switch
        {
            PortVerdict.Free => _localizer.Format("Verdict.Free.Headline", port),
            PortVerdict.OccupiedByHttpSys =>
                _localizer.Format(
                    "Verdict.OccupiedByHttpSys.Headline",
                    port,
                    Path.GetFileName(diagnosis.HttpSysRegistrations.FirstOrDefault()?.ImageName) is { Length: > 0 } image ? image : "<?>"),
            PortVerdict.BlockedByExclusion =>
                _localizer.Format("Verdict.BlockedByExclusion.Headline", port),
            PortVerdict.BlockedByReservation =>
                _localizer.Format("Verdict.BlockedByReservation.Headline", port),
            PortVerdict.BlockedPrivileged =>
                _localizer.Format("Verdict.BlockedPrivileged.Headline", port),
            PortVerdict.OccupiedByPortProxy =>
                _localizer.Format("Verdict.OccupiedByPortProxy.Headline", port),
            _ => _localizer.Format("Verdict.Indeterminate.Headline", port),
        };
    }

    private void UpdateFavoriteState()
    {
        var port = (int)Math.Clamp(Math.Round(PortValue), 1, 65535);
        IsFavorite = Favorites.Any(f => f.Port == port && f.Protocol == SelectedProtocol);
    }

    private void RefreshLocalizedProperties()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(WatchLabel));
        OnPropertyChanged(nameof(WatchStatusText));
        OnPropertyChanged(nameof(TimelineHint));
        OnPropertyChanged(nameof(ClearTimelineLabel));
        if (HasTimeline)
            Timeline = [.. Timeline];
        if (HasProfileResults)
            ProfileResults = [.. ProfileResults];
        OnPropertyChanged(nameof(PortLabel));
        OnPropertyChanged(nameof(ProtocolLabel));
        OnPropertyChanged(nameof(TcpLabel));
        OnPropertyChanged(nameof(UdpLabel));
        OnPropertyChanged(nameof(CheckButtonLabel));
        OnPropertyChanged(nameof(FavoriteLabel));
        OnPropertyChanged(nameof(StorageWarning));
        OnPropertyChanged(nameof(CopyReportLabel));
        OnPropertyChanged(nameof(EvidenceProcesses));
        OnPropertyChanged(nameof(EvidenceSockets));
        OnPropertyChanged(nameof(EvidenceBindProbe));
        OnPropertyChanged(nameof(EvidenceExclusions));
        OnPropertyChanged(nameof(EvidenceHttpSys));
        OnPropertyChanged(nameof(EvidenceUrlAclPortProxy));
        OnPropertyChanged(nameof(EvidenceDiagnostics));
        OnPropertyChanged(nameof(SystemStatusHeader));
        OnPropertyChanged(nameof(SystemStatusHint));
        OnPropertyChanged(nameof(ColProtocol));
        OnPropertyChanged(nameof(ColLocal));
        OnPropertyChanged(nameof(ColRemote));
        OnPropertyChanged(nameof(ColState));
        OnPropertyChanged(nameof(ColPid));
        OnPropertyChanged(nameof(ColEndpoint));
        OnPropertyChanged(nameof(ColResult));
        OnPropertyChanged(nameof(ColNativeError));
        OnPropertyChanged(nameof(ColRange));
        OnPropertyChanged(nameof(ColIpVersion));
        OnPropertyChanged(nameof(ColAdministered));
        OnPropertyChanged(nameof(AdministeredYes));
        OnPropertyChanged(nameof(AdministeredNo));
        OnPropertyChanged(nameof(DiagnosticsElevationText));
        OnPropertyChanged(nameof(CopiedText));
        OnPropertyChanged(nameof(RecentLabel));
        OnPropertyChanged(nameof(CheckingLabel));
        OnPropertyChanged(nameof(CompactStatus));
        OnPropertyChanged(nameof(DurationLabel));
        OnPropertyChanged(nameof(ElevationLabel));
        OnPropertyChanged(nameof(RegistryReservedLabel));
        OnPropertyChanged(nameof(ExclusionRows));
        OnPropertyChanged(nameof(HttpSysLines));

        if (Diagnosis is not null)
        {
            RebuildWarnings(Diagnosis);
            VerdictHeadline = BuildHeadline(Diagnosis);
            VerdictSubtitle = Diagnosis.Verdict == PortVerdict.BlockedByExclusion
                ? _localizer["Verdict.BlockedByExclusion.Subtitle"]
                : null;
        }

        RebuildRemediations();
        RefreshExtras();
    }

    private void NotifyEvidenceProperties()
    {
        OnPropertyChanged(nameof(HasProcesses));
        OnPropertyChanged(nameof(HasSockets));
        OnPropertyChanged(nameof(HasProbes));
        OnPropertyChanged(nameof(HasExclusions));
        OnPropertyChanged(nameof(HasHttpSys));
        OnPropertyChanged(nameof(HasUrlAclPortProxyRegistry));
        OnPropertyChanged(nameof(HasDiagnosticsDetails));
        OnPropertyChanged(nameof(SocketOwners));
        OnPropertyChanged(nameof(Probes));
        OnPropertyChanged(nameof(MatchingExclusions));
        OnPropertyChanged(nameof(ExclusionRows));
        OnPropertyChanged(nameof(HttpSysLines));
        OnPropertyChanged(nameof(MatchingUrlAcls));
        OnPropertyChanged(nameof(MatchingPortProxies));
        OnPropertyChanged(nameof(CollectionErrors));
        OnPropertyChanged(nameof(IsRegistryReserved));
        OnPropertyChanged(nameof(DiagnosticsDurationText));
        OnPropertyChanged(nameof(DiagnosticsElevationText));
    }

    public string WarningTitle(SystemHealthWarning warning) => _localizer[warning.TitleKey];

    public string WarningDetail(SystemHealthWarning warning) =>
        warning.DetailArgument is null
            ? _localizer[warning.DetailKey]
            : _localizer.Format(warning.DetailKey, warning.DetailArgument);

    public string RemediationTitle(RemediationOption option) => _localizer[option.TitleKey];

    public string ExclusionRangeText(ExcludedPortRange range) =>
        $"{range.StartPort}–{range.EndPort}";

    public string ExclusionProtocolText(ExcludedPortRange range) =>
        range.Protocol == PortProtocol.Tcp ? "TCP" : "UDP";

    public string ExclusionIpVersionText(ExcludedPortRange range) =>
        range.IsIPv6 ? "IPv6" : "IPv4";

    public string ExclusionAdministeredText(ExcludedPortRange range) =>
        _localizer[range.IsAdministered ? "PortCheck.Exclusion.Administered" : "PortCheck.Exclusion.Auto"];

    public string ProbeResultText(BindProbeResult probe) =>
        probe.Succeeded ? "Succeeded" : probe.SocketErrorName;

    private static string? ResolveRemediationTargetProcessName(
        RemediationOption option,
        PortDiagnosis? diagnosis)
    {
        if (option.Id is not ("KILL_PROCESS" or "KILL_PROCESS_TREE"))
            return null;

        var argument = option.Argument;
        if (!string.IsNullOrEmpty(argument))
        {
            var openParen = argument.IndexOf('(');
            var closeParen = argument.IndexOf(')');
            if (openParen >= 0 && closeParen > openParen)
                return argument[(openParen + 1)..closeParen];
        }

        if (TryParseRemediationPid(argument, out var pid))
        {
            var proc = diagnosis?.Processes.FirstOrDefault(p => p.ProcessId == pid);
            if (!string.IsNullOrEmpty(proc?.Name))
                return proc.Name;
        }

        return null;
    }

    private static bool TryParseRemediationPid(string? argument, out int pid)
    {
        pid = 0;
        if (string.IsNullOrWhiteSpace(argument))
            return false;

        const string prefix = "PID ";
        var start = argument.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
            return false;

        start += prefix.Length;
        var end = start;
        while (end < argument.Length && char.IsDigit(argument[end]))
            end++;

        return end > start && int.TryParse(argument[start..end], out pid);
    }
}
