using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.Core.Versioning;
using Microsoft.UI.Xaml;

namespace FoPid.App.ViewModels;

public partial class UpdateViewModel : ObservableObject
{
    private readonly ILocalizer _loc;
    private readonly IUpdateChecker _checker;
    private readonly string _current = AppVersionFormatter.FromAssembly(typeof(App).Assembly);
    private UpdateCheckResult? _latest;
    private readonly IUpdateInstaller _installer;
    private readonly ISettingsStore _settings;
    private CancellationTokenSource? _download;
    private bool _background;
    private bool _started;
    private string? _errorKey;

    public UpdateViewModel(ILocalizer loc, IUpdateChecker checker, IUpdateInstaller installer, ISettingsStore settings)
    {
        _loc = loc;
        _checker = checker;
        _installer = installer;
        _settings = settings;
        loc.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ILocalizer.Language))
                OnPropertyChanged(string.Empty);
        };
    }

    public event Action? ExitRequested;

    public bool CanInstall => _installer.CanInstall;
    public bool CanOfferInstall => CanInstall && HasUpdate && _latest?.Installer != null;
    public bool ShowManualLink => HasUpdate && !CanOfferInstall;
    public string ManualLabel => _loc["Update.Manual"];
    public string AutoLabel => _loc["Update.Auto"];
    public string CancelLabel => _loc["Update.Cancel"];
    public string InstallLabel => _loc[IsReady ? "Update.Restart" : "Update.Install"];
    public string TransferStatus => IsDownloading ? _loc.Format("Update.Progress", Percent) :
        IsReady ? _loc["Update.Ready"] : _errorKey != null ? _loc[_errorKey] : "";
    public bool ShowTransferStatus => IsDownloading || IsReady || _errorKey != null;
    public bool ShowInstallButton => CanOfferInstall && !IsDownloading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TransferStatus))]
    public partial int Percent { get; private set; }

    [ObservableProperty]
    public partial bool IsDownloading { get; private set; }

    [ObservableProperty]
    public partial bool IsReady { get; private set; }

    private void RefreshTransfer()
    {
        // Rebinding the release would reopen notes the user has collapsed.
        OnPropertyChanged(nameof(TransferStatus));
        OnPropertyChanged(nameof(ShowTransferStatus));
        OnPropertyChanged(nameof(ShowInstallButton));
        OnPropertyChanged(nameof(InstallLabel));
        CheckNowCommand.NotifyCanExecuteChanged();
        InstallCommand.NotifyCanExecuteChanged();
    }

    private bool CanStart() => CanOfferInstall && !IsChecking && !IsDownloading && !_started;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private Task InstallAsync() => DownloadAsync(restart: true);

    [RelayCommand]
    public void Cancel() => _download?.Cancel();

    public Task ApplyAutomaticUpdatesAsync()
    {
        var settings = _settings.Load();
        if (settings.CheckForUpdatesOnStartup && settings.AutoInstallUpdates)
            return DownloadAsync(restart: false);

        if (_background) Cancel();
        if (IsReady)
        {
            _installer.Discard();
            IsReady = false;
            RefreshTransfer();
        }
        return Task.CompletedTask;
    }

    private async Task DownloadAsync(bool restart)
    {
        if (!CanStart()) return;
        if (!IsReady)
        {
            using var cancel = new CancellationTokenSource();
            _download = cancel;
            _background = !restart;
            IsDownloading = true;
            _errorKey = null;
            Percent = 0;
            RefreshTransfer();
            try
            {
                var progress = new Progress<int>(value =>
                {
                    if (_download == cancel) Percent = value;
                });
                await _installer.DownloadAsync(_latest!.Installer!, progress, cancel.Token);
                cancel.Token.ThrowIfCancellationRequested();
                IsReady = true;
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                _installer.Discard();
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
                or System.Net.Http.HttpRequestException or OperationCanceledException or InvalidOperationException)
            {
                _errorKey = ex is InvalidDataException ? "Update.Invalid" : "Update.DownloadFailed";
            }
            finally
            {
                _download = null;
                IsDownloading = false;
                RefreshTransfer();
            }
        }

        if (restart && TryStart(restart: true))
            ExitRequested?.Invoke();
    }

    public void OnExit()
    {
        Cancel();
        if (!IsReady || _started) return;
        var settings = _settings.Load();
        if (settings.AutoInstallUpdates && settings.CheckForUpdatesOnStartup)
            TryStart(restart: false);
    }

    private bool TryStart(bool restart)
    {
        if (!IsReady || _started) return false;
        try
        {
            _installer.Start(_latest!.Installer!, restart);
            _started = true;
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _installer.Discard();
            IsReady = false;
            _errorKey = ex is InvalidDataException ? "Update.Invalid" : "Update.StartFailed";
            RefreshTransfer();
            return false;
        }
    }

    public HorizontalAlignment Corner => _loc.FlowDirection == FlowDirection.RightToLeft
        ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    public string Title => _loc["Update.Title"];
    public string ReviewLabel => _loc["Update.Review"];
    public string LaterLabel => _loc["Update.Later"];
    public string InstalledLabel => _loc.Format("Update.Installed", _current);
    public string AvailableLabel => _loc.Format("Update.Available", _latest?.Version ?? "");
    public bool HasUpdate => _latest?.IsNewer == true;
    public Uri? ReleaseUri => Uri.TryCreate(_latest?.Url, UriKind.Absolute, out var uri) ? uri : null;
    public bool HasRelease => ReleaseUri != null;
    public string NotesTitle => _loc.Format("Update.NotesTitle", _latest?.Version ?? "");
    public string GitHubLabel => _loc["Update.GitHub"];
    public string Notes
    {
        get
        {
            var text = ReleaseNotes.Format(_latest?.Notes, _loc.Language);
            return text.Length == 0 ? _loc["Update.NoNotes"] : text;
        }
    }

    public string Status => IsChecking ? _loc["Update.Checking"] : _latest switch
    {
        null => InstalledLabel,
        { Succeeded: false } => _loc["Update.Failed"],
        { IsNewer: true } => AvailableLabel,
        _ => _loc["Update.UpToDate"],
    };

    [ObservableProperty]
    public partial bool ShowNotice { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyCanExecuteChangedFor(nameof(CheckNowCommand), nameof(InstallCommand))]
    public partial bool IsChecking { get; private set; }

    [RelayCommand]
    public void Dismiss() => ShowNotice = false;

    private bool CanCheck() => !IsChecking && !IsDownloading && !IsReady && !_started;

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private Task CheckNowAsync() => CheckAsync(false);

    public async Task CheckAsync(bool notify)
    {
        if (!CanCheck()) return;
        _errorKey = null;
        IsChecking = true;
        try
        {
            _latest = await _checker.CheckAsync(_current);
            ShowNotice = notify && HasUpdate;
        }
        finally
        {
            IsChecking = false;
            OnPropertyChanged(string.Empty);
        }
        await ApplyAutomaticUpdatesAsync();
    }
}
