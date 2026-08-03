namespace FuPid.App.Services;

public static class AppDataPaths
{
    public static string RootDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FU-PID");

    public static string SettingsFilePath => Path.Combine(RootDirectory, "settings.json");

    public static string FavoritesFilePath => Path.Combine(RootDirectory, "favorites.json");

    public static string LogsDirectory => Path.Combine(RootDirectory, "logs");

    public static void EnsureRootDirectory()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
