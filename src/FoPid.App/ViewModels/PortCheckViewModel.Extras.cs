using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Services;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Reporting;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace FoPid.App.ViewModels;

public sealed record OwnerHintRow(string Glyph, string Text);

public sealed record FirewallRuleRow(string Name, string Action, string Program);

public partial class PortCheckViewModel
{
    private readonly IFreePortFinder _freePortFinder;
    private readonly IProfilesStore _profilesStore;
    private readonly IToastService _toast;
    private CancellationTokenSource? _watchCts;
    private const int TimelineLimit = 100;
    private TimelineEntry? _lastWatch;
    private int _watchPort;
    private PortProtocol _watchProtocol;
    private int _freePortsVersion;

    public ObservableCollection<int> FreePorts { get; } = new();

    public ObservableCollection<ProjectProfile> Profiles { get; private set; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProfileResults), nameof(ProfileSummary), nameof(ProfileSeverity), nameof(CompactProjectSummary))]
    public partial ProfileResultRow[] ProfileResults { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFindFreePort))]
    public partial bool ShowFreePorts { get; set; }

    public bool CanFindFreePort => !ShowFreePorts;

    [ObservableProperty]
    public partial bool FreePortsEmpty { get; set; }

    [ObservableProperty]
    public partial bool IsWatching { get; set; }

    public string WatchStatusText => !IsWatching ? string.Empty : _lastWatch is null
        ? _localizer["Watch.Starting"] : _localizer.Format("Watch.Status", _lastWatch.Time);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTimeline), nameof(TimelineHeader))]
    public partial TimelineEntry[] Timeline { get; private set; } = [];

    public bool HasTimeline => Timeline.Length > 0;
    public string TimelineHeader => _localizer.Format("Timeline.Header", Timeline.Length);
    public string TimelineHint => _localizer.Format("Timeline.Hint", TimelineLimit);
    public string ClearTimelineLabel => _localizer["Timeline.Clear"];

    [RelayCommand]
    private void ClearTimeline() => Timeline = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleProjectWatchCommand), nameof(CheckProfileCommand))]
    public partial ProjectProfile? SelectedProfile { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleProjectWatchCommand), nameof(CheckProfileCommand))]
    public partial bool IsProfileChecking { get; set; }

    private int CurrentPort => (int)Math.Clamp(Math.Round(PortValue), 1, 65535);

    public bool HasSelectedProfile => SelectedProfile is not null;

    public bool HasProfileResults => ProfileResults.Length > 0;

    public InfoBarSeverity ProfileSeverity =>
        ProfileResults.Any(r => r.Failed) ? InfoBarSeverity.Error :
        ProfileResults.Any(r => r.Unknown) ? InfoBarSeverity.Warning :
        ProfileResults.Any(r => r.Passed) ? InfoBarSeverity.Success : InfoBarSeverity.Informational;

    public string ProfileSummary
    {
        get
        {
            if (!HasProfileResults)
                return string.Empty;

            var passed = ProfileResults.Count(r => r.Passed);
            var failed = ProfileResults.Count(r => r.Failed);
            var unknown = ProfileResults.Count(r => r.Unknown);
            var required = passed + failed + unknown;
            if (required == 0)
                return _localizer["Health.NoRules"];

            var status = failed > 0 ? "Health.NotReady" : unknown > 0 ? "Health.Unconfirmed" : "Health.Ready";
            return _localizer.Format("Health.Summary", _localizer[status], passed, required, failed, unknown,
                ProfileResults.Length - required);
        }
    }

    public bool HasOwnerHints => Diagnosis?.OwnerHints.Count > 0;

    public bool HasContainerHints => Diagnosis?.OwnerHints.Any(h => h.Kind is OwnerKind.Docker or OwnerKind.Wsl) == true;

    public string ContainerLinkLabel => _localizer["Containers.Open"];

    public IReadOnlyList<OwnerHintRow>? OwnerHintRows =>
        Diagnosis?.OwnerHints.Select(h =>
        {
            var text = string.IsNullOrEmpty(h.Detail) ? h.Name : $"{h.Name} ({h.Detail})";
            return h.Kind switch
            {
                OwnerKind.Docker => new OwnerHintRow("", _localizer.Format("PortCheck.Owner.Docker", text)),
                OwnerKind.Wsl => new OwnerHintRow("", _localizer.Format("PortCheck.Owner.Wsl", text)),
                _ => new OwnerHintRow("", _localizer.Format("PortCheck.Owner.Iis", text)),
            };
        }).ToList();

    public bool HasFirewall => Diagnosis?.Firewall is not null;

    public bool FwAllowed => Diagnosis?.Firewall?.Status == FirewallStatus.Allowed;

    public bool FwCritical => Diagnosis?.Firewall?.Status == FirewallStatus.Blocked;

    public bool FwCaution => Diagnosis?.Firewall?.Status == FirewallStatus.NoRuleDefaultBlock;

    public bool FwNeutral => HasFirewall && !FwAllowed && !FwCritical && !FwCaution;

    public string FirewallStatusText =>
        Diagnosis?.Firewall is { } fw ? _localizer[$"PortCheck.Firewall.Status.{fw.Status}"] : string.Empty;

    public string FirewallProfilesText =>
        Diagnosis?.Firewall is { ActiveProfiles.Length: > 0 } fw
            ? $"{_localizer["PortCheck.Firewall.Profiles"]}: {fw.ActiveProfiles}"
            : string.Empty;

    public string? FirewallError => Diagnosis?.Firewall?.Error;

    public bool HasFirewallRules => Diagnosis?.Firewall?.Rules.Count > 0;

    public string FirewallRulesLabel => _localizer["PortCheck.Firewall.Rules"];

    public IReadOnlyList<FirewallRuleRow>? FirewallRuleRows =>
        Diagnosis?.Firewall?.Rules
            .Select(r => new FirewallRuleRow(
                r.Name,
                _localizer[r.Allow ? "PortCheck.Firewall.Allow" : "PortCheck.Firewall.Block"],
                r.ProgramPath ?? string.Empty))
            .ToList();

    partial void OnSelectedProfileChanged(ProjectProfile? value)
    {
        StopProfileCheck();
        ProfileResults = [];
        OnPropertyChanged(nameof(HasSelectedProfile));
    }

    partial void OnIsWatchingChanged(bool value)
    {
        _watchCts?.Cancel();
        _watchCts?.Dispose();
        _watchCts = null;
        _lastWatch = null;
        OnPropertyChanged(nameof(WatchStatusText));
        if (!value)
            return;

        _watchPort = CurrentPort;
        _watchProtocol = SelectedProtocol;
        _watchCts = new CancellationTokenSource();
        _ = WatchLoopAsync(_watchPort, _watchProtocol, _watchCts.Token);
    }

    private void StopWatchIfTargetChanged()
    {
        if (IsWatching && (CurrentPort != _watchPort || SelectedProtocol != _watchProtocol))
            IsWatching = false;
    }

    private async Task WatchLoopAsync(int port, PortProtocol protocol, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));
        try
        {
            do
            {
                PortDiagnosis result;
                try
                {
                    result = await Task.Run(() => _engine.DiagnoseAsync(port, protocol, ct), ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    continue;
                }

                if (ct.IsCancellationRequested)
                    break;

                ApplyDiagnosis(result, fromWatch: true);
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException)
        {
            // Watch stopped.
        }
    }

    private void NotifyWatchChange(TimelineEntry entry)
    {
        var port = entry.Target.Port;
        var body = entry.Verdict switch
        {
            PortVerdict.Free => _localizer.Format("Watch.NowFree", port),
            PortVerdict.OccupiedByProcess when entry.Owner.Length > 0 =>
                _localizer.Format("Watch.NowInUse", port, entry.Owner),
            _ => _localizer.Format("Watch.Changed", port, entry.Status),
        };
        _toast.Show("FO-PID", body);
    }

    private async Task LoadFreePortsAsync(int port, PortProtocol protocol)
    {
        var version = ++_freePortsVersion;
        try
        {
            var ports = await _freePortFinder.FindNearestAsync(port, protocol, 5, true);
            if (version != _freePortsVersion)
                return;

            FreePorts.Clear();
            foreach (var p in ports)
                FreePorts.Add(p);

            FreePortsEmpty = ports.Count == 0;
            ShowFreePorts = true;
        }
        catch
        {
            // Suggestions are optional.
        }
    }

    [RelayCommand]
    private Task FindFreePortAsync() => LoadFreePortsAsync(CurrentPort, SelectedProtocol);

    [RelayCommand]
    private void CopyPort(int port) => CopyText(port.ToString());

    private void CopyText(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
        ShowCopied();
    }

    private void RefreshSuggestions(PortDiagnosis diagnosis)
    {
        if (diagnosis.Verdict == PortVerdict.Free)
        {
            _freePortsVersion++;
            ShowFreePorts = false;
            FreePorts.Clear();
        }
        else
        {
            _ = LoadFreePortsAsync(diagnosis.Port, diagnosis.Protocol);
        }
    }

    private void NotifyExtraEvidence()
    {
        OnPropertyChanged(nameof(HasOwnerHints));
        OnPropertyChanged(nameof(HasContainerHints));
        OnPropertyChanged(nameof(OwnerHintRows));
        OnPropertyChanged(nameof(HasFirewall));
        OnPropertyChanged(nameof(FwAllowed));
        OnPropertyChanged(nameof(FwCritical));
        OnPropertyChanged(nameof(FwCaution));
        OnPropertyChanged(nameof(FwNeutral));
        OnPropertyChanged(nameof(FirewallStatusText));
        OnPropertyChanged(nameof(FirewallProfilesText));
        OnPropertyChanged(nameof(FirewallError));
        OnPropertyChanged(nameof(HasFirewallRules));
        OnPropertyChanged(nameof(FirewallRuleRows));
    }

    [RelayCommand(CanExecute = nameof(HasDiagnosis))]
    private void CopyMarkdown()
    {
        if (HasDiagnosis && Diagnosis is { } diagnosis)
            CopyText(MarkdownReportWriter.Write(diagnosis));
    }

    [RelayCommand(CanExecute = nameof(HasDiagnosis))]
    private void CopyJson()
    {
        if (HasDiagnosis && Diagnosis is { } diagnosis)
            CopyText(JsonReportWriter.Write(diagnosis));
    }

    [RelayCommand(CanExecute = nameof(HasDiagnosis))]
    private async Task SaveReportAsync()
    {
        var d = Diagnosis;
        if (!HasDiagnosis || d is null)
            return;

        try
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = $"fopid-{d.Port}-{DateTime.Now:yyyyMMdd-HHmmss}",
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            };
            picker.FileTypeChoices.Add("Markdown", new List<string> { ".md" });
            picker.FileTypeChoices.Add("JSON", new List<string> { ".json" });
            picker.FileTypeChoices.Add("Text", new List<string> { ".txt" });
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));

            var file = await picker.PickSaveFileAsync();
            if (file is null)
                return;

            var text = Path.GetExtension(file.Name).ToLowerInvariant() switch
            {
                ".json" => JsonReportWriter.Write(d),
                ".txt" => PlainTextReportWriter.Write(d),
                _ => MarkdownReportWriter.Write(d),
            };
            await FileIO.WriteTextAsync(file, text);
        }
        catch (Exception ex)
        {
            await _dialogService.ShowMessageAsync(
                _localizer["Dialog.Error"],
                $"{_localizer["Export.Failed"]}: {ex.Message}",
                _localizer["Dialog.Close"]);
        }
    }

    private async Task<bool> TrySaveProfilesAsync(IEnumerable<ProjectProfile> profiles)
    {
        try
        {
            _profilesStore.Save(profiles);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await _dialogService.ShowMessageAsync(
                _localizer["Dialog.Error"], _localizer["Profile.SaveFailed"], _localizer["Dialog.Close"]);
            return false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditProfiles))]
    private async Task NewProfileAsync()
    {
        var profile = await PromptProfileAsync(null);
        if (profile is not null)
            await AddProfileAsync(profile);
    }

    [RelayCommand(IncludeCancelCommand = true, CanExecute = nameof(CanEditProfiles))]
    private async Task ImportProjectAsync(CancellationToken ct)
    {
        ProjectProfile draft;
        int skipped;
        try
        {
            var folder = await _dialogService.PickProjectFolderAsync();
            if (string.IsNullOrWhiteSpace(folder))
                return;
            (draft, skipped) = await Task.Run(() => ProjectImporter.Scan(folder, ct), ct);
            ct.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) { return; }
        catch (Exception)
        {
            await _dialogService.ShowMessageAsync(_localizer["Dialog.Error"], _localizer["Import.Failed"], _localizer["Dialog.Close"]);
            return;
        }

        if (draft.Ports.Count == 0)
        {
            var message = _localizer["Import.Empty"];
            if (skipped > 0)
                message += Environment.NewLine + _localizer.Format("Import.Skipped", skipped);
            await _dialogService.ShowMessageAsync(_localizer["Import.Title"], message, _localizer["Dialog.Close"]);
            return;
        }

        var existing = Profiles.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = draft.Name;
        for (var i = 2; existing.Contains(draft.Name); i++)
            draft.Name = $"{name} ({i})";

        if (await _dialogService.PreviewImportAsync(draft, skipped, existing) && !ct.IsCancellationRequested
            && draft.Ports.Count > 0 && !string.IsNullOrWhiteSpace(draft.Name) && !existing.Contains(draft.Name))
            await AddProfileAsync(draft);
    }

    private async Task AddProfileAsync(ProjectProfile profile)
    {
        if (!await TrySaveProfilesAsync(Profiles.Append(profile)))
            return;

        Profiles.Add(profile);
        SelectedProfile = profile;
    }

    [RelayCommand]
    private async Task EditProfileAsync()
    {
        var current = SelectedProfile;
        if (current is null)
            return;

        var profile = await PromptProfileAsync(current);
        if (profile is null)
            return;

        await ReplaceProfileAsync(current, profile);
    }

    [RelayCommand]
    private async Task ConfigureHealthAsync()
    {
        if (SelectedProfile is not { } current)
            return;

        var draft = new ProjectProfile
        {
            Name = current.Name,
            Ports = current.Ports.Select(p => p with { }).ToList()
        };
        if (await _dialogService.ConfigureProjectHealthAsync(draft))
            await ReplaceProfileAsync(current, draft);
    }

    private async Task ReplaceProfileAsync(ProjectProfile current, ProjectProfile profile)
    {
        var index = Profiles.IndexOf(current);
        if (index < 0 || !await TrySaveProfilesAsync(Profiles.Select((p, i) => i == index ? profile : p)))
            return;

        Profiles[index] = profile;
        SelectedProfile = profile;
    }

    [RelayCommand]
    private async Task DeleteProfileAsync()
    {
        var current = SelectedProfile;
        if (current is null)
            return;

        var ok = await _dialogService.ShowConfirmationAsync(
            _localizer["Profile.Delete"],
            _localizer.Format("Profile.DeleteConfirm", current.Name),
            _localizer["Dialog.Confirm"],
            _localizer["Dialog.Cancel"]);
        if (!ok || !await TrySaveProfilesAsync(Profiles.Where(p => p != current)))
            return;

        Profiles.Remove(current);
        SelectedProfile = null;
    }

    private async Task<ProjectProfile?> PromptProfileAsync(ProjectProfile? existing)
    {
        var confirm = _localizer["Dialog.Confirm"];
        var cancel = _localizer["Dialog.Cancel"];
        var name = await _dialogService.PromptTextAsync(
            _localizer["Profile.Section"], _localizer["Profile.NamePrompt"], existing?.Name ?? string.Empty, confirm, cancel);
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var prompt = _localizer["Profile.PortsPrompt"];
        var text = existing?.PortsText ?? "5432, 8080";
        while (true)
        {
            text = await _dialogService.PromptTextAsync(name, prompt, text, confirm, cancel);
            if (text is null)
                return null;

            var ports = SmartSearchQuery.ParsePorts(text);
            if (ports.Count > 0)
            {
                if (existing is not null)
                {
                    var saved = existing.Ports.ToDictionary(p => (p.Port, p.Protocol));
                    ports = ports.Select(p => saved.GetValueOrDefault((p.Port, p.Protocol), p)).ToList();
                }
                return new ProjectProfile { Name = name, Ports = ports };
            }

            prompt = _localizer["Profile.InvalidPorts"];
        }
    }

    internal async Task<ProfileResultRow[]> DiagnosePortsAsync(IReadOnlyList<ProfilePort> ports, CancellationToken ct)
    {
        using var gate = new SemaphoreSlim(4);
        return await Task.WhenAll(ports.Select(async p =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var d = await Task.Run(() => _engine.DiagnoseAsync(p.Port, p.Protocol, ct), ct);
                return await ProfileResultRow.CheckAsync(p, d, _localizer, ct);
            }
            catch
            {
                ct.ThrowIfCancellationRequested();
                return new ProfileResultRow(p, null, _localizer);
            }
            finally
            {
                gate.Release();
            }
        }));
    }

    [RelayCommand]
    private async Task LoadProfileRowAsync(ProfileResultRow row)
    {
        PortValue = row.Port;
        SelectedProtocolIndex = row.Protocol == PortProtocol.Udp ? 1 : 0;
        await CheckCommand.ExecuteAsync(null);
    }

    public string FindFreeLabel => _localizer["PortCheck.FindFree"];

    public string NearestFreeLabel => _localizer["PortCheck.NearestFree"];

    public string NearestFreeHint => _localizer["PortCheck.NearestFree.Hint"];

    public string NearestFreeNone => _localizer["PortCheck.NearestFree.None"];

    public string EvidenceFirewall => _localizer["PortCheck.Evidence.Firewall"];

    public string WatchLabel => _localizer["Watch.Toggle"];

    public string ProfileSectionLabel => _localizer["Health.Section"];

    public string ConfigureHealthLabel => _localizer["Health.Configure"];

    public string ProfileSelectLabel => _localizer["Profile.Select"];

    public string ProfileNewLabel => _localizer["Profile.New"];

    public string ImportProjectLabel => _localizer["Import.Title"];

    public string ImportCancelLabel => _localizer["Dialog.Cancel"];

    public string ProfileEditLabel => _localizer["Profile.Edit"];

    public string ProfileDeleteLabel => _localizer["Profile.Delete"];

    public string ProfileCheckAllLabel => _localizer["Profile.CheckAll"];

    public string ExportMenuLabel => _localizer["Export.Menu"];

    public string ExportTextLabel => _localizer["Export.Text"];

    public string ExportMarkdownLabel => _localizer["Export.Markdown"];

    public string ExportJsonLabel => _localizer["Export.Json"];

    public string ExportSaveLabel => _localizer["Export.Save"];

    private void RefreshExtras()
    {
        NotifyExtraEvidence();
        OnPropertyChanged(string.Empty);
    }
}
