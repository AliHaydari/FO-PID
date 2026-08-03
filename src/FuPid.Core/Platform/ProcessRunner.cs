using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace FuPid.Core.Platform;

public sealed class ProcessRunner : IProcessRunner
{
    public Task<CommandResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan timeout,
        bool elevate,
        CancellationToken ct)
    {
        return elevate
            ? RunElevatedAsync(fileName, arguments, timeout, ct)
            : RunNormalAsync(fileName, arguments, timeout, ct);
    }

    private static async Task<CommandResult> RunNormalAsync(
        string fileName,
        string arguments,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        using var process = new Process { StartInfo = psi };
        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);

        var timedOut = await WaitForExitOrTimeout(process, timeout, ct);

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        return new CommandResult(
            timedOut ? -1 : process.ExitCode,
            stdout,
            stderr,
            timedOut);
    }

    private static async Task<CommandResult> RunElevatedAsync(
        string fileName,
        string arguments,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        try
        {
            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException($"Failed to start elevated process: {fileName}");

            var timedOut = await WaitForExitOrTimeout(process, timeout, ct);

            return new CommandResult(
                timedOut ? -1 : process.ExitCode,
                string.Empty,
                string.Empty,
                timedOut);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException("UAC prompt declined.", ex);
        }
    }

    private static async Task<bool> WaitForExitOrTimeout(
        Process process,
        TimeSpan timeout,
        CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
            return false;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return true;
        }
    }
}
