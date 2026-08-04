using FoPid.Core.Model;
using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeSocketTableProvider : ISocketTableProvider
{
    public IReadOnlyList<SocketOwner> Sockets { get; set; } = [];

    public IReadOnlyList<SocketOwner> GetAll() => Sockets;
}
