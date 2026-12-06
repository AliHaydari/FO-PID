using FoPid.Core.Providers;

namespace FoPid.Core.Tests.Fakes;

public sealed class FakeReservedPortsProvider : IReservedPortsProvider
{
    public IReadOnlyList<(int Start, int End)> Ranges { get; set; } = [];

    /// <summary>The raw registry entries; <c>null</c> after <see cref="WriteRawEntries"/> got an empty list (value deleted).</summary>
    public IReadOnlyList<string>? Entries { get; set; } = [];

    public Exception? WriteException { get; set; }

    public IReadOnlyList<(int Start, int End)> GetReservedRanges() => Ranges;

    public bool IsPortReserved(int port) =>
        Ranges.Any(r => port >= r.Start && port <= r.End);

    public IReadOnlyList<string> ReadRawEntries() => Entries ?? [];

    public void WriteRawEntries(IReadOnlyList<string> entries)
    {
        if (WriteException is not null)
            throw WriteException;

        Entries = entries.Count == 0 ? null : entries;
    }
}
