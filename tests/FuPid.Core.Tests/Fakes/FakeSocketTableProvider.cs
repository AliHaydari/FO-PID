using FuPid.Core.Model;
using FuPid.Core.Providers;

namespace FuPid.Core.Tests.Fakes;

public sealed class FakeSocketTableProvider : ISocketTableProvider
{
    public IReadOnlyList<SocketOwner> Sockets { get; set; } = [];

    public IReadOnlyList<SocketOwner> GetAll() => Sockets;
}
