using System.Text.RegularExpressions;
using FoPid.Core.Model;

namespace FoPid.Core.Parsing;

internal static partial class PortProxyParser
{
    private static readonly Regex DataLine = DataLineRegex();
    private static readonly Regex KindLine = KindLineRegex();

    public static IReadOnlyList<PortProxyEntry> Parse(string output)
    {
        var entries = new List<PortProxyEntry>();
        if (string.IsNullOrEmpty(output))
            return entries;

        var currentKind = "v4tov4";

        foreach (var rawLine in output.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');

            var kindMatch = KindLine.Match(line);
            if (kindMatch.Success)
                currentKind = kindMatch.Groups[1].Value;

            var dataMatch = DataLine.Match(line);
            if (!dataMatch.Success)
                continue;

            entries.Add(new PortProxyEntry(
                currentKind,
                dataMatch.Groups[1].Value,
                int.Parse(dataMatch.Groups[2].Value),
                dataMatch.Groups[3].Value,
                int.Parse(dataMatch.Groups[4].Value)));
        }

        return entries;
    }

    [GeneratedRegex(@"^\s*(\S+)\s+(\d{1,5})\s+(\S+)\s+(\d{1,5})\s*$", RegexOptions.Compiled)]
    private static partial Regex DataLineRegex();

    [GeneratedRegex(@"\b(v4tov4|v4tov6|v6tov4|v6tov6)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex KindLineRegex();
}
