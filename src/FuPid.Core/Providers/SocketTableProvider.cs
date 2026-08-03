using FuPid.Core.Model;
using FuPid.Core.Native;

namespace FuPid.Core.Providers;

public sealed class SocketTableProvider : ISocketTableProvider
{
    public IReadOnlyList<SocketOwner> GetAll() => IpHlpApi.GetAllSocketOwners();
}
