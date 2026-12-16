using System.Globalization;
using System.Text.RegularExpressions;
using FoPid.Core.Model;

namespace FoPid.App.Services;

public abstract partial record SmartSearchQuery
{
    public sealed record Pid(int Id) : SmartSearchQuery;
    public sealed record Process(string Name) : SmartSearchQuery;
    public sealed record Range(int From, int To, PortProtocol Protocol) : SmartSearchQuery;
    public sealed record Ports(IReadOnlyList<ProfilePort> Items) : SmartSearchQuery;

    public static SmartSearchQuery? Parse(string input)
    {
        var text = NormalizeDigits(input.Trim());
        if (text.StartsWith("pid:", StringComparison.OrdinalIgnoreCase))
            return PositiveNumber(text[4..].Trim(), out var pid) ? new Pid(pid) : null;

        var range = RangePattern().Match(text);
        if (range.Success)
            return PortNumber(range.Groups[1].Value, out var from) && PortNumber(range.Groups[2].Value, out var to) && from <= to
                ? new Range(from, to, ParseProtocol(range.Groups[3].Value)) : null;

        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(text, UriKind.Absolute, out var url) && url.Port is > 0 and <= 65535
                ? Single(url.Port, PortProtocol.Tcp) : null;

        if (ProcessPattern().IsMatch(text))
            return new Process(text);

        // A Docker mapping can include a second, container-side endpoint. Use the first local binding.
        var endpoint = EndpointPattern().Match(text);
        if (endpoint.Success)
            return PortNumber(endpoint.Groups["port"].Value, out var port)
                ? Single(port, ParseProtocol(endpoint.Groups["transport"].Value)) : null;

        var ports = ParsePorts(text);
        return ports.Count == 0 ? null : new Ports(ports);
    }

    private static Ports Single(int port, PortProtocol protocol) =>
        new(new[] { new ProfilePort { Port = port, Protocol = protocol } });

    internal static List<ProfilePort> ParsePorts(string input)
    {
        var ports = new List<ProfilePort>();
        var seen = new HashSet<(int, PortProtocol)>();
        foreach (var token in NormalizeDigits(input).Split([',', '،', ';', ' '],
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = token.Split('/');
            if (parts.Length > 2 || !PortNumber(parts[0], out var port))
                return [];
            var suffix = parts.Length == 2 ? parts[1] : "tcp";
            if (!suffix.Equals("tcp", StringComparison.OrdinalIgnoreCase) && !suffix.Equals("udp", StringComparison.OrdinalIgnoreCase))
                return [];

            var protocol = ParseProtocol(suffix);
            if (seen.Add((port, protocol)))
                ports.Add(new ProfilePort { Port = port, Protocol = protocol });
        }

        return ports;
    }

    private static PortProtocol ParseProtocol(string value) =>
        value.Equals("udp", StringComparison.OrdinalIgnoreCase) ? PortProtocol.Udp : PortProtocol.Tcp;

    private static bool PositiveNumber(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;

    private static bool PortNumber(string text, out int port) => PositiveNumber(text, out port) && port <= 65535;

    internal static string NormalizeDigits(string text) =>
        text.Any(c => !char.IsAscii(c) && char.IsDigit(c))
            ? string.Concat(text.Select(c => char.IsDigit(c) ? (char)('0' + char.GetNumericValue(c)) : c))
            : text;

    [GeneratedRegex(@"^([0-9]+)\s*-\s*([0-9]+)(?:/(tcp|udp))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RangePattern();

    [GeneratedRegex(@"^(?:[\p{L}_][\w.-]*|\w[\w .-]*\.(?:exe|dll))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProcessPattern();

    [GeneratedRegex("""
        (?:
            (?:\b(?<transport>tcp|udp)\s+)?
            (?:\blocalhost|\b(?:[0-9]{1,3}\.){3}[0-9]{1,3}|\[[0-9a-f:]+\]|\*):
          | \bport\s*[:=]?\s*['"]?
          | (?<![\w.-])(?=[0-9]+\s*->\s*[0-9]+/(?:tcp|udp)\b)
        )
        (?<port>[0-9]+)\b
        (?:(?:\s*->\s*[0-9]+)?/(?<transport>tcp|udp)\b)?
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex EndpointPattern();
}
