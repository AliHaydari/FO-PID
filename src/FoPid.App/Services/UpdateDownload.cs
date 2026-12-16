using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

namespace FoPid.App.Services;

public static class UpdateDownload
{
    public static async Task SaveAsync(HttpClient client, UpdateAsset asset, string destination,
        IProgress<int> progress, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        var ct = timeout.Token;
        using var first = await client.GetAsync(asset.Uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        // Follow GitHub's signed asset redirect only, with automatic redirects disabled.
        using var redirected = first.StatusCode == HttpStatusCode.Found &&
            first.Headers.Location is { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true,
                UserInfo: "", Host: "release-assets.githubusercontent.com" or "objects.githubusercontent.com" } cdn
            ? await client.GetAsync(cdn, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false) : null;
        var response = redirected ?? first;
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != asset.Size)
            throw new InvalidDataException();

        var partial = destination + ".part";
        await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var file = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        try
        {
            await using (file)
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                int read, previous = -1;
                long total = 0;
                while ((read = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > asset.Size) throw new InvalidDataException();
                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    var percent = (int)(100 * total / asset.Size);
                    if (percent != previous) progress.Report(percent);
                    previous = percent;
                }
                if (total != asset.Size || !Matches(hash.GetHashAndReset(), asset))
                    throw new InvalidDataException();
            }
            ct.ThrowIfCancellationRequested();
            File.Move(partial, destination);
        }
        catch
        {
            File.Delete(partial);
            throw;
        }
    }

    public static FileStream OpenVerified(string path, UpdateAsset asset)
    {
        // Keep the verified file locked against writes and replacement until Windows loads it.
        var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (file.Length != asset.Size || !Matches(SHA256.HashData(file), asset))
                throw new InvalidDataException();
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    private static bool Matches(byte[] hash, UpdateAsset asset) =>
        Convert.ToHexString(hash).Equals(asset.Sha256, StringComparison.OrdinalIgnoreCase);
}
