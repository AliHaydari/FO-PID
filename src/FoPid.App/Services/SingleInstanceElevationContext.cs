using FoPid.Core.Platform;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace FoPid.App.Services;

/// <summary>
/// Ensures elevated relaunch can become the sole instance: releases the
/// single-instance key before spawning the elevated process, re-registers if
/// UAC is declined, and exits this process on success.
/// </summary>
public sealed class SingleInstanceElevationContext : IElevationContext
{
    private readonly IElevationContext _inner;

    public SingleInstanceElevationContext(IElevationContext inner) => _inner = inner;

    public bool IsElevated => _inner.IsElevated;

    public bool TryRelaunchElevated(string? argumentsToPreserve)
    {
        AppInstance.GetCurrent().UnregisterKey();

        var launched = _inner.TryRelaunchElevated(argumentsToPreserve);
        if (!launched)
        {
            AppInstance.FindOrRegisterForKey(Program.InstanceKey);
            return false;
        }

        Application.Current?.Exit();
        return true;
    }
}
