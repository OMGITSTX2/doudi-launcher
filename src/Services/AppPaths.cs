using System.IO;

namespace DoudiLauncher.Services;

/// <summary>
/// All paths the launcher uses. Nothing is downloaded and nothing is stored outside the game folder.
/// </summary>
public static class AppPaths
{
    /// <summary>The game working folder (the folder that holds VODKA, SHADDER, MiniXS and the ports).</summary>
    public static string GameRoot { get; } = FindRoot();

    /// <summary>Launcher state: port list and logs. It stays outside the exe folder, so it is not shared.</summary>
    public static string DataDir => Path.Combine(GameRoot, "Launcher", "data");

    /// <summary>The game list, with the ports of each game.</summary>
    public static string GamesPath => Path.Combine(DataDir, "games.json");

    /// <summary>Pictures per game: data\artwork\&lt;game id&gt;\*.jpg. They never ship with the app.</summary>
    public static string ArtDir => Path.Combine(DataDir, "artwork");

    public static string ArtDirFor(string gameId) => Path.Combine(ArtDir, gameId);

    public static string LogDir => Path.Combine(DataDir, "logs");

    public static void EnsureDirs()
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(LogDir);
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
