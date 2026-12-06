using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace FoPid.Core.Providers;

public sealed partial class ReservedPortsProvider : IReservedPortsProvider
{
    private const string KeyPath = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";
    private const string ValueName = "ReservedPorts";

    private static readonly Regex RangePattern = RangePatternRegex();

    public IReadOnlyList<(int Start, int End)> GetReservedRanges()
    {
        var ranges = new List<(int Start, int End)>();
        foreach (var entry in ReadRawEntries())
            if (TryParseRange(entry, out var start, out var end))
                ranges.Add((start, end));

        return ranges;
    }

    public bool IsPortReserved(int port) =>
        GetReservedRanges().Any(r => port >= r.Start && port <= r.End);

    public IReadOnlyList<string> ReadRawEntries()
    {
        using var key = Registry.LocalMachine.OpenSubKey(KeyPath);
        return key?.GetValue(ValueName) as string[] ?? [];
    }

    public void WriteRawEntries(IReadOnlyList<string> entries)
    {
        using var key = Registry.LocalMachine.OpenSubKey(KeyPath, writable: true)
            ?? throw new IOException($@"Registry key HKLM\{KeyPath} was not found.");
        if (entries.Count == 0)
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        else
            key.SetValue(ValueName, entries.ToArray(), RegistryValueKind.MultiString);
    }

    /// <summary>Parses a "start-end" entry (surrounding whitespace allowed) into a valid port range.</summary>
    public static bool TryParseRange(string entry, out int start, out int end)
    {
        start = end = 0;
        var match = RangePattern.Match(entry.Trim());
        return match.Success
            && int.TryParse(match.Groups[1].Value, out start)
            && int.TryParse(match.Groups[2].Value, out end)
            && start >= 1 && start <= end && end <= 65535;
    }

    [GeneratedRegex(@"^(\d+)-(\d+)$", RegexOptions.Compiled)]
    private static partial Regex RangePatternRegex();
}
