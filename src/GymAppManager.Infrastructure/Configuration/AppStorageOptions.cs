namespace GymAppManager.Infrastructure.Configuration;

public sealed class AppStorageOptions
{
    public string DataDirectory { get; set; } = "data";
    public string DatabaseFileName { get; set; } = "gymappmanager.db";
    public int SessionTimeoutMinutes { get; set; } = 120;

    public string GetDatabasePath()
    {
        var dataDir = Path.IsPathRooted(DataDirectory)
            ? DataDirectory
            : Path.Combine(AppContext.BaseDirectory, DataDirectory);
        return Path.Combine(dataDir, DatabaseFileName);
    }
}
