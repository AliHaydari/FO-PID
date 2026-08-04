using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace FoPid.Core.Platform;

public sealed class ElevationContext : IElevationContext
{
    public bool IsElevated =>
        new WindowsPrincipal(WindowsIdentity.GetCurrent())
            .IsInRole(WindowsBuiltInRole.Administrator);

    public bool TryRelaunchElevated(string? argumentsToPreserve)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Environment.ProcessPath!,
            UseShellExecute = true,
            Verb = "runas",
            Arguments = argumentsToPreserve ?? string.Empty,
        };

        try
        {
            Process.Start(psi);
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return false;
        }
    }
}
