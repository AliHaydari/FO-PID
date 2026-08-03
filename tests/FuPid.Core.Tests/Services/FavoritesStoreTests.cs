using FuPid.App.Services;
using FuPid.Core.Model;
using Xunit;

namespace FuPid.Core.Tests.Services;

public sealed class SettingsFavoritesStoreTests : IDisposable
{
    private readonly string _directory;
    private readonly string _favoritesPath;

    public SettingsFavoritesStoreTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FuPid.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _favoritesPath = Path.Combine(_directory, "favorites.json");
    }

    [Fact]
    public void First_run_seeds_cosmos_and_other_defaults()
    {
        var store = new FavoritesStore(_favoritesPath);
        var favorites = store.Load();

        Assert.Contains(favorites, f => f.Port == 8081 && f.Label.Contains("Cosmos", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(favorites, f => f.Port == 5432 && f.Protocol == PortProtocol.Tcp);
        Assert.Contains(favorites, f => f.Port == 1433);
        Assert.Contains(favorites, f => f.Port == 6379);
        Assert.Contains(favorites, f => f.Port == 5000);
        Assert.Contains(favorites, f => f.Port == 7001);
        Assert.Equal(6, favorites.Count);
    }

    [Fact]
    public void Corrupt_file_re_seeds_defaults()
    {
        File.WriteAllText(_favoritesPath, "[]");
        var store = new FavoritesStore(_favoritesPath);

        var favorites = store.Load();

        Assert.Equal(6, favorites.Count);
        Assert.Contains(favorites, f => f.Port == 8081);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
