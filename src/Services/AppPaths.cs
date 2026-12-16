using System.IO;

namespace DoudiLauncher.Services;

/// <summary>
/// All paths the launcher uses. Nothing is uploaded and nothing is stored outside the game folder.
/// </summary>
public static class AppPaths
{
    /// <summary>The game working folder (the folder that holds the game and its ports).</summary>
    public static string GameRoot { get; } = FindRoot();

    /// <summary>Launcher state: game list, settings, logs and artwork.</summary>
    public static string DataDir => Path.Combine(GameRoot, "Launcher", "data");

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

    public static void EnsureDirs()
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(LogDir);
        Directory.CreateDirectory(ArtDir);
        Directory.CreateDirectory(ThemesDir);
        Directory.CreateDirectory(ScriptsDir);
    }

    private static string FindRoot()
    {
        var exeFolder = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));

        // Normal layout: <game folder>\Launcher\Doudi Launcher\DoudiLauncher.exe
        if (exeFolder.Parent is { Parent: not null } parent &&
            parent.Name.Equals("Launcher", StringComparison.OrdinalIgnoreCase))
        {
            return parent.Parent.FullName;
        }

        // The exe was put straight into the game folder.
        if (LooksLikeGameFolder(exeFolder.FullName)) return exeFolder.FullName;

        // Some other layout: look above the exe.
        var dir = exeFolder;
        for (var i = 0; i < 4 && dir?.Parent is not null; i++)
        {
            dir = dir.Parent;
            if (dir is not null && LooksLikeGameFolder(dir.FullName)) return dir.FullName;
        }

        // Last resort: the exe folder. Ports added from a zip land here.
        return exeFolder.FullName;
    }

    private static bool LooksLikeGameFolder(string path)
    {
        if (Directory.Exists(Path.Combine(path, "SourceFiles"))) return true;

        return Directory.Exists(Path.Combine(path, "VODKA")) ||
               Directory.Exists(Path.Combine(path, "SHADDER")) ||
               Directory.Exists(Path.Combine(path, "MiniXS"));
    }
}
