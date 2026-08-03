using FuPid.App.Localization;
using Xunit;

namespace FuPid.Core.Tests.Localization;

public sealed class StringsTests
{
    [Fact]
    public void En_and_Fa_have_identical_key_sets()
    {
        var enKeys = Strings.En.Keys.ToHashSet();
        var faKeys = Strings.Fa.Keys.ToHashSet();

        Assert.Equal(enKeys, faKeys);
        Assert.True(enKeys.Count >= 120, $"Expected at least 120 keys, found {enKeys.Count}");
    }

    [Fact]
    public void No_todo_placeholders_in_either_table()
    {
        foreach (var pair in Strings.En)
            Assert.DoesNotContain("TODO", pair.Value, StringComparison.OrdinalIgnoreCase);

        foreach (var pair in Strings.Fa)
            Assert.DoesNotContain("TODO", pair.Value, StringComparison.OrdinalIgnoreCase);
    }
}
