using System.Reflection;
using System.Reflection.Emit;
using FoPid.Core.Versioning;
using Xunit;

namespace FoPid.Core.Tests.Versioning;

public class AppVersionFormatterTests
{
    [Fact]
    public void FromAssembly_prefers_informational_version_without_metadata()
    {
        var asm = BuildAssembly(
            assemblyVersion: new Version(1, 2, 3, 4),
            informational: "1.2.3+abc123");

        Assert.Equal("1.2.3", AppVersionFormatter.FromAssembly(asm));
    }

    [Fact]
    public void FromAssembly_falls_back_to_three_part_version()
    {
        var asm = BuildAssembly(
            assemblyVersion: new Version(2, 0, 1, 9),
            informational: null);

        Assert.Equal("2.0.1", AppVersionFormatter.FromAssembly(asm));
    }

    [Fact]
    public void FromAssembly_returns_em_dash_when_version_missing()
    {
        var name = new AssemblyName("FoPid.VersionTest.Empty");
        var asm = AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
        Assert.Equal("—", AppVersionFormatter.FromAssembly(asm));
    }

    private static Assembly BuildAssembly(Version assemblyVersion, string? informational)
    {
        var name = new AssemblyName($"FoPid.VersionTest.{Guid.NewGuid():N}")
        {
            Version = assemblyVersion,
        };
        var asm = AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
        if (informational is not null)
        {
            var ctor = typeof(AssemblyInformationalVersionAttribute)
                .GetConstructor([typeof(string)])!;
            var cab = new CustomAttributeBuilder(ctor, [informational]);
            asm.SetCustomAttribute(cab);
        }

        return asm;
    }
}
