using FoPid.App.Services;
using FoPid.Core.Model;
using Xunit;

namespace FoPid.Core.Tests.Services;

public sealed class SettingsFavoritesStoreTests : IDisposable
{
    private readonly string _directory;
    private readonly string _favoritesPath;

    public SettingsFavoritesStoreTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FoPid.Tests", Guid.NewGuid().ToString("N"));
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
    public void Removing_all_favorites_keeps_the_list_empty_on_restart()
    {
        var store = new FavoritesStore(_favoritesPath);
        Assert.NotEmpty(store.Load());
        store.Save([]);

        Assert.Empty(new FavoritesStore(_favoritesPath).Load());
    }

    [Fact]
    public void Corrupt_file_re_seeds_defaults()
    {
        File.WriteAllText(_favoritesPath, "[{");
        var store = new FavoritesStore(_favoritesPath);

        var favorites = store.Load();

        Assert.Equal(6, favorites.Count);
        Assert.Contains(favorites, f => f.Port == 8081);
    }

    [Theory]
    [InlineData("""[{"Port":7890,"Label":"Keep"}""")]
    [InlineData("null")]
    [InlineData("[null]")]
    public void Invalid_favorites_stay_intact_on_load_and_save(string original)
    {
        File.WriteAllText(_favoritesPath, original);
        var store = new FavoritesStore(_favoritesPath);
        var fallback = store.Load();

        Assert.Equal(original, File.ReadAllText(_favoritesPath));
        Assert.Throws<IOException>(() => store.Save(fallback));
        Assert.Equal(original, File.ReadAllText(_favoritesPath));
    }

    [Fact]
    public void Locked_favorites_stay_protected_until_a_successful_reload()
    {
        var store = new FavoritesStore(_favoritesPath);
        store.Save([new() { Port = 1234, Label = "Keep" }]);
        using (File.Open(_favoritesPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            store.Load();

        Assert.Throws<IOException>(() => store.Save([]));
        Assert.Equal("Keep", Assert.Single(store.Load()).Label);
        store.Save([]);
        Assert.Empty(store.Load());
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
