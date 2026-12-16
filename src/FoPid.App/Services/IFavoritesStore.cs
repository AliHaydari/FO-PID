namespace FoPid.App.Services;

public interface IFavoritesStore
{
    bool LoadFailed { get; }

    IReadOnlyList<FavoritePort> Load();

    void Save(IReadOnlyList<FavoritePort> favorites);
}
