using CommunityToolkit.Mvvm.ComponentModel;

namespace FoPid.App.ViewModels;

public enum RangeScanStatus
{
    Free,
    Occupied,
    Excluded,
}

public sealed partial class RangeScanResultViewModel : ObservableObject
{
    public RangeScanResultViewModel(int port, RangeScanStatus status, string statusText, string automationName)
    {
        Port = port;
        Status = status;
        StatusText = statusText;
        AutomationName = automationName;
        Glyph = status switch
        {
            RangeScanStatus.Occupied => "",
            RangeScanStatus.Excluded => "",
            _ => "",
        };
    }

    public int Port { get; }

    public RangeScanStatus Status { get; }

    public string StatusText { get; }

    public string AutomationName { get; }

    public string Glyph { get; }

    public bool IsFree => Status == RangeScanStatus.Free;

    public bool IsOccupied => Status == RangeScanStatus.Occupied;

    public bool IsExcluded => Status == RangeScanStatus.Excluded;
}
