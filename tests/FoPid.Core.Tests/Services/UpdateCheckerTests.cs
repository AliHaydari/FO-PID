using FoPid.App.Services;
using Xunit;

namespace FoPid.Core.Tests.Services;

public class UpdateCheckerTests
{
    [Theory]
    [InlineData("v1.0.1", "1.0.0", true)]
    [InlineData("v1.0.0", "1.0.0", false)]
    [InlineData("1.0.0", "1.0.0.0", false)]
    [InlineData("v1.0.0.1", "1.0.0", true)]
    [InlineData("v2.0.0-beta", "1.9.9", true)]
    [InlineData("garbage", "1.0.0", false)]
    [InlineData("v1.0.1", "—", false)]
    public void IsNewer(string latest, string current, bool expected) =>
        Assert.Equal(expected, UpdateChecker.IsNewer(latest, current));
}
