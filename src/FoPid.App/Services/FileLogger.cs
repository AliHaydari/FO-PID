namespace FoPid.App.Services;

public static class FileLogger
{
    private static readonly object Sync = new();
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public static string LogsDirectory => Path.Combine(AppDataPaths.RootDirectory, "logs");

    public static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(LogsDirectory);
            var path = Path.Combine(LogsDirectory, $"fopid-{DateTime.Now:yyyyMMdd}.log");
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}";
            lock (Sync)
            {
                File.AppendAllText(path, line);
            }

            PruneOldLogs();
        }
        catch
        {
            // Best-effort logging must never throw.
        }
    }

    public static void LogException(string context, Exception exception) =>
        Log($"{context}: {exception}");

    private static void PruneOldLogs()
    {
        try
        {
            if (!Directory.Exists(LogsDirectory))
                return;

            var cutoff = DateTime.Now - Retention;
            foreach (var file in Directory.EnumerateFiles(LogsDirectory, "fopid-*.log"))
            {
                var info = new FileInfo(file);
                if (info.LastWriteTime < cutoff)
                    info.Delete();
            }
        }
        catch
        {
            // Best-effort retention.
        }
    }
}
