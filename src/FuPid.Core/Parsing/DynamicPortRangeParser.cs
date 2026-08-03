using System.Text.RegularExpressions;
using FuPid.Core.Model;

namespace FuPid.Core.Parsing;

internal static partial class DynamicPortRangeParser
{
    private static readonly Regex ValueLine = ValueLineRegex();

    public static DynamicPortRange? Parse(
        string output, PortProtocol protocol, bool isIPv6)
    {
        if (string.IsNullOrEmpty(output))
            return null;

        var values = new List<int>();
        foreach (Match match in ValueLine.Matches(output))
            values.Add(int.Parse(match.Groups[1].Value));

        if (values.Count < 2)
            return null;

        return new DynamicPortRange(protocol, isIPv6, values[0], values[1]);
    }

    [GeneratedRegex(@":\s*(\d+)\s*$", RegexOptions.Multiline | RegexOptions.Compiled)]
    private static partial Regex ValueLineRegex();
}
