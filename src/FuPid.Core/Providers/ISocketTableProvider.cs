using FuPid.Core.Model;

namespace FuPid.Core.Providers;

public interface ISocketTableProvider
{
    IReadOnlyList<SocketOwner> GetAll();
}
