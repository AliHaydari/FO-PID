namespace FuPid.Core.Platform;

public interface IElevationContext
{
    bool IsElevated { get; }
    bool TryRelaunchElevated(string? argumentsToPreserve);
}
