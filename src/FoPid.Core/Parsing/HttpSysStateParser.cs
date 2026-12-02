using System.Text.RegularExpressions;
using FoPid.Core.Model;

namespace FoPid.Core.Parsing;

internal static partial class HttpSysStateParser
{
    private static readonly Regex ProcessLine = ProcessLineRegex();
    private static readonly Regex ServicesLine = ServicesLineRegex();
    private static readonly Regex UrlLine = UrlLineRegex();
    private static readonly Regex QueueLine = QueueLineRegex();

    public static IReadOnlyList<HttpSysRegistration> Parse(string output)
    {
        var registrations = new List<HttpSysRegistration>();
        if (string.IsNullOrEmpty(output))
            return registrations;

        int? currentPid = null;
        string? currentImage = null;
        List<string>? currentServices = null;
        List<string>? currentUrls = null;
        string? queueName = null;

        void EmitCurrent()
        {
            if (currentPid is null)
                return;

            registrations.Add(new HttpSysRegistration(
                currentPid.Value,
                currentImage ?? string.Empty,
                currentServices ?? [],
                currentUrls ?? [],
                queueName));
            currentPid = null;
            currentImage = null;
            currentServices = null;
            currentUrls = null;
        }

        foreach (var rawLine in output.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');

            var queueMatch = QueueLine.Match(line);
            if (queueMatch.Success)
            {
                EmitCurrent();
                var name = queueMatch.Groups[1].Value;
                queueName = name.StartsWith("Request queue is unnamed", StringComparison.OrdinalIgnoreCase) ? null : name;
                continue;
            }

            var processMatch = ProcessLine.Match(line);
            if (processMatch.Success)
            {
                EmitCurrent();
                currentPid = int.Parse(processMatch.Groups[1].Value);
                currentImage = processMatch.Groups[2].Value.Trim();
                currentServices = [];
                currentUrls = [];
                continue;
            }

            if (currentPid is null)
                continue;

            var servicesMatch = ServicesLine.Match(line);
            if (servicesMatch.Success)
            {
                currentServices = servicesMatch.Groups[1].Value
                    .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .ToList();
                continue;
            }

            var urlMatch = UrlLine.Match(line);
            if (urlMatch.Success)
                currentUrls!.Add(urlMatch.Groups[1].Value);
        }

        EmitCurrent();
        return registrations;
    }

    // Top-level only: the same label repeats indented inside "URL groups" and must not start a new queue.
    [GeneratedRegex(@"^Request queue name:\s*(.+?)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex QueueLineRegex();

    [GeneratedRegex(@"^\s*ID:\s*(\d+),\s*image:\s*(.+?)\s*$", RegexOptions.Compiled)]
    private static partial Regex ProcessLineRegex();

    [GeneratedRegex(@"^\s*Services:\s*(.+?)\s*$", RegexOptions.Compiled)]
    private static partial Regex ServicesLineRegex();

    [GeneratedRegex(@"^\s*(https?://\S+)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex UrlLineRegex();
}
