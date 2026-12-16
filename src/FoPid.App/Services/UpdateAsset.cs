using System.Text.Json;

namespace FoPid.App.Services;

public sealed record UpdateAsset
{
    private UpdateAsset(Uri uri, long size, string sha256)
    {
        Uri = uri;
        Size = size;
        Sha256 = sha256;
    }

    public Uri Uri { get; }
    public long Size { get; }
    public string Sha256 { get; }

    public static UpdateAsset? FromRelease(JsonElement release, string tag)
    {
        if (!tag.StartsWith('v') || !Version.TryParse(tag[1..], out var version) ||
            version.Build < 0 || version.Revision >= 0 || tag != $"v{version}" ||
            !release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;

        var name = $"FO-PID-Setup-{version}.exe";
        var url = $"https://github.com/{AppInfo.UpdateRepository}/releases/download/{tag}/{name}";
        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object || Field(asset, "name") != name ||
                Field(asset, "state") != "uploaded" || Field(asset, "browser_download_url") != url ||
                !asset.TryGetProperty("size", out var size) || size.ValueKind != JsonValueKind.Number ||
                !size.TryGetInt64(out var length) || length is <= 0 or > 256 * 1024 * 1024 ||
                Field(asset, "digest") is not { Length: 71 } digest || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
                !digest[7..].All(System.Uri.IsHexDigit))
                continue;

            return new(new Uri(url), length, digest[7..]);
        }
        return null;
    }

    private static string? Field(JsonElement asset, string name) =>
        asset.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;
}
