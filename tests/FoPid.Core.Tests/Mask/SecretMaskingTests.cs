using FoPid.Core.Providers;
using Xunit;

namespace FoPid.Core.Tests.Mask;

public sealed class SecretMaskingTests
{
    [Fact]
    public void MaskSecrets_connection_string_password_is_redacted()
    {
        const string input = "--conn \"Server=x;Password=hunter2;\"";

        var masked = ProcessInspector.MaskSecrets(input);

        Assert.NotNull(masked);
        Assert.Contains("***", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", masked, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("token=abc123", "token=***")]
    [InlineData("ApiKey=secretvalue", "ApiKey=***")]
    [InlineData("pwd=my-pass", "pwd=***")]
    public void MaskSecrets_various_secret_keys_are_redacted(string input, string expectedFragment)
    {
        var masked = ProcessInspector.MaskSecrets(input);

        Assert.NotNull(masked);
        Assert.Contains(expectedFragment, masked, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("abc123", masked ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("secretvalue", masked ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("my-pass", masked ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void MaskSecrets_null_and_empty_are_unchanged()
    {
        Assert.Null(ProcessInspector.MaskSecrets(null));
        Assert.Equal(string.Empty, ProcessInspector.MaskSecrets(string.Empty));
    }
}
