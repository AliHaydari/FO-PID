using CommunityToolkit.Mvvm.ComponentModel;
using FoPid.App.Localization;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

public enum RowChange { None, New, Gone }

public sealed partial class AllPortsRowViewModel : ObservableObject
{
    public AllPortsRowViewModel(
        SocketOwner socket,
        string? processName,
        string servicesText)
    {
        Socket = socket;
        ProcessName = processName ?? "—";
        ServicesText = servicesText;
    }

    public SocketOwner Socket { get; }

    public string Key => Socket.Protocol == PortProtocol.Tcp && Socket.State != TcpConnState.Listen
        ? $"{Socket.Protocol}|{Socket.LocalAddress}|{Socket.LocalPort}|{Socket.ProcessId}|{Socket.RemoteAddress}:{Socket.RemotePort}"
        : $"{Socket.Protocol}|{Socket.LocalAddress}|{Socket.LocalPort}|{Socket.ProcessId}";

    public ILocalizer? Loc { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNew), nameof(IsGone), nameof(ChangeText), nameof(RowOpacity))]
    public partial RowChange Change { get; set; }

    public bool IsNew => Change == RowChange.New;

    public bool IsGone => Change == RowChange.Gone;

    public double RowOpacity => IsGone ? 0.6 : 1;

    public string ChangeText => Loc?[IsGone ? "AllPorts.Badge.Gone" : "AllPorts.Badge.New"] ?? string.Empty;

    public int Port => Socket.LocalPort;

    public string ProtocolText => Socket.Protocol == PortProtocol.Tcp ? "TCP" : "UDP";

    public string Address => Socket.LocalAddress;

    public string StateText => Socket.Protocol == PortProtocol.Udp
        ? "Listen"
        : Socket.State.ToString();

    public string ProcessName { get; }

    internal ProcessLabel? Label { get; init; }
    public string DisplayName => Label?.Name ?? ProcessName;
    public string ProcessTip => Label?.Target ?? ProcessName;

    public int Pid => Socket.ProcessId;

    public string ServicesText { get; }

    public string? ExecutablePath { get; init; }

    public DateTime? ProcessStartTime { get; init; }

    public bool IsProtected { get; init; }
}
