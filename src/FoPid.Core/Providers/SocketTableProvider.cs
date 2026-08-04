using FoPid.Core.Model;
using FoPid.Core.Native;

namespace FoPid.Core.Providers;

public sealed class SocketTableProvider : ISocketTableProvider
{
    public IReadOnlyList<SocketOwner> GetAll() => IpHlpApi.GetAllSocketOwners();
}
