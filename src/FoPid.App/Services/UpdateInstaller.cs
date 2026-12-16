using System.Diagnostics;
using System.Net.Http;
using FoPid.Core.Platform;
using Microsoft.Win32;

namespace FoPid.App.Services;

public interface IUpdateInstaller
{
    bool CanInstall { get; }
    Task DownloadAsync(UpdateAsset asset, IProgress<int> progress, CancellationToken token);
    void Start(UpdateAsset asset, bool restart);
    void Discard();
}

public sealed class UpdateInstaller : IUpdateInstaller
{
    private const string UninstallKey =
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\{A8F3C2E1-7B4D-4F9A-9C21-6E8B0D4A1F02}_is1";
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false });
    private static readonly string Folder = Path.Combine(AppDataPaths.RootDirectory, "updates");
    private static readonly string Setup = Path.Combine(Folder, "FO-PID-Setup.exe");
    private readonly IElevationContext _elevation;

    public UpdateInstaller(IElevationContext elevation)
    {
        _elevation = elevation;
        CanInstall = IsInstalled();
        if (CanInstall) Discard();
    }

    public bool CanInstall { get; }

    private bool IsInstalled()
    {
        try
        {
            return !_elevation.IsElevated &&
                Registry.GetValue(UninstallKey, "InstallLocation", null) is string directory &&
                Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory).Equals(
                    Path.TrimEndingDirectorySeparator(directory), StringComparison.OrdinalIgnoreCase) &&
                File.Exists(Path.Combine(directory, "unins000.dat"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    public Task DownloadAsync(UpdateAsset asset, IProgress<int> progress, CancellationToken token)
    {
        if (!CanInstall) throw new InvalidOperationException();
        Directory.CreateDirectory(Folder);
        Discard();
        return UpdateDownload.SaveAsync(Http, asset, Setup, progress, token);
    }

    public void Start(UpdateAsset asset, bool restart)
    {
        if (!IsInstalled()) throw new InvalidOperationException();
        using var file = UpdateDownload.OpenVerified(Setup, asset);
        using var process = Process.Start(StartInfo(Setup, restart)) ?? throw new InvalidOperationException();
    }

    public static ProcessStartInfo StartInfo(string setup, bool restart)
    {
        var info = new ProcessStartInfo(setup)
        {
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory,
            ArgumentList =
            {
                "/SP-", "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART",
                "/NOCLOSEAPPLICATIONS", "/NORESTARTAPPLICATIONS",
                "/DIR=" + Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                $"/FOPIDPID={Environment.ProcessId}",
            }
        };
        if (restart) info.ArgumentList.Add("/FOPIDRESTART=1");
        return info;
    }

    public void Discard()
    {
        foreach (var path in new[] { Setup, Setup + ".part" })
        {
            try { File.Delete(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
