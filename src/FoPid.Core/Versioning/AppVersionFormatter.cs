using System.Reflection;

namespace FoPid.Core.Versioning;

public static class AppVersionFormatter
{
    public static string FromAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+', StringComparison.Ordinal);
            if (plus >= 0)
                informational = informational[..plus];
            return informational.Trim();
        }

        var version = assembly.GetName().Version;
        if (version is null)
            return "—";
        // .NET 10 dynamic assemblies default to 0.0.0.0 when no version is set.
        if (version.Major == 0 && version.Minor == 0 && version.Build == 0)
            return "—";
        return version.ToString(3);
    }
}
