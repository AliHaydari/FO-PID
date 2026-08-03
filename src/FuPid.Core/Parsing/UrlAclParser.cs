using System.Text.RegularExpressions;
using FuPid.Core.Model;

namespace FuPid.Core.Parsing;

internal static partial class UrlAclParser
{
    private static readonly Regex UrlLine = UrlLineRegex();
    private static readonly Regex UserLine = UserLineRegex();

    public static IReadOnlyList<UrlAclEntry> Parse(string output)
    {
        var entries = new List<UrlAclEntry>();
        if (string.IsNullOrEmpty(output))
            return entries;

        string? currentUrl = null;
        List<string>? currentUsers = null;

        void EmitCurrent()
        {
            if (currentUrl is null)
                return;

            entries.Add(new UrlAclEntry(
                currentUrl,
                UrlPortExtractor.Extract(currentUrl),
                currentUsers ?? []));
            currentUrl = null;
            currentUsers = null;
        }

        foreach (var rawLine in output.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');

            var urlMatch = UrlLine.Match(line);
            if (urlMatch.Success)
            {
                EmitCurrent();
                currentUrl = urlMatch.Groups[1].Value;
                currentUsers = [];
                continue;
            }

            if (currentUrl is null)
                continue;

            var userMatch = UserLine.Match(line);
            if (userMatch.Success)
                currentUsers!.Add(userMatch.Groups[1].Value.Trim());
        }

        EmitCurrent();
        return entries;
    }

    [GeneratedRegex(@"(https?://\S+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex UrlLineRegex();

    [GeneratedRegex(@"User:\s*(.+)", RegexOptions.Compiled)]
    private static partial Regex UserLineRegex();
}
