using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Diagnostics;
using FoPid.Core.Model;
using FoPid.Core.Tests.Diagnostics;
using FoPid.Core.Tests.Fakes;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class PortCheckTargetTests
{
    private static Task<PortDiagnosis> Diagnose(int port, PortProtocol protocol) =>
        new DiagnosticTestHarness().CreateEngine().DiagnoseAsync(port, protocol, CancellationToken.None);

    [Fact]
    public async Task Same_port_and_protocol_is_same_target() =>
        Assert.True(PortCheckViewModel.IsSameTarget(await Diagnose(8081, PortProtocol.Tcp), 8081, PortProtocol.Tcp));

    [Fact]
    public async Task Different_port_protocol_or_missing_diagnosis_is_not_same_target()
    {
        var tcp8081 = await Diagnose(8081, PortProtocol.Tcp);

        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, 135, PortProtocol.Tcp));
        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, 8081, PortProtocol.Udp));
        Assert.False(PortCheckViewModel.IsSameTarget(tcp8081, double.NaN, PortProtocol.Tcp));
        Assert.False(PortCheckViewModel.IsSameTarget(null, 8081, PortProtocol.Tcp));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Check_ignores_late_results_after_the_port_or_protocol_changes(bool changePort)
    {
        var occupied = (await Diagnose(8081, PortProtocol.Tcp)) with { Verdict = PortVerdict.OccupiedByProcess };
        var pending = new TaskCompletionSource<PortDiagnosis>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = Create(pending.Task);

        var check = vm.CheckCommand.ExecuteAsync(null);
        if (changePort)
            vm.PortValue = 8082;
        else
            vm.SelectedProtocolIndex = 1;
        pending.SetResult(occupied);
        await check;

        Assert.Null(vm.Diagnosis);
        Assert.Empty(vm.FreePorts);
        Assert.False(vm.ShowFreePorts);
    }

    [Fact]
    public async Task Only_docker_and_wsl_hints_offer_the_dashboard_link()
    {
        var result = await Diagnose(8081, PortProtocol.Tcp);
        var vm = Create(Task.FromResult(result));
        Assert.False(vm.HasContainerHints);
        foreach (var kind in new[] { OwnerKind.Docker, OwnerKind.Wsl, OwnerKind.Iis })
        {
            vm.Diagnosis = result with { OwnerHints = [new OwnerHint(kind, "test", null)] };
            Assert.Equal(kind != OwnerKind.Iis, vm.HasContainerHints);
        }
        vm.Diagnosis = result;
        Assert.False(vm.HasContainerHints);
    }

    [Fact]
    public async Task Changing_language_refreshes_existing_port_and_system_warnings()
    {
        var data = new DiagnosticTestHarness();
        data.DynamicRanges.Ranges = [new(PortProtocol.Tcp, false, 8000, 1000)];
        var vm = Create(data.CreateEngine().DiagnoseAsync(8081, PortProtocol.Tcp, TestContext.Current.CancellationToken));
        await vm.CheckCommand.ExecuteAsync(null);
        var diagnosis = vm.Diagnosis;
        Assert.Equal("Port inside dynamic range", Assert.Single(vm.HealthWarnings).Title);

        vm.Loc.Language = AppLanguage.Persian;

        Assert.Same(diagnosis, vm.Diagnosis);
        var warning = Assert.Single(vm.HealthWarnings);
        Assert.Equal("پورت داخل بازه پویا", warning.Title);
        Assert.Contains("پورت 8081", warning.Detail);
        Assert.Equal("رزرو دائم پورت", warning.ActionTitle);
        Assert.Equal("بازه پویا TCP غیرعادی", Assert.Single(vm.SystemWarnings).Title);
    }

    [Fact]
    public async Task Changing_the_target_disables_the_report_commands()
    {
        var vm = Create(Task.FromResult(await Diagnose(8081, PortProtocol.Tcp)));
        await vm.CheckCommand.ExecuteAsync(null);
        Assert.True(vm.CopyMarkdownCommand.CanExecute(null));

        vm.PortValue = 8082;

        Assert.False(vm.CopyMarkdownCommand.CanExecute(null));
        Assert.False(vm.CopyReportCommand.CanExecute(null));
        Assert.False(vm.CopyJsonCommand.CanExecute(null));
        Assert.False(vm.SaveReportCommand.CanExecute(null));
    }

    [Fact]
    public async Task Late_free_port_search_is_ignored_when_returning_to_a_previous_diagnosis()
    {
        var suggestions = new TaskCompletionSource<IReadOnlyList<int>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = Create(Task.FromResult(await Diagnose(8081, PortProtocol.Tcp)), suggestions.Task);
        await vm.CheckCommand.ExecuteAsync(null);
        vm.PortValue = 8082;
        var search = vm.FindFreePortCommand.ExecuteAsync(null);
        vm.PortValue = 8081;
        suggestions.SetResult([8083]);
        await search;

        Assert.Empty(vm.FreePorts);
        Assert.False(vm.ShowFreePorts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Process_menu_opens_lookup_for_the_selected_pid(bool allPorts)
    {
        var pid = Environment.ProcessId;
        var settings = new InMemorySettingsStore();
        var loc = new Localizer(settings);
        var sockets = new FakeSocketTableProvider
        {
            Sockets = [new(PortProtocol.Tcp, "127.0.0.1", 8081, null, 0, TcpConnState.Listen, pid, false)]
        };
        var processes = new FakeProcessInspector();
        processes.Processes[pid] = processes.Get(pid) with { Name = "dotnet", CommandLine = "dotnet MyApp.dll" };
        var lookup = new PidLookupViewModel(new ProcessLookup(processes, sockets), null!, null!, loc);
        var shell = new ShellViewModel(loc, null!, null!, new(), settings, null!, null!, lookup);
        var selections = new List<string>();
        shell.RequestNavSelection += selections.Add;
        if (allPorts)
        {
            var vm = new AllPortsViewModel(sockets, processes, null!, settings, null!, shell, loc);
            await vm.LoadSocketsAsync();
            await vm.OpenPidLookupCommand.ExecuteAsync(Assert.Single(vm.FilteredRows).Pid);
        }
        else
        {
            var diagnosis = (await Diagnose(8081, PortProtocol.Tcp)) with
            {
                Processes = [processes.Get(pid)], SocketOwners = sockets.Sockets, Verdict = PortVerdict.OccupiedByProcess
            };
            var vm = Create(Task.FromResult(diagnosis), shell: shell);
            await vm.CheckCommand.ExecuteAsync(null);
            var row = Assert.Single(vm.ProcessRows);
            Assert.Contains("MyApp.dll", vm.VerdictHeadline);
            Assert.Equal($"MyApp.dll · dotnet (PID {pid})", row.DisplayName);
            await row.OpenPidLookupCommand.ExecuteAsync(row.Process.ProcessId);
        }

        Assert.Equal("PidLookup", Assert.Single(selections));
        Assert.Equal(pid.ToString(), lookup.PidText);
        Assert.Equal(pid, lookup.Result?.Process.ProcessId);
        Assert.Equal($"MyApp.dll · dotnet (PID {pid})", lookup.Heading);
        Assert.Equal(8081, Assert.Single(lookup.Result!.Sockets).LocalPort);
        Assert.False(shell.OpenPidLookupCommand.CanExecute(0));
    }

    [Theory]
    [InlineData(42, 0)]
    [InlineData(43, 1)]
    [InlineData(0, 1)]
    public async Task Watch_refreshes_evidence_but_only_notifies_on_owner_or_verdict_change(int previousPid, int notifications)
    {
        var processes = new FakeProcessInspector();
        var current = (await Diagnose(8081, PortProtocol.Tcp)) with
        {
            Verdict = PortVerdict.OccupiedByProcess,
            Processes = [processes.Get(42)],
            Firewall = new FirewallInfo(FirewallStatus.Blocked, "Public", true, [], null)
        };
        var toast = new Toast();
        var vm = Create(Task.FromResult(current), toast: toast);
        vm.Diagnosis = current with
        {
            Firewall = null,
            Verdict = previousPid == 0 ? PortVerdict.Free : current.Verdict,
            Processes = previousPid == 0 ? [] : [processes.Get(previousPid)]
        };
        var tick = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(vm.WatchStatusText) && vm.HasTimeline)
                    tick.TrySetResult();
            };
            vm.IsWatching = true;
            await tick.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            Assert.Same(current, vm.Diagnosis);
            Assert.True(vm.FwCritical);
            Assert.Equal(notifications, toast.Count);
            Assert.True(Assert.Single(vm.Timeline).IsInitial);
        }
        finally
        {
            vm.IsWatching = false;
        }
    }

    [Theory]
    [InlineData("8080, 0")]
    [InlineData("8080, 65536")]
    [InlineData("8080, 53/udpp")]
    [InlineData("8080, 53/udp/extra")]
    [InlineData("8080, invalid")]
    public async Task Invalid_profile_keeps_the_input_for_correction_and_never_saves_a_partial_list(string input)
    {
        var dialogs = new ProfileDialogs(input, null);
        var vm = Create(Diagnose(8081, PortProtocol.Tcp), dialogs: dialogs);
        await vm.NewProfileCommand.ExecuteAsync(null);

        Assert.Empty(vm.Profiles);
        Assert.Equal(input, dialogs.RetryText);
        Assert.Contains(vm.Loc["Profile.InvalidPorts"], dialogs.RetryPrompt);
    }

    [Fact]
    public async Task Cancelling_an_invalid_edit_preserves_the_saved_profile()
    {
        var dialogs = new ProfileDialogs("8080, 53/unknown", null);
        var vm = Create(Diagnose(8081, PortProtocol.Tcp), dialogs: dialogs);
        var original = new ProjectProfile { Name = "Project", Ports = [new() { Port = 5432 }] };
        vm.Profiles.Add(original);
        vm.SelectedProfile = original;
        await vm.EditProfileCommand.ExecuteAsync(null);

        Assert.Same(original, Assert.Single(vm.Profiles));
        Assert.Equal("5432", vm.SelectedProfile!.PortsText);
    }

    [Fact]
    public async Task Corrected_profile_saves_distinct_ports_and_protocols()
    {
        var dialogs = new ProfileDialogs("8080, bad", "8080, 8080/tcp; 53/UDP");
        var vm = Create(Diagnose(8081, PortProtocol.Tcp), dialogs: dialogs);
        await vm.NewProfileCommand.ExecuteAsync(null);

        Assert.Equal("8080, 53/udp", Assert.Single(vm.Profiles).PortsText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Expectations_are_applied_only_after_confirmation(bool save)
    {
        var dialogs = new ProfileDialogs("", null)
        {
            Configure = draft =>
            {
                draft.Ports[0].Expectation = PortExpectation.Listening;
                draft.Ports[0].ServiceName = "Redis";
                draft.Ports[0].ExpectedProcess = "redis-server.exe";
                return save;
            }
        };
        var vm = Create(Diagnose(6379, PortProtocol.Tcp), dialogs: dialogs);
        var original = new ProjectProfile { Name = "App", Ports = [new() { Port = 6379 }] };
        vm.Profiles.Add(original);
        vm.SelectedProfile = original;
        await vm.CheckProfileCommand.ExecuteAsync(null);

        await vm.ConfigureHealthCommand.ExecuteAsync(null);

        var saved = Assert.Single(vm.Profiles);
        Assert.Same(saved, vm.SelectedProfile);
        Assert.Equal(save ? PortExpectation.Listening : PortExpectation.ReportOnly, saved.Ports[0].Expectation);
        Assert.Equal(save ? "Redis" : "", saved.Ports[0].ServiceName);
        Assert.Equal(save ? "redis-server.exe" : "", saved.Ports[0].ExpectedProcess);
        Assert.Equal(!save, vm.HasProfileResults);
    }

    [Fact]
    public async Task Editing_ports_preserves_rules_only_for_the_same_port_and_protocol()
    {
        var vm = Create(Diagnose(8081, PortProtocol.Tcp), dialogs: new ProfileDialogs("53/udp, 5432, 53", null));
        vm.Profiles.Add(new ProjectProfile
        {
            Name = "Project",
            Ports = [
                new() { Port = 53, Protocol = PortProtocol.Udp, Expectation = PortExpectation.Listening, ServiceName = "DNS", ExpectedProcess = "dns.exe" },
                new() { Port = 5432, Expectation = PortExpectation.Free },
                new() { Port = 8081, Expectation = PortExpectation.Free }
            ]
        });
        vm.SelectedProfile = vm.Profiles[0];
        await vm.EditProfileCommand.ExecuteAsync(null);

        var ports = Assert.Single(vm.Profiles).Ports;
        Assert.Equal([PortExpectation.Listening, PortExpectation.Free, PortExpectation.ReportOnly], ports.Select(p => p.Expectation));
        Assert.Equal("DNS", ports[0].ServiceName);
        Assert.Equal("dns.exe", ports[0].ExpectedProcess);
        Assert.Empty(ports[2].ExpectedProcess);
        Assert.Empty(ports[2].ServiceName);
    }

    [Theory]
    [InlineData("new")]
    [InlineData("edit")]
    [InlineData("health")]
    [InlineData("delete")]
    public async Task Failed_profile_writes_show_an_error_and_keep_the_saved_selection_and_results(string action)
    {
        var directory = Directory.CreateTempSubdirectory("FoPidProfiles-");
        try
        {
            var path = Path.Combine(directory.FullName, "profiles.json");
            var store = new ProfilesStore(path);
            store.Save([new ProjectProfile { Name = "Original", Ports = [new() { Port = 8081 }] }]);
            var dialogs = new ProfileDialogs("6379", null)
            {
                Configure = draft =>
                {
                    draft.Ports[0].Expectation = PortExpectation.Free;
                    return true;
                }
            };
            var vm = Create(Diagnose(8081, PortProtocol.Tcp), dialogs: dialogs, profiles: store);
            var original = Assert.Single(vm.Profiles);
            vm.SelectedProfile = original;
            await vm.CheckProfileCommand.ExecuteAsync(null);
            var result = Assert.Single(vm.ProfileResults);
            var command = action switch
            {
                "new" => vm.NewProfileCommand,
                "edit" => vm.EditProfileCommand,
                "health" => vm.ConfigureHealthCommand,
                "delete" => vm.DeleteProfileCommand,
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };

            using (File.OpenRead(path))
                await command.ExecuteAsync(null);

            Assert.Equal(vm.Loc["Profile.SaveFailed"], dialogs.Message);
            Assert.False(File.Exists(path + ".tmp"));
            Assert.Same(original, Assert.Single(vm.Profiles));
            Assert.Same(original, vm.SelectedProfile);
            Assert.Same(result, Assert.Single(vm.ProfileResults));
            Assert.Equal(PortExpectation.ReportOnly, original.Ports[0].Expectation);
            var saved = Assert.Single(store.Load());
            Assert.Equal("Original", saved.Name);
            Assert.Equal(original.Ports, saved.Ports);

            await vm.DeleteProfileCommand.ExecuteAsync(null);
            Assert.Empty(store.Load());
            Assert.Empty(vm.Profiles);
            Assert.Null(vm.SelectedProfile);
            Assert.Empty(vm.ProfileResults);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Unwritable_profile_directory_shows_a_localized_error_without_adding_the_profile()
    {
        var directory = Directory.CreateTempSubdirectory("FoPidProfiles-");
        try
        {
            var path = Path.Combine(directory.FullName, "profiles.json");
            Directory.CreateDirectory(path + ".tmp");
            var dialogs = new ProfileDialogs("5000", null);
            var vm = Create(Diagnose(5000, PortProtocol.Tcp), dialogs: dialogs, profiles: new ProfilesStore(path));
            vm.Loc.Language = AppLanguage.Persian;

            await vm.NewProfileCommand.ExecuteAsync(null);

            Assert.Contains("ذخیره نشد", dialogs.Message);
            Assert.Empty(vm.Profiles);
            Assert.Null(vm.SelectedProfile);
            Assert.False(File.Exists(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Import_previews_a_unique_name_and_saves_only_confirmed_ports(bool confirm)
    {
        var folder = Directory.CreateTempSubdirectory("FoPidImport-");
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, "appsettings.json"),
                """{"Urls":"http://localhost:5000;https://localhost:7000"}""");
            File.WriteAllText(Path.Combine(folder.FullName, "compose.yaml"), "[");
            var store = new ProfilesStore(Path.Combine(folder.FullName, "profiles.json"));
            store.Save([new ProjectProfile { Name = folder.Name.ToLowerInvariant(), Ports = [
                new() { Port = 5000, Expectation = PortExpectation.Listening, ExpectedProcess = "Api.dll" }
            ] }]);
            var dialogs = new ProfileDialogs("", null)
            {
                Folder = folder.FullName,
                Preview = (draft, skipped, existing) =>
                {
                    Assert.True(existing.Contains(folder.Name));
                    Assert.Equal($"{folder.Name} (2)", draft.Name);
                    Assert.Equal(1, skipped);
                    Assert.Equal("5000, 7000", draft.PortsText);
                    Assert.Single(store.Load());
                    draft.Name = "Selected API";
                    draft.Ports.RemoveAt(0);
                    return confirm;
                }
            };
            var vm = Create(Diagnose(5000, PortProtocol.Tcp), dialogs: dialogs, profiles: store);
            var original = Assert.Single(vm.Profiles);
            vm.SelectedProfile = original;
            await vm.CheckProfileCommand.ExecuteAsync(null);

            await vm.ImportProjectCommand.ExecuteAsync(null);

            Assert.True(dialogs.Previewed);
            Assert.Null(dialogs.Message);
            Assert.Equal(!confirm, vm.HasProfileResults);
            var saved = store.Load();
            Assert.Equal(confirm ? 2 : 1, saved.Count);
            Assert.Equal(saved.Count, vm.Profiles.Count);
            Assert.Equal("Api.dll", Assert.Single(saved[0].Ports).ExpectedProcess);
            if (confirm)
            {
                Assert.Same(vm.Profiles[1], vm.SelectedProfile);
                Assert.Equal("Selected API", saved[1].Name);
                Assert.Equal("7000", saved[1].PortsText);
                Assert.Equal(folder.Name, saved[1].Ports[0].ServiceName);
            }
            else
                Assert.Same(original, vm.SelectedProfile);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("picker-error")]
    [InlineData("empty")]
    [InlineData("invalid")]
    [InlineData("write-failure")]
    public async Task Import_handles_cancellation_empty_folders_and_failed_saves_without_creating_a_profile(string scenario)
    {
        var folder = Directory.CreateTempSubdirectory("FoPidImport-");
        try
        {
            var path = Path.Combine(folder.FullName, "profiles.json");
            if (scenario == "write-failure")
            {
                Directory.CreateDirectory(path + ".tmp");
                File.WriteAllText(Path.Combine(folder.FullName, "appsettings.json"), """{"Urls":"http://localhost:8080"}""");
            }
            if (scenario == "invalid")
                File.WriteAllText(Path.Combine(folder.FullName, "appsettings.json"), "{");
            var dialogs = new ProfileDialogs("", null)
            {
                Folder = scenario == "cancel" ? null : folder.FullName,
                PickerError = scenario == "picker-error",
                Preview = (_, _, _) => true
            };
            var vm = Create(Diagnose(5000, PortProtocol.Tcp), dialogs: dialogs, profiles: new ProfilesStore(path));
            vm.Loc.Language = AppLanguage.Persian;
            await vm.ImportProjectCommand.ExecuteAsync(null);

            Assert.Empty(vm.Profiles);
            Assert.Null(vm.SelectedProfile);
            Assert.False(File.Exists(path));
            Assert.Equal(scenario == "write-failure", dialogs.Previewed);
            Assert.Equal(scenario switch
            {
                "cancel" => null,
                "picker-error" => vm.Loc["Import.Failed"],
                "write-failure" => vm.Loc["Profile.SaveFailed"],
                "invalid" => vm.Loc["Import.Empty"] + Environment.NewLine + vm.Loc.Format("Import.Skipped", 1),
                _ => vm.Loc["Import.Empty"]
            }, dialogs.Message);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Unreadable_files_disable_only_the_affected_commands(bool profilesFailed, bool favoritesFailed)
    {
        var directory = Directory.CreateTempSubdirectory("FoPidLists-");
        try
        {
            var profiles = Path.Combine(directory.FullName, "profiles.json");
            var favorites = Path.Combine(directory.FullName, "favorites.json");
            if (profilesFailed) File.WriteAllText(profiles, "[{");
            if (favoritesFailed) File.WriteAllText(favorites, "[{");
            var vm = Create(Diagnose(8081, PortProtocol.Tcp), profiles: new ProfilesStore(profiles),
                favorites: new FavoritesStore(favorites));

            Assert.True(vm.HasStorageWarning);
            Assert.Equal(profilesFailed, vm.StorageWarning.Contains("profiles.json", StringComparison.Ordinal));
            Assert.Equal(favoritesFailed, vm.StorageWarning.Contains("favorites.json", StringComparison.Ordinal));
            Assert.Equal(!profilesFailed, vm.NewProfileCommand.CanExecute(null));
            Assert.Equal(!profilesFailed, vm.ImportProjectCommand.CanExecute(null));
            Assert.Equal(!favoritesFailed, vm.ToggleFavoriteCommand.CanExecute(null));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Failed_favorite_writes_keep_the_ui_and_file_in_sync(bool wasFavorite)
    {
        var directory = Directory.CreateTempSubdirectory("FoPidFavorites-");
        try
        {
            var path = Path.Combine(directory.FullName, "favorites.json");
            var store = new FavoritesStore(path);
            store.Save(wasFavorite ? [new() { Port = 8081, Label = "Original" }] : []);
            var dialogs = new ProfileDialogs("Retry", null);
            var vm = Create(Diagnose(8081, PortProtocol.Tcp), dialogs: dialogs, favorites: store);
            Assert.False(vm.HasStorageWarning);
            using (File.OpenRead(path))
                await vm.ToggleFavoriteCommand.ExecuteAsync(null);

            Assert.Equal(vm.Loc["Favorite.SaveFailed"], dialogs.Message);
            Assert.Equal(wasFavorite, vm.IsFavorite);
            Assert.Equal(wasFavorite ? "Original" : null, vm.Favorites.SingleOrDefault()?.Label);
            Assert.Equal(wasFavorite ? "Original" : null, store.Load().SingleOrDefault()?.Label);
            Assert.False(File.Exists(path + ".tmp"));

            await vm.ToggleFavoriteCommand.ExecuteAsync(null);
            Assert.Equal(!wasFavorite, vm.IsFavorite);
            Assert.Equal(!wasFavorite, store.Load().Any(f => f.Port == 8081));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private sealed class Toast : IToastService
    {
        public int Count { get; private set; }
        public void Show(string title, string body) => Count++;
    }

    private sealed class ProfileDialogs(string input, string? correction) : IDialogService
    {
        private readonly Queue<string?> _answers = new(["Project", input, correction]);
        public Func<ProjectProfile, bool>? Configure { get; init; }
        public string? Folder { get; init; }
        public bool PickerError { get; init; }
        public bool Previewed { get; private set; }
        public Func<ProjectProfile, int, IReadOnlySet<string>, bool>? Preview { get; init; }
        public Task<string?> PickProjectFolderAsync() => PickerError
            ? Task.FromException<string?>(new UnauthorizedAccessException())
            : Task.FromResult(Folder);
        public Task<bool> PreviewImportAsync(ProjectProfile draft, int skipped, IReadOnlySet<string> existingNames)
        {
            Previewed = true;
            return Task.FromResult(Preview?.Invoke(draft, skipped, existingNames) ?? throw new NotSupportedException());
        }
        public Task<bool> ConfigureProjectHealthAsync(ProjectProfile draft) =>
            Task.FromResult(Configure?.Invoke(draft) ?? throw new NotSupportedException());
        public string? RetryText { get; private set; }
        public string? RetryPrompt { get; private set; }
        public Task<string?> PromptTextAsync(string title, string body, string defaultText, string confirmLabel, string closeLabel)
        {
            if (_answers.Count == 1)
                (RetryText, RetryPrompt) = (defaultText, body);
            return Task.FromResult(_answers.Dequeue());
        }

        public void SetXamlRoot(Microsoft.UI.Xaml.XamlRoot root) => throw new NotSupportedException();
        public Task<bool> ShowConfirmationAsync(string title, string body, string confirm, string close) => Task.FromResult(true);
        public Task<bool> ShowRemediationAsync(RemediationDialogRequest request) => throw new NotSupportedException();
        public string? Message { get; private set; }
        public Task ShowMessageAsync(string title, string body, string close)
        {
            Message = body;
            return Task.CompletedTask;
        }
        public Task ShowExceptionAsync(string title, string message, string copy, string close) => throw new NotSupportedException();
    }

    private static PortCheckViewModel Create(Task<PortDiagnosis> diagnosis, Task<IReadOnlyList<int>>? suggestions = null,
        IDialogService? dialogs = null, IToastService? toast = null, ShellViewModel? shell = null,
        IProfilesStore? profiles = null, IFavoritesStore? favorites = null)
    {
        var settings = new InMemorySettingsStore();
        var lists = new EmptyPortLists();
        var loc = new Localizer(settings);
        shell ??= new ShellViewModel(loc, null!, null!, new(), settings, null!, null!, new(null!, null!, null!, loc));
        return new PortCheckViewModel(new PendingDiagnosis(diagnosis), null!, favorites ?? lists, settings, dialogs!,
            loc, new PendingSuggestions(suggestions ?? Task.FromResult<IReadOnlyList<int>>([8083])),
            profiles ?? lists, toast!, shell) { PortValue = 8081 };
    }

    private sealed class PendingDiagnosis(Task<PortDiagnosis> result) : IPortDiagnosticEngine
    {
        public Task<PortDiagnosis> DiagnoseAsync(int port, PortProtocol protocol, CancellationToken ct) => result;
    }

    private sealed class PendingSuggestions(Task<IReadOnlyList<int>> result) : IFreePortFinder
    {
        public Task<IReadOnlyList<int>> FindNearestAsync(
            int port, PortProtocol protocol, int count, bool avoidDynamicRange, CancellationToken ct) => result;
    }

}

internal sealed class EmptyPortLists : IFavoritesStore, IProfilesStore
{
    public bool LoadFailed => false;
    IReadOnlyList<FavoritePort> IFavoritesStore.Load() => [];
    List<ProjectProfile> IProfilesStore.Load() => [];
    public void Save(IReadOnlyList<FavoritePort> favorites) => throw new NotSupportedException();
    public void Save(IEnumerable<ProjectProfile> profiles) { }
}
