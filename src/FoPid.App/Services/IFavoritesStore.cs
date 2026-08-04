namespace FoPid.App.Services;

public interface IFavoritesStore
{
    IReadOnlyList<FavoritePort> Load();

    void Save(IReadOnlyList<FavoritePort> favorites);
}
