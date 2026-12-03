namespace SlimsteMensTimerServer.Services;

/// <summary>
/// Writable per-machine data folder (used.json today, user question lists later). Lives outside
/// the install folder: GameSettings:DataPath, else %ProgramData%\SlimsteMensTimer on Windows
/// (the service runs as LocalSystem) and ~/Library/Application Support/SlimsteMensTimer on macOS, ~/.local/share/SlimsteMensTimer on Linux.
/// </summary>
public static class DataDirectory
{
    public const string FolderName = "SlimsteMensTimer";

    public static string Resolve(IConfiguration config)
    {
        var configured = config["GameSettings:DataPath"];
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(configured, AppContext.BaseDirectory);

        var root = Environment.GetFolderPath(OperatingSystem.IsWindows()
            ? Environment.SpecialFolder.CommonApplicationData
            : Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, FolderName);
    }
}
