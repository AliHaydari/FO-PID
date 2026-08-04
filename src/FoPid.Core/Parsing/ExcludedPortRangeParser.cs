using System.Text.RegularExpressions;
using FoPid.Core.Model;

namespace FoPid.Core.Parsing;

internal static partial class ExcludedPortRangeParser
{
    private static readonly Regex RangeLine = RangeLineRegex();

    public static IReadOnlyList<ExcludedPortRange> Parse(
        string output, PortProtocol protocol, bool isIPv6)
    {
        var ranges = new List<ExcludedPortRange>();
        if (string.IsNullOrEmpty(output))
            return ranges;

        foreach (var line in output.Split('\n'))
        {
            var match = RangeLine.Match(line);
            if (!match.Success)
                continue;

            var start = int.Parse(match.Groups[1].Value);
            var end = int.Parse(match.Groups[2].Value);
            if (start < 1 || start > end || end > 65535)
                continue;

            var isAdministered = match.Groups[3].Success;
            ranges.Add(new ExcludedPortRange(protocol, isIPv6, start, end, isAdministered));
        }

        return ranges;
    }

    [GeneratedRegex(@"^\s*(\d{1,5})\s+(\d{1,5})\s*(\*)?\s*$", RegexOptions.Compiled)]
    private static partial Regex RangeLineRegex();
}
