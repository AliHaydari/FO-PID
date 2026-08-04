namespace FoPid.App.Services;

public interface ISettingsStore
{
    AppSettings Load();

    void Save(AppSettings settings);
}
