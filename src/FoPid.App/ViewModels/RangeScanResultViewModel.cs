using CommunityToolkit.Mvvm.ComponentModel;
using FoPid.Core.Model;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;

namespace FoPid.App.ViewModels;

public enum RangeScanStatus
{
    Free,
    Occupied,
    Excluded,
}

public sealed partial class RangeScanResultViewModel : ObservableObject
{
    public RangeScanResultViewModel(int port, RangeScanStatus status, string statusText)
    {
        Port = port;
        Status = status;
        StatusText = statusText;
        Background = status switch
        {
            RangeScanStatus.Occupied => new SolidColorBrush(ColorHelper.FromArgb(255, 220, 53, 69)),
            RangeScanStatus.Excluded => new SolidColorBrush(ColorHelper.FromArgb(255, 255, 193, 7)),
            _ => new SolidColorBrush(ColorHelper.FromArgb(255, 40, 167, 69)),
        };
        Foreground = status == RangeScanStatus.Excluded
            ? new SolidColorBrush(Colors.Black)
            : new SolidColorBrush(Colors.White);
    }

    public int Port { get; }

    public RangeScanStatus Status { get; }

    public string StatusText { get; }

    public Brush Background { get; }

    public Brush Foreground { get; }
}
