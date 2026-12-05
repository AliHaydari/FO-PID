using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Services;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Reporting;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace FoPid.App.ViewModels;

public sealed record OwnerHintRow(string Glyph, string Text);

public sealed record FirewallRuleRow(string Name, string Action, string Program);

public sealed record ProfileResultRow(int Port, PortProtocol Protocol, string Glyph, string Verdict, string Owner)
{
    public string Label => $"{Port}/{(Protocol == PortProtocol.Udp ? "UDP" : "TCP")}";
}

public partial class PortCheckViewModel
{
    private static readonly Converters.VerdictToGlyphConverter GlyphConverter = new();
    private readonly IFreePortFinder _freePortFinder;
    private readonly IProfilesStore _profilesStore;
    private readonly IToastService _toast;
    private CancellationTokenSource? _watchCts;
    private int _watchPort;
    private PortProtocol _watchProtocol;
    private int _freePortsVersion;

    public ObservableCollection<int> FreePorts { get; } = new();

    public ObservableCollection<ProjectProfile> Profiles { get; private set; } = new();

    public ObservableCollection<ProfileResultRow> ProfileResults { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFindFreePort))]
    public partial bool ShowFreePorts { get; set; }

    public bool CanFindFreePort => !ShowFreePorts;

    [ObservableProperty]
    public partial bool FreePortsEmpty { get; set; }

    [ObservableProperty]
    public partial bool IsWatching { get; set; }

    [ObservableProperty]
    public partial string WatchStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ProjectProfile? SelectedProfile { get; set; }

    [ObservableProperty]
    public partial bool IsProfileChecking { get; set; }

    private int CurrentPort => (int)Math.Clamp(Math.Round(PortValue), 1, 65535);

    public bool HasSelectedProfile => SelectedProfile is not null;

    public bool HasProfileResults => ProfileResults.Count > 0;

    public bool HasOwnerHints => Diagnosis?.OwnerHints.Count > 0;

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
        ProfileResults.Clear();
        OnPropertyChanged(nameof(HasSelectedProfile));
        OnPropertyChanged(nameof(HasProfileResults));
    }

    partial void OnIsWatchingChanged(bool value)
    {
        _watchCts?.Cancel();
        _watchCts = null;
        if (!value)
        {
            WatchStatusText = string.Empty;
            return;
        }

        _watchPort = CurrentPort;
        _watchProtocol = SelectedProtocol;
        _watchCts = new CancellationTokenSource();
        WatchStatusText = _localizer.Format("Watch.Status", DateTime.Now.ToString("HH:mm:ss"));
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
            while (await timer.WaitForNextTickAsync(ct))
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

                WatchStatusText = _localizer.Format("Watch.Status", DateTime.Now.ToString("HH:mm:ss"));
                var previous = Diagnosis;
                if (previous is null || previous.Port != port || previous.Protocol != protocol)
                {
                    ApplyDiagnosis(result);
                }
                else if ((result.Verdict != previous.Verdict || OwnerPid(result) != OwnerPid(previous))
                    && ApplyDiagnosis(result))
                {
                    NotifyWatchChange(result);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Watch stopped.
        }
    }

    private static int OwnerPid(PortDiagnosis d) => d.Processes.FirstOrDefault()?.ProcessId ?? 0;

    private void NotifyWatchChange(PortDiagnosis d)
    {
        var proc = d.Processes.FirstOrDefault();
        var body = d.Verdict switch
        {
            PortVerdict.Free => _localizer.Format("Watch.NowFree", d.Port),
            PortVerdict.OccupiedByProcess when proc is not null =>
                _localizer.Format("Watch.NowInUse", d.Port, proc.Name, proc.ProcessId),
            _ => _localizer.Format("Watch.Changed", d.Port, _localizer[$"Verdict.{d.Verdict}.Short"]),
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

    private void OnDiagnosisApplied(PortDiagnosis diagnosis)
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

        NotifyExtraEvidence();
    }

    private void NotifyExtraEvidence()
    {
        OnPropertyChanged(nameof(HasOwnerHints));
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

    private void SaveProfiles() => _profilesStore.Save(Profiles);

    [RelayCommand]
    private async Task NewProfileAsync()
    {
        var profile = await PromptProfileAsync(null);
        if (profile is null)
            return;

        Profiles.Add(profile);
        SaveProfiles();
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

        Profiles[Profiles.IndexOf(current)] = profile;
        SaveProfiles();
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
        if (!ok)
            return;

        Profiles.Remove(current);
        SaveProfiles();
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

        var text = await _dialogService.PromptTextAsync(
            name, _localizer["Profile.PortsPrompt"], existing?.PortsText ?? "5432, 8080", confirm, cancel);
        if (text is null)
            return null;

        var ports = ParsePorts(text);
        if (ports.Count == 0)
        {
            await _dialogService.ShowMessageAsync(
                _localizer["Dialog.Error"], _localizer["Profile.InvalidPorts"], _localizer["Dialog.Close"]);
            return null;
        }

        return new ProjectProfile { Name = name, Ports = ports };
    }

    internal static List<ProfilePort> ParsePorts(string text)
    {
        var list = new List<ProfilePort>();
        foreach (var token in text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = token.Split('/');
            if (!int.TryParse(parts[0], out var port) || port is < 1 or > 65535)
                continue;

            var udp = parts.Length > 1 && parts[1].Equals("udp", StringComparison.OrdinalIgnoreCase);
            if (parts.Length > 1 && !udp && !parts[1].Equals("tcp", StringComparison.OrdinalIgnoreCase))
                continue;

            var protocol = udp ? PortProtocol.Udp : PortProtocol.Tcp;
            if (!list.Any(p => p.Port == port && p.Protocol == protocol))
                list.Add(new ProfilePort { Port = port, Protocol = protocol });
        }

        return list;
    }

    [RelayCommand]
    private async Task CheckProfileAsync()
    {
        var profile = SelectedProfile;
        if (profile is null || IsProfileChecking)
            return;

        IsProfileChecking = true;
        ProfileResults.Clear();
        try
        {
            using var gate = new SemaphoreSlim(4);
            var tasks = profile.Ports.Select(async p =>
            {
                await gate.WaitAsync();
                try
                {
                    var d = await Task.Run(() => _engine.DiagnoseAsync(p.Port, p.Protocol, CancellationToken.None));
                    var proc = d.Processes.FirstOrDefault();
                    return ToRow(p, d.Verdict, proc is null ? string.Empty : $"{proc.Name} (PID {proc.ProcessId})");
                }
                catch
                {
                    return ToRow(p, PortVerdict.Indeterminate, string.Empty);
                }
                finally
                {
                    gate.Release();
                }
            }).ToList();

            foreach (var row in await Task.WhenAll(tasks))
                ProfileResults.Add(row);
        }
        finally
        {
            IsProfileChecking = false;
            OnPropertyChanged(nameof(HasProfileResults));
        }
    }

    private ProfileResultRow ToRow(ProfilePort p, PortVerdict verdict, string owner) =>
        new(p.Port,
            p.Protocol,
            (string)GlyphConverter.Convert(verdict, typeof(string), null!, string.Empty),
            _localizer[$"Verdict.{verdict}.Short"],
            owner);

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

    public string ProfileSectionLabel => _localizer["Profile.Section"];

    public string ProfileSelectLabel => _localizer["Profile.Select"];

    public string ProfileNewLabel => _localizer["Profile.New"];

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
