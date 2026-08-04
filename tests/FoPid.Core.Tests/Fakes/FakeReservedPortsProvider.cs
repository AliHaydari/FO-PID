using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeReservedPortsProvider : IReservedPortsProvider
{
    public IReadOnlyList<(int Start, int End)> Ranges { get; set; } = [];

    public IReadOnlyList<(int Start, int End)> GetReservedRanges() => Ranges;

    public bool IsPortReserved(int port) =>
        Ranges.Any(r => port >= r.Start && port <= r.End);
}
