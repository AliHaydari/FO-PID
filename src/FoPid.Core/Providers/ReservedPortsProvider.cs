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
        using var key = Registry.LocalMachine.OpenSubKey(KeyPath);
        if (key is null)
            return [];

        var raw = key.GetValue(ValueName) as string[];
        if (raw is null || raw.Length == 0)
            return [];

        var ranges = new List<(int Start, int End)>();
        foreach (var entry in raw)
        {
            var match = RangePattern.Match(entry);
            if (!match.Success)
                continue;

            var start = int.Parse(match.Groups[1].Value);
            var end = int.Parse(match.Groups[2].Value);
            if (start >= 1 && start <= end && end <= 65535)
                ranges.Add((start, end));
        }

        return ranges;
    }

    public bool IsPortReserved(int port) =>
        GetReservedRanges().Any(r => port >= r.Start && port <= r.End);

    [GeneratedRegex(@"^(\d+)-(\d+)$", RegexOptions.Compiled)]
    private static partial Regex RangePatternRegex();
}
