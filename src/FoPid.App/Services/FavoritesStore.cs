using System.Text.Json;
using FoPid.Core.Model;

namespace FoPid.App.Services;

public sealed class FavoritesStore : IFavoritesStore
{
    private readonly string _filePath;

    private static readonly FavoritePort[] SeedFavorites =
    [
        new() { Port = 8081, Protocol = PortProtocol.Tcp, Label = "Cosmos DB Emulator (default)" },
        new() { Port = 5432, Protocol = PortProtocol.Tcp, Label = "PostgreSQL" },
        new() { Port = 1433, Protocol = PortProtocol.Tcp, Label = "SQL Server" },
        new() { Port = 6379, Protocol = PortProtocol.Tcp, Label = "Redis" },
        new() { Port = 5000, Protocol = PortProtocol.Tcp, Label = "ASP.NET Core (http)" },
        new() { Port = 7001, Protocol = PortProtocol.Tcp, Label = "ASP.NET Core (https)" },
    ];

    public FavoritesStore()
        : this(AppDataPaths.FavoritesFilePath)
    {
    }

    public FavoritesStore(string filePath) => _filePath = filePath;

    public IReadOnlyList<FavoritePort> Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                var seeded = SeedFavorites.Select(Clone).ToList();
                Save(seeded);
                return seeded;
            }

            var json = File.ReadAllText(_filePath);
            var favorites = JsonSerializer.Deserialize(json, FoPidJsonContext.Default.ListFavoritePort);
            return favorites?.Count > 0
                ? favorites
                : SeedFavorites.Select(Clone).ToList();
        }
        catch
        {
            TryDeleteCorruptFile();
            var seeded = SeedFavorites.Select(Clone).ToList();
            Save(seeded);
            return seeded;
        }
    }

    public void Save(IReadOnlyList<FavoritePort> favorites)
    {
        try
        {
            var directory = Path.GetDirectoryName(_filePath)!;
            Directory.CreateDirectory(directory);

            var tempPath = _filePath + ".tmp";
            var json = JsonSerializer.Serialize(favorites.ToList(), FoPidJsonContext.Default.ListFavoritePort);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch
        {
            // Never crash the app because of favorites persistence.
        }
    }

    internal static IReadOnlyList<FavoritePort> DefaultSeed() =>
        SeedFavorites.Select(Clone).ToList();

    private static FavoritePort Clone(FavoritePort source) =>
        new() { Port = source.Port, Protocol = source.Protocol, Label = source.Label };

    private void TryDeleteCorruptFile()
    {
        try
        {
            if (File.Exists(_filePath))
                File.Delete(_filePath);
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
