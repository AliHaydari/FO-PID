using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.ViewModels;
using Microsoft.UI.Xaml;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class UpdateViewModelTests
{
    private readonly InMemorySettingsStore _store = new();
    private readonly Checker _checker = new();
    private readonly Toast _toast = new();
    private readonly Localizer _loc;
    private readonly UpdateViewModel _updates;
    private readonly ShellViewModel _shell;

    public UpdateViewModelTests()
    {
        _loc = new Localizer(_store);
        _updates = new(_loc, _checker);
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
