using System.Security.Cryptography;
using Xunit;

namespace FoPid.Core.Tests.Localization;

public sealed class BundledFontTests
{
    [Fact]
    public void AppShipsOfficialVariablePersianFontAndLicense()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");
        var font = File.ReadAllBytes(Path.Combine(folder, "Vazirmatn-NL.ttf"));

        // The v33.003 Non-Latin variable face keeps ASCII digits and letters in the fallback font.
        Assert.Equal("25CC2C8D660D7C21B3D7FD5EEF76F875668154B3CDBE2B83106B3E7430E311F5",
            Convert.ToHexString(SHA256.HashData(font)));
        var license = File.ReadAllText(Path.Combine(folder, "OFL.txt"));
        Assert.Contains("The Vazirmatn Project Authors", license);
        Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", license);
    }
}
