using FoPid.Core.Model;

namespace FoPid.App.Services;

public sealed class FavoritesStore : IFavoritesStore
{
    private readonly PortListFile<FavoritePort> _file;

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

    public FavoritesStore(string filePath) => _file = new(filePath, FoPidJsonContext.Default.ListFavoritePort);

    public bool LoadFailed => _file.LoadFailed;

    // Keep defaults in memory until the user actually changes them.
    public IReadOnlyList<FavoritePort> Load() => _file.Load() ?? DefaultSeed();

    public void Save(IReadOnlyList<FavoritePort> favorites) => _file.Save(favorites.ToList());

    internal static IReadOnlyList<FavoritePort> DefaultSeed() =>
        SeedFavorites.Select(Clone).ToList();

    private static FavoritePort Clone(FavoritePort source) =>
        new() { Port = source.Port, Protocol = source.Protocol, Label = source.Label };
}
