using System.Text.RegularExpressions;

namespace FoPid.Core.Parsing;

internal static partial class UrlPortExtractor
{
    private static readonly Regex PortFallback = PortFallbackRegex();

    public static int? Extract(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Port > 0)
            return uri.Port;

        var match = PortFallback.Match(url);
        return match.Success ? int.Parse(match.Groups[1].Value) : null;
    }

    [GeneratedRegex(@":(\d+)/", RegexOptions.Compiled)]
    private static partial Regex PortFallbackRegex();
}
