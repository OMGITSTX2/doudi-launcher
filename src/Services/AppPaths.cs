using System.IO;

namespace DoudiLauncher.Services;

/// <summary>
/// All paths the launcher uses. Nothing is uploaded. Data stays in a data folder
/// next to the exe, so the launcher can live in any folder.
/// </summary>
public static class AppPaths
{
    private static readonly string ExeDir =
        new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).FullName;

    private static readonly string? LegacyRoot = FindLegacyGameRoot();

    /// <summary>Base folder for the launcher. Old game-folder installs keep their root; new copies use the exe folder.</summary>
    public static string GameRoot { get; } = LegacyRoot ?? ExeDir;

    /// <summary>
    /// Launcher state: game list, settings, logs and artwork. New copies use a data folder
    /// next to the exe. Old installs that already have <c>Launcher\data</c> keep using it.
    /// </summary>
    public static string DataDir { get; } = ChooseDataDir();

    /// <summary>The game list, with the ports of each game.</summary>
    public static string GamesPath => Path.Combine(DataDir, "games.json");

    /// <summary>App settings.</summary>
    public static string SettingsPath => Path.Combine(DataDir, "settings.json");

    /// <summary>Emulator profiles.</summary>
    public static string EmulatorsPath => Path.Combine(DataDir, "emulators.json");

    /// <summary>Pictures per game: data\artwork\<game id>\*.jpg. They never ship with the app.</summary>
    public static string ArtDir => Path.Combine(DataDir, "artwork");

    public static string ArtDirFor(string gameId) => Path.Combine(ArtDir, gameId);

    /// <summary>User themes: data\themes\*.json. Each file maps colour keys to hex values.</summary>
    public static string ThemesDir => Path.Combine(DataDir, "themes");

    /// <summary>User scripts: data\scripts\. Scripts here can be picked as game actions or pre/post scripts.</summary>
    public static string ScriptsDir => Path.Combine(DataDir, "scripts");

    public static string LogDir => Path.Combine(DataDir, "logs");

    /// <summary>Default place for manual backups.</summary>
    public static string BackupsDir => Path.Combine(DataDir, "backups");

    /// <summary>Daily automatic backups. The newest five are kept.</summary>
    public static string AutoBackupsDir => Path.Combine(BackupsDir, "auto");

    /// <summary>Save game backups, one folder per game: data\saves\<game id>\save-*.zip.</summary>
    public static string SavesDir => Path.Combine(DataDir, "saves");

    public static string SaveBackupsDirFor(string gameId) => Path.Combine(SavesDir, gameId);

    /// <summary>Screenshots per game: data\screenshots\<game id>\shot-*.png.</summary>
    public static string ScreenshotsDir => Path.Combine(DataDir, "screenshots");

    public static string ScreenshotsDirFor(string gameId) => Path.Combine(ScreenshotsDir, gameId);

    public static void EnsureDirs()
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(LogDir);
        Directory.CreateDirectory(ArtDir);
        Directory.CreateDirectory(ThemesDir);
        Directory.CreateDirectory(ScriptsDir);
    }

    private static string ChooseDataDir()
    {
        if (LegacyRoot is not null)
        {
            var legacyData = Path.Combine(LegacyRoot, "Launcher", "data");
            if (Directory.Exists(legacyData)) return legacyData;
        }

        return Path.Combine(ExeDir, "data");
    }

    // Finds the old game-folder layout only so existing installs keep their data and ports.
    private static string? FindLegacyGameRoot()
    {
        var exeFolder = new DirectoryInfo(ExeDir);

        // Old layout: <game folder>\Launcher\Doudi Launcher\DoudiLauncher.exe
        if (exeFolder.Parent is { Parent: not null } launcher &&
            launcher.Name.Equals("Launcher", StringComparison.OrdinalIgnoreCase))
        {
            return launcher.Parent.FullName;
        }

        // The exe was put straight into the game folder.
        if (LooksLikeGameFolder(exeFolder.FullName)) return exeFolder.FullName;

        // Some other old layout: look above the exe for a game folder.
        var dir = exeFolder;
        for (var i = 0; i < 4 && dir?.Parent is not null; i++)
        {
            dir = dir.Parent;
            if (dir is not null && LooksLikeGameFolder(dir.FullName)) return dir.FullName;
        }

        return null;
    }

    private static bool LooksLikeGameFolder(string path)
    {
        if (Directory.Exists(Path.Combine(path, "SourceFiles"))) return true;

        return Directory.Exists(Path.Combine(path, "VODKA")) ||
               Directory.Exists(Path.Combine(path, "SHADDER")) ||
               Directory.Exists(Path.Combine(path, "MiniXS"));
    }
}
