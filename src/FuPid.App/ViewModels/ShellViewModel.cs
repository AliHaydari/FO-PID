using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuPid.App.Localization;
using FuPid.Core.Platform;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace FuPid.App.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    private readonly IElevationContext _elevation;
    private Type? _currentPageType;

    public ShellViewModel(ILocalizer loc, IElevationContext elevation)
    {
        Loc = loc;
        _elevation = elevation;
        Loc.PropertyChanged += OnLocalizerPropertyChanged;
    }

    public ILocalizer Loc { get; }

    public FlowDirection FlowDirection => Loc.FlowDirection;

    public string NavPortCheckText => Loc["Shell.Nav.PortCheck"];

    public string NavAllPortsText => Loc["Shell.Nav.AllPorts"];

    public string NavRangeScanText => Loc["Shell.Nav.RangeScan"];

    public string NavSettingsText => Loc["Shell.Nav.Settings"];

    public string AppTitleText => Loc["Shell.AppTitle"];

    public bool IsElevated => _elevation.IsElevated;

    public string ElevationBadgeText =>
        IsElevated ? Loc["Shell.Elevation.Administrator"] : Loc["Shell.Elevation.StandardUser"];

    public bool IsElevationBadgeClickable => !IsElevated;

    public Brush ElevationBadgeForeground =>
        IsElevated
            ? new SolidColorBrush(Colors.Green)
            : new SolidColorBrush(ColorHelper.FromArgb(255, 216, 59, 1));

    public event Action<Type>? RequestFrameNavigation;

    public void SetCurrentPage(Type pageType) => _currentPageType = pageType;

    [RelayCommand(CanExecute = nameof(CanRequestElevation))]
    private void RequestElevation() => _elevation.TryRelaunchElevated(null);

    private bool CanRequestElevation() => !IsElevated;

    private void OnLocalizerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not ("" or nameof(ILocalizer.Language) or nameof(ILocalizer.FlowDirection)))
            return;

        OnPropertyChanged(nameof(FlowDirection));
        OnPropertyChanged(nameof(NavPortCheckText));
        OnPropertyChanged(nameof(NavAllPortsText));
        OnPropertyChanged(nameof(NavRangeScanText));
        OnPropertyChanged(nameof(NavSettingsText));
        OnPropertyChanged(nameof(AppTitleText));
        OnPropertyChanged(nameof(ElevationBadgeText));

        if (_currentPageType is not null)
            RequestFrameNavigation?.Invoke(_currentPageType);
    }
}
