namespace FoPid.Core.Providers;

public interface IReservedPortsProvider
{
    IReadOnlyList<(int Start, int End)> GetReservedRanges();
    bool IsPortReserved(int port);

    /// <summary>The raw REG_MULTI_SZ entries, unparsed and in order; empty when the value is missing.</summary>
    IReadOnlyList<string> ReadRawEntries();

    /// <summary>Writes the raw entries back; an empty list deletes the value.</summary>
    void WriteRawEntries(IReadOnlyList<string> entries);
}
