using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using FoPid.Core.Tests.Services;
using Microsoft.UI.Xaml;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class UpdateViewModelTests
{
    private readonly InMemorySettingsStore _store = new();
    private readonly Checker _checker = new();
    private readonly Installer _installer = new();
    private readonly Toast _toast = new();
    private readonly Localizer _loc;
    private readonly UpdateViewModel _updates;
    private readonly ShellViewModel _shell;

    public UpdateViewModelTests()
    {
        _loc = new Localizer(_store);
        _updates = new(_loc, _checker, _installer, _store);
        _shell = new(_loc, null!, null!, new(), _store, _updates, _toast, new(null!, null!, null!, _loc));
    }

    [Fact]
    public async Task NoticeFollowsLanguageAndDismissKeepsTheSettingsBadgeAndLink()
    {
        await _shell.CheckForUpdatesOnStartupAsync();
        Assert.True(_updates.ShowNotice);
        Assert.Empty(_toast.Messages);
        Assert.Equal(HorizontalAlignment.Right, _updates.Corner);
        Assert.Equal("Version 2.0.0 is available", _updates.Status);

        _loc.Language = AppLanguage.Persian;
        Assert.Equal(HorizontalAlignment.Left, _updates.Corner);
        Assert.Equal("نسخه 2.0.0 در دسترس است", _updates.Status);
        _updates.DismissCommand.Execute(null);
        Assert.False(_updates.ShowNotice);
        Assert.True(_updates.HasUpdate);
        Assert.Equal(_checker.Result.Url, _updates.ReleaseUri?.AbsoluteUri);
    }

    [Fact]
    public async Task DisabledStartupStillAllowsManualCheckWithoutPopup()
    {
        _store.Load().CheckForUpdatesOnStartup = false;
        await _shell.CheckForUpdatesOnStartupAsync();
        Assert.Equal(0, _checker.Count);
        await _updates.CheckNowCommand.ExecuteAsync(null);
        Assert.Equal(1, _checker.Count);
        Assert.True(_updates.HasUpdate);
        Assert.False(_updates.ShowNotice);
    }

    [Fact]
    public async Task SettingsShowsCurrentReleaseNotesInTheSelectedLanguageWithoutAnUpdate()
    {
        _checker.Result = _checker.Result with { IsNewer = false, Notes = "News\n<div dir=\"rtl\">اخبار</div>" };
        await _updates.CheckAsync(false);
        Assert.True(_updates.HasRelease);
        Assert.False(_updates.HasUpdate);
        Assert.Equal("News", _updates.Notes);
        _loc.Language = AppLanguage.Persian;
        Assert.Equal("اخبار", _updates.Notes);
        Assert.Equal(1, _checker.Count);
    }

    [Fact]
    public async Task TrayStartupKeepsSystemNotification()
    {
        _store.Load().StartMinimizedToTray = true;
        await _shell.CheckForUpdatesOnStartupAsync();
        Assert.Equal(_updates.AvailableLabel, Assert.Single(_toast.Messages));
    }

    [Theory]
    [InlineData(true, "Up to date")]
    [InlineData(false, "Could not check for updates")]
    public async Task NoUpdateOrFailureDoesNotAnnounce(bool succeeded, string status)
    {
        _checker.Result = new(succeeded, false, null, null);
        await _shell.CheckForUpdatesOnStartupAsync();
        Assert.False(_updates.HasUpdate);
        Assert.False(_updates.ShowNotice);
        Assert.Null(_updates.ReleaseUri);
        Assert.Equal(status, _updates.Status);
    }

    [Fact]
    public async Task StartupAndManualCheckDoNotOverlap()
    {
        _checker.Gate = new();
        var check = _shell.CheckForUpdatesOnStartupAsync();
        Assert.False(_updates.CheckNowCommand.CanExecute(null));
        await _updates.CheckAsync(false);
        _checker.Gate.SetResult();
        await check;
        Assert.Equal(1, _checker.Count);
        Assert.True(_updates.CheckNowCommand.CanExecute(null));
    }

    [Fact]
    public async Task ManualInstallDownloadsThenExitsOnlyAfterSuccessfulHandoff()
    {
        _checker.Result = UpdateInstallerTests.Release();
        await _updates.CheckAsync(true);
        Assert.Equal(0, _installer.Downloads);
        var exits = 0;
        _updates.ExitRequested += () => exits++;
        await _updates.InstallCommand.ExecuteAsync(null);
        _updates.OnExit();
        Assert.Equal(1, exits);
        Assert.Equal(1, _installer.Downloads);
        Assert.True(Assert.Single(_installer.Starts));
    }

    [Fact]
    public async Task OptInStagesOnCheckAndInstallsOnlyOnceOnRealExitWithoutRelaunch()
    {
        _store.Load().AutoInstallUpdates = true;
        _checker.Result = UpdateInstallerTests.Release();
        await _updates.CheckAsync(true);
        Assert.True(_updates.IsReady);
        Assert.Empty(_installer.Starts);
        _updates.OnExit();
        _updates.OnExit();
        Assert.False(Assert.Single(_installer.Starts));
    }

    [Fact]
    public async Task SettingsOptInPersistsAndTurningItOffClearsPendingInstall()
    {
        var settings = new SettingsViewModel(_loc, _store, null!, null!, _updates);
        _checker.Result = UpdateInstallerTests.Release();
        await _updates.CheckAsync(true);
        var changes = new List<string?>();
        _updates.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        settings.AutoInstallUpdates = true;
        Assert.True(_store.Load().AutoInstallUpdates);
        Assert.True(_updates.IsReady);
        settings.AutoInstallUpdates = false;
        Assert.False(_updates.IsReady);
        Assert.False(_store.Load().AutoInstallUpdates);
        Assert.Contains(nameof(UpdateViewModel.ShowInstallButton), changes);
        Assert.DoesNotContain(nameof(UpdateViewModel.HasUpdate), changes);
        Assert.DoesNotContain(string.Empty, changes);
        _updates.OnExit();
        Assert.Empty(_installer.Starts);
    }

    [Fact]
    public async Task PortableOrElevatedModeUsesGitHubOnly()
    {
        _installer.CanInstall = false;
        _checker.Result = UpdateInstallerTests.Release();
        _store.Load().AutoInstallUpdates = true;
        await _updates.CheckAsync(true);
        Assert.True(_updates.ShowManualLink);
        Assert.False(_updates.InstallCommand.CanExecute(null));
        Assert.Equal(0, _installer.Downloads);
    }

    [Fact]
    public async Task CancelStopsDownloadAndAllowsAnotherAttempt()
    {
        _checker.Result = UpdateInstallerTests.Release();
        _installer.Wait = true;
        await _updates.CheckAsync(false);
        var download = _updates.InstallCommand.ExecuteAsync(null);
        Assert.True(_updates.IsDownloading);
        Assert.False(_updates.CheckNowCommand.CanExecute(null));
        _updates.Cancel();
        await download;
        Assert.False(_updates.IsReady);
        Assert.True(_updates.InstallCommand.CanExecute(null));
        Assert.Empty(_installer.Starts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CorruptDownloadOrStartFailureKeepsTheAppOpen(bool corrupt)
    {
        _checker.Result = UpdateInstallerTests.Release();
        _installer.Corrupt = corrupt;
        _installer.FailStart = !corrupt;
        _updates.ExitRequested += () => Assert.Fail("Unexpected exit");
        await _updates.CheckAsync(false);
        await _updates.InstallCommand.ExecuteAsync(null);
        Assert.Equal(_loc[corrupt ? "Update.Invalid" : "Update.StartFailed"], _updates.TransferStatus);
        Assert.True(_updates.InstallCommand.CanExecute(null));
        Assert.Empty(_installer.Starts);
    }

    private sealed class Installer : IUpdateInstaller
    {
        public bool CanInstall { get; set; } = true;
        public bool Wait { get; set; }
        public bool Corrupt { get; set; }
        public bool FailStart { get; set; }
        public int Downloads { get; private set; }
        public List<bool> Starts { get; } = [];
        public Task DownloadAsync(UpdateAsset asset, IProgress<int> progress, CancellationToken token)
        {
            Downloads++;
            if (Corrupt) throw new InvalidDataException();
            return Wait ? Task.Delay(Timeout.Infinite, token) : Task.CompletedTask;
        }

        public void Start(UpdateAsset asset, bool restart)
        {
            if (FailStart) throw new IOException();
            Starts.Add(restart);
        }
        public void Discard() { }
    }

    private sealed class Checker : IUpdateChecker
    {
        public int Count { get; private set; }
        public TaskCompletionSource? Gate { get; set; }
        public UpdateCheckResult Result { get; set; } =
            new(true, true, "2.0.0", "https://github.com/AliHaydari/FO-PID/releases/tag/v2.0.0");

        public async Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken = default)
        {
            Count++;
            if (Gate != null) await Gate.Task;
            return Result;
        }
    }

    private sealed class Toast : IToastService
    {
        public List<string> Messages { get; } = [];
        public void Show(string title, string body) => Messages.Add(body);
    }
}
