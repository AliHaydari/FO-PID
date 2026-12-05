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
    public RangeScanResultViewModel(int port, RangeScanStatus status, string statusText, string automationName, int? endPort = null)
    {
        Port = port;
        EndPort = endPort ?? port;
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

    public int EndPort { get; }

    public bool IsRange => EndPort > Port;

    public string PortLabel => IsRange ? $"{Port}–{EndPort}" : $"{Port}";

    public RangeScanStatus Status { get; }

    public string StatusText { get; }

    public string AutomationName { get; }

    public string Glyph { get; }

    public bool IsFree => Status == RangeScanStatus.Free;

    public bool IsOccupied => Status == RangeScanStatus.Occupied;

    public bool IsExcluded => Status == RangeScanStatus.Excluded;
}
