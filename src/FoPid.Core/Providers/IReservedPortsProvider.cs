namespace FoPid.Core.Providers;

public interface IReservedPortsProvider
{
    IReadOnlyList<(int Start, int End)> GetReservedRanges();
    bool IsPortReserved(int port);
}
