using FoPid.Core.Platform;
using Xunit;

namespace FoPid.Core.Tests.Platform;

public sealed class ElevationContextPlatformTests
{
    [Fact]
    public void IsElevated_returns_boolean()
    {
        var context = new ElevationContext();
        // Property must be readable without throwing; value depends on test runner elevation
        _ = context.IsElevated;
    }
}
