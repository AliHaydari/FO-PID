using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using FoPid.App.Localization;
using FoPid.App.ViewModels;
using FoPid.Core.Tests.ViewModels;
using FoPid.Core.Versioning;
using Xunit;

namespace FoPid.Core.Tests.Versioning;

public class AppVersionFormatterTests
{
    [Fact]
    public void About_displays_the_WinUI_package_version_in_the_build()
    {
        var settings = new InMemorySettingsStore();
        var vm = new SettingsViewModel(new Localizer(settings), settings, null!, null!, null!);
        var path = Path.ChangeExtension(typeof(AppVersionFormatterTests).Assembly.Location, ".deps.json");
        using var manifest = JsonDocument.Parse(File.ReadAllText(path));
        var libraries = manifest.RootElement.GetProperty("libraries");
        Assert.True(libraries.TryGetProperty($"Microsoft.WindowsAppSDK.WinUI/{vm.WindowsSdkVersion}", out _));
    }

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
