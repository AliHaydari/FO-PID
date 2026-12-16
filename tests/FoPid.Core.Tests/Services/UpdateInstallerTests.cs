using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using FoPid.App.Services;
using Xunit;

namespace FoPid.Core.Tests.Services;

public sealed class UpdateInstallerTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("FO-PID-update-");
    private string Setup => Path.Combine(_root.FullName, "setup.exe");
    private const string Url = "https://github.com/AliHaydari/FO-PID/releases/download/v2.0.0/FO-PID-Setup-2.0.0.exe";
    private static readonly byte[] Payload = "Test payload"u8.ToArray();
    private static string Digest => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Payload));

    internal static UpdateCheckResult Release(string? digest = null, string url = Url, long? size = null,
        string state = "uploaded", string tag = "v2.0.0", string current = "1.0.0")
    {
        var release = JsonSerializer.SerializeToElement(new
        {
            tag_name = tag,
            assets = new object[]
            {
                new { name = "other.exe" },
                new { name = "FO-PID-Setup-2.0.0.exe", state, size = size ?? Payload.Length,
                    digest = digest ?? Digest, browser_download_url = url }
            }
        });
        return UpdateChecker.ParseRelease(release, current);
    }

    [Fact]
    public void OnlyExactUploadedSetupFromANewerStableTagIsInstallable()
    {
        var asset = Assert.IsType<UpdateAsset>(Release().Installer);
        Assert.Equal(Url, asset.Uri.AbsoluteUri);
        Assert.Null(Release(url: Url.Replace("github.com", "github.com.example.com")).Installer);
        Assert.Null(Release(url: Url + "?next=other").Installer);
        Assert.Null(Release(state: "open").Installer);
        Assert.Null(Release(tag: "v2.0.0-rc").Installer);
        Assert.Null(Release(current: "2.0.0").Installer);
        Assert.Null(Release(digest: "").Installer);
        Assert.Null(Release(digest: "sha256:" + new string('x', 64)).Installer);
        Assert.Null(Release(size: 0).Installer);
        Assert.Null(Release(size: 268435457).Installer);
    }

    [Fact]
    public async Task VerifiedDownloadFollowsGitHubAssetRedirectAndReportsCompletion()
    {
        using var client = Client(Payload, "https://release-assets.githubusercontent.com/download");
        var progress = new ProgressRecorder();
        await UpdateDownload.SaveAsync(client, Release().Installer!, Setup, progress, TestContext.Current.CancellationToken);
        Assert.Equal(100, progress.Last);
        Assert.Equal(Payload, File.ReadAllBytes(Setup));
        Assert.False(File.Exists(Setup + ".part"));
    }

    [Theory]
    [InlineData("http://release-assets.githubusercontent.com/setup")]
    [InlineData("https://example.com/setup")]
    public async Task RefusesUntrustedRedirects(string target)
    {
        using var client = Client(Payload, target);
        await Assert.ThrowsAsync<HttpRequestException>(() => UpdateDownload.SaveAsync(
            client, Release().Installer!, Setup, new ProgressRecorder(), TestContext.Current.CancellationToken));
        Assert.Empty(_root.GetFiles());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ShortCorruptOrOversizedPayloadNeverBecomesAnInstaller(int difference)
    {
        using var client = Client(new byte[Payload.Length + difference]);
        await Assert.ThrowsAsync<InvalidDataException>(() => UpdateDownload.SaveAsync(
            client, Release().Installer!, Setup, new ProgressRecorder(), TestContext.Current.CancellationToken));
        Assert.Empty(_root.GetFiles());
    }

    [Fact]
    public void RecheckRejectsSwappedFilesAndHoldsTheVerifiedFileThroughLaunch()
    {
        var asset = Release().Installer!;
        File.WriteAllBytes(Setup, new byte[Payload.Length]);
        Assert.Throws<InvalidDataException>(() => UpdateDownload.OpenVerified(Setup, asset));

        File.WriteAllBytes(Setup, Payload);
        using var verified = UpdateDownload.OpenVerified(Setup, asset);
        Assert.Throws<IOException>(() => File.OpenWrite(Setup));
        Assert.Throws<IOException>(() => File.Delete(Setup));
    }

    [Fact]
    public async Task CancellationDiscardsPartialFile()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var client = Client(Payload);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => UpdateDownload.SaveAsync(
            client, Release().Installer!, Setup, new ProgressRecorder(cancel), cancel.Token));
        Assert.Empty(_root.GetFiles());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HandoffWaitsForThisProcessAndNeverRestartsWindows(bool restart)
    {
        var info = UpdateInstaller.StartInfo(Setup, restart);
        Assert.False(info.UseShellExecute);
        Assert.Equal(Setup, info.FileName);
        Assert.Contains("/FOPIDPID=" + Environment.ProcessId, info.ArgumentList);
        Assert.Contains("/NORESTART", info.ArgumentList);
        Assert.Contains("/VERYSILENT", info.ArgumentList);
        Assert.Contains("/NOCLOSEAPPLICATIONS", info.ArgumentList);
        Assert.Equal(restart, info.ArgumentList.Contains("/FOPIDRESTART=1"));
    }

    private static HttpClient Client(byte[] data, string? redirect = null) =>
        new(new Handler(data, redirect));

    private sealed class Handler(byte[] data, string? redirect) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri!.AbsoluteUri == Url && redirect != null)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found)
                {
                    Headers = { Location = new Uri(redirect) }
                });
            Assert.Equal(redirect ?? Url, request.RequestUri.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) });
        }
    }

    private sealed class ProgressRecorder(CancellationTokenSource? cancel = null) : IProgress<int>
    {
        public int Last { get; private set; }
        public void Report(int value)
        {
            Last = value;
            cancel?.Cancel();
        }
    }

    public void Dispose() => _root.Delete(true);
}
