using FoPid.Core.Model;

namespace FoPid.Core.Providers;

public interface ISocketTableProvider
{
    IReadOnlyList<SocketOwner> GetAll();
}
