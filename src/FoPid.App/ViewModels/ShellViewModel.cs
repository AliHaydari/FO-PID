using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FoPid.App.Localization;
using FoPid.App.Services;
using FoPid.App.Views;
using FoPid.Core.Model;
using FoPid.Core.Platform;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace FoPid.App.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    private readonly IElevationContext _elevation;
    private readonly IDialogService _dialogService;
    private readonly PortCheckNavigationState _portCheckNav;
    private readonly ILocalizer _localizer;
    private readonly ISettingsStore _settingsStore;
    private readonly IUpdateChecker _updateChecker;
    private readonly IToastService _toast;
    private readonly PidLookupViewModel _pidLookup;
    private Type? _currentPageType;
    private bool _isPinned;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFullMode))]
    public partial bool IsCompact { get; private set; }

    public bool IsFullMode => !IsCompact;

    public bool IsPinned
    {
        get => _isPinned;
        set => SetProperty(ref _isPinned, IsCompact && value);
    }

    public string CompactLabel => Loc["Compact.Enter"];
    public string FullModeLabel => Loc["Compact.Exit"];
    public string PinLabel => Loc["Compact.Pin"];
    public string DetailsLabel => Loc["Compact.Details"];

    [RelayCommand]
    private void ToggleCompact()
    {
        if (IsCompact)
            ExitCompact();
        else
            IsCompact = true;
    }

    public void ExitCompact()
    {
        IsPinned = false;
        IsCompact = false;
    }

    [RelayCommand]
    private void ShowPortDetails() => SelectPage("PortCheck");

    [ObservableProperty]
    public partial bool IsUpdateBarOpen { get; set; }

    [ObservableProperty]
    public partial string UpdateMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Uri? UpdateUri { get; set; }

    public string UpdateDownloadText => Loc["Update.Download"];

    public async Task CheckForUpdatesOnStartupAsync()
    {
        if (!AppInfo.UpdatesEnabled || !_settingsStore.Load().CheckForUpdatesOnStartup)
            return;

        var result = await _updateChecker.CheckAsync(FoPid.Core.Versioning.AppVersionFormatter.FromAssembly(typeof(App).Assembly));
        if (!result.Succeeded || !result.IsNewer)
            return;

        UpdateMessage = string.Format(Loc["Update.Available"], result.Version);
        UpdateUri = Uri.TryCreate(result.Url, UriKind.Absolute, out var uri) ? uri : null;
        IsUpdateBarOpen = true;
        // The InfoBar is invisible while the window is hidden in the tray.
        if (_settingsStore.Load().StartMinimizedToTray)
            _toast.Show("FO-PID", UpdateMessage);
    }

    public ShellViewModel(
        ILocalizer loc,
        IElevationContext elevation,
        IDialogService dialogService,
        PortCheckNavigationState portCheckNav,
        ISettingsStore settingsStore,
        IUpdateChecker updateChecker,
        IToastService toast,
        PidLookupViewModel pidLookup)
    {
        _pidLookup = pidLookup;
        _pidLookup.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PidLookupViewModel.IsBusy))
                OpenPidLookupCommand.NotifyCanExecuteChanged();
        };
        _toast = toast;
        _settingsStore = settingsStore;
        _updateChecker = updateChecker;
        Loc = loc;
        _elevation = elevation;
        _dialogService = dialogService;
        _portCheckNav = portCheckNav;
        _localizer = loc;
        Loc.PropertyChanged += OnLocalizerPropertyChanged;
    }

    public ILocalizer Loc { get; }

    public FlowDirection FlowDirection => Loc.FlowDirection;

    public string NavPortCheckText => Loc["Shell.Nav.PortCheck"];

    public string NavAllPortsText => Loc["Shell.Nav.AllPorts"];

    public string NavRangeScanText => Loc["Shell.Nav.RangeScan"];

    public string NavPidLookupText => Loc["Shell.Nav.PidLookup"];

    public string NavContainersText => Loc["Shell.Nav.Containers"];

    public string NavPortCheckTip => $"{NavPortCheckText} (Ctrl+1)";

    public string NavAllPortsTip => $"{NavAllPortsText} (Ctrl+2)";

    public string NavRangeScanTip => $"{NavRangeScanText} (Ctrl+3)";

    public string NavPidLookupTip => $"{NavPidLookupText} (Ctrl+4)";

    public string NavContainersTip => $"{NavContainersText} (Ctrl+5)";

    public string NavSettingsTip => $"{NavSettingsText} (Ctrl+,)";

    public string NavSettingsText => Loc["Shell.Nav.Settings"];

    public string AppTitleText => Loc["Shell.AppTitle"];

    public string SearchTitle => Loc["SmartSearch.Title"];
    public string SearchHint => Loc["SmartSearch.Hint"];
    public string SearchExamples => Loc["SmartSearch.Examples"];

    public bool IsElevated => _elevation.IsElevated;

    public string ElevationBadgeText =>
        IsElevated ? Loc["Shell.Elevation.Administrator"] : Loc["Shell.Elevation.StandardUser"];

    public bool IsElevationBadgeClickable => !IsElevated;

    public Brush ElevationBadgeForeground =>
        IsElevated
            ? new SolidColorBrush(Colors.Green)
            : new SolidColorBrush(ColorHelper.FromArgb(255, 216, 59, 1));

    public event Action<Type>? RequestFrameNavigation;

    public event Action<string>? RequestNavSelection;

    public void SetCurrentPage(Type pageType) => _currentPageType = pageType;

    public void SelectPage(string tag)
    {
        ExitCompact();
        RequestNavSelection?.Invoke(tag);
    }

    private bool CanOpenPidLookup(int pid) => pid > 0 && !_pidLookup.IsBusy;

    [RelayCommand(CanExecute = nameof(CanOpenPidLookup))]
    private async Task OpenPidLookupAsync(int pid)
    {
        if (!CanOpenPidLookup(pid))
            return;

        _pidLookup.PidText = pid.ToString();
        SelectPage("PidLookup");
        await _pidLookup.LookupCommand.ExecuteAsync(null);
    }

    public void NavigateToPortCheck(int port, PortProtocol protocol)
    {
        _portCheckNav.Set(port, protocol);
        SetCurrentPage(typeof(PortCheckPage));
        SelectPage("PortCheck");
        RequestFrameNavigation?.Invoke(typeof(PortCheckPage));
    }

    [RelayCommand(CanExecute = nameof(CanRequestElevation))]
    private async Task RequestElevationAsync()
    {
        var launched = _elevation.TryRelaunchElevated(null);
        if (!launched)
        {
            await _dialogService.ShowMessageAsync(
                _localizer["Remediation.RelaunchElevated.Title"],
                _localizer["Dialog.UacCancelled"],
                _localizer["Dialog.Close"]);
        }
    }

    private bool CanRequestElevation() => !IsElevated;

    private void OnLocalizerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not ("" or nameof(ILocalizer.Language) or nameof(ILocalizer.FlowDirection)))
            return;

        OnPropertyChanged(nameof(FlowDirection));
        OnPropertyChanged(nameof(NavPortCheckText));
        OnPropertyChanged(nameof(NavAllPortsText));
        OnPropertyChanged(nameof(NavRangeScanText));
        OnPropertyChanged(nameof(NavPidLookupText));
        OnPropertyChanged(nameof(NavContainersText));
        OnPropertyChanged(nameof(NavSettingsText));
        OnPropertyChanged(nameof(NavPortCheckTip));
        OnPropertyChanged(nameof(NavAllPortsTip));
        OnPropertyChanged(nameof(NavRangeScanTip));
        OnPropertyChanged(nameof(NavPidLookupTip));
        OnPropertyChanged(nameof(NavContainersTip));
        OnPropertyChanged(nameof(NavSettingsTip));
        OnPropertyChanged(nameof(AppTitleText));
        OnPropertyChanged(nameof(CompactLabel));
        OnPropertyChanged(nameof(FullModeLabel));
        OnPropertyChanged(nameof(PinLabel));
        OnPropertyChanged(nameof(DetailsLabel));
        OnPropertyChanged(nameof(SearchTitle));
        OnPropertyChanged(nameof(SearchHint));
        OnPropertyChanged(nameof(SearchExamples));
        OnPropertyChanged(nameof(ElevationBadgeText));

        if (_currentPageType is not null)
            RequestFrameNavigation?.Invoke(_currentPageType);
    }
}
