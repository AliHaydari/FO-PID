using CommunityToolkit.Mvvm.ComponentModel;
using FoPid.Core.Model;

namespace FoPid.App.ViewModels;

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

    public int Port => Socket.LocalPort;

    public string ProtocolText => Socket.Protocol == PortProtocol.Tcp ? "TCP" : "UDP";

    public string Address => Socket.LocalAddress;

    public string StateText => Socket.Protocol == PortProtocol.Udp
        ? "Listen"
        : Socket.State.ToString();

    public string ProcessName { get; }

    public int Pid => Socket.ProcessId;

    public string ServicesText { get; }

    public string? ExecutablePath { get; init; }

    public bool IsProtected { get; init; }
}
