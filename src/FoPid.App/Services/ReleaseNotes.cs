using System.Net;
using System.Text.RegularExpressions;
using FoPid.App.Localization;

namespace FoPid.App.Services;

public static partial class ReleaseNotes
{
    // Our bilingual GitHub releases put the Persian translation in a separate RTL block.
    public static string Format(string? body, AppLanguage language)
    {
        if (string.IsNullOrWhiteSpace(body)) return string.Empty;
        var text = body[..Math.Min(body.Length, 32768)];
        const string marker = "<div dir=\"rtl\">";
        var split = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (split >= 0)
        {
            var english = text[..split].Trim();
            var persian = text[(split + marker.Length)..].Split("</div>", 2)[0].Trim();
            text = (language == AppLanguage.Persian && persian.Length > 0) || english.Length == 0
                ? persian : english;
        }

        // Render plain selectable text. Never navigate to URLs or load images from the body.
        var paragraphs = new List<string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line is "" or "---" or "***") continue;
            if (paragraphs.Count == 0 && (line.StartsWith("## What's new in FO-PID ") ||
                line.StartsWith("## تازه‌های نسخهٔ "))) continue;
            line = Markup().Replace(line, "$1").Replace("**", "").Replace("`", "").TrimStart('#', ' ');
            if (line.StartsWith("- ") || line.StartsWith("* "))
                line = "• " + line[2..];
            if (line.Length > 0)
                paragraphs.Add(WebUtility.HtmlDecode(line));
        }
        return string.Join("\n\n", paragraphs);
    }

    [GeneratedRegex(@"!?\[([^\]]+)\]\([^)]*\)|<[^>]+>", RegexOptions.NonBacktracking)]
    private static partial Regex Markup();
}
