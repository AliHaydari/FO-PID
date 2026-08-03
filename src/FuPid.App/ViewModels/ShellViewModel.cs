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

    public ShellViewModel(ILocalizer loc, IElevationContext elevation)
    {
        Loc = loc;
        _elevation = elevation;
    }

    public ILocalizer Loc { get; }

    public FlowDirection FlowDirection => Loc.FlowDirection;

    public bool IsElevated => _elevation.IsElevated;

    public string ElevationBadgeText =>
        IsElevated ? "Administrator" : "Standard user — click to elevate";

    public bool IsElevationBadgeClickable => !IsElevated;

    public Brush ElevationBadgeForeground =>
        IsElevated
            ? new SolidColorBrush(Colors.Green)
            : new SolidColorBrush(ColorHelper.FromArgb(255, 216, 59, 1));

    [RelayCommand(CanExecute = nameof(CanRequestElevation))]
    private void RequestElevation() => _elevation.TryRelaunchElevated(null);

    private bool CanRequestElevation() => !IsElevated;
}
