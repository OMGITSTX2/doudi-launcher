using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using DoudiLauncher.Models;
using Microsoft.Win32;

namespace DoudiLauncher.Services;

/// <summary>A folder that may hold the saves of a game, with a match score.</summary>
public sealed record SaveLocation(string Folder, int Score, string Kind);

/// <summary>One saved save-game backup.</summary>
public sealed record SaveBackupInfo(string Path, DateTime When, long Bytes);

/// <summary>
/// Finds, backs up and restores the save files of a game.
/// Detection looks in the usual Windows folders, Steam userdata and inside the game folder.
/// A folder that the user picks by hand always wins.
/// </summary>
public static class SaveGameService
{
    /// <summary>A folder name match must reach this score before the launcher uses it without asking.</summary>
    public const int AutoScore = 50;

    private static readonly string[] Noise =
    {
        "the", "a", "an", "of", "and", "game", "edition", "remastered", "definitive", "hd",
        "goty", "complete", "deluxe", "windows", "win64", "x64", "x86", "pc",
    };

    private static readonly string[] SaveSubfolders = { "Saved", "Save", "Saves", "SaveGames", "SaveData", "savegames", "save-data" };

    /// <summary>The folder used for the saves: the picked folder when it exists, else the best auto-detected one.</summary>
    public static string Resolve(GameEntry game)
    {
        if (!string.IsNullOrWhiteSpace(game.SaveFolder) && Directory.Exists(game.SaveFolder))
            return game.SaveFolder;

        return Detect(game);
    }

    /// <summary>The best auto-detected save folder, or empty when nothing looks like a match.</summary>
    public static string Detect(GameEntry game, string? userProfile = null)
    {
        var best = DetectCandidates(game, userProfile).FirstOrDefault();
        return best is not null && best.Score >= AutoScore ? best.Folder : "";
    }

    /// <summary>All likely save folders, best match first. Kept pure for the console test.</summary>
    public static List<SaveLocation> DetectCandidates(GameEntry game, string? userProfile = null, string? steamRoot = null)
    {
        var found = new List<SaveLocation>();
        var profile = string.IsNullOrWhiteSpace(userProfile)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : userProfile;

        if (string.IsNullOrWhiteSpace(profile)) return found;

        var wanted = Normalize(game.Name);
        var folderLeaf = SafeLeaf(game.Folder);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string path, string kind, int? forcedScore = null)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;

            string full;
            try { full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
            catch (Exception) { return; }

            if (full.Length == 0 || !seen.Add(full)) return;
            if (!string.IsNullOrWhiteSpace(game.Folder) && full.Equals(DisplayText.NormalizeFolder(game.Folder), StringComparison.OrdinalIgnoreCase)) return;
            if (!HasFiles(full)) return;

            var score = forcedScore ?? ScoreName(SafeLeaf(full), wanted, folderLeaf);
            if (score <= 0) return;
            found.Add(new SaveLocation(full, score, kind));
        }

        // Games that keep their saves next to the exe.
        if (Directory.Exists(game.Folder))
        {
            foreach (var sub in SaveSubfolders)
                Add(Path.Combine(game.Folder, sub), "game folder", 95);
        }

        // Windows folders used by most games.
        var savedGames = Path.Combine(profile, "Saved Games");
        foreach (var folder in Subfolders(savedGames)) Add(folder, "Saved Games");

        var myGames = Path.Combine(profile, "Documents", "My Games");
        foreach (var folder in Subfolders(myGames)) Add(folder, "Documents\\My Games");

        var documents = Path.Combine(profile, "Documents");
        foreach (var folder in Subfolders(documents)) Add(folder, "Documents");

        var roaming = Path.Combine(profile, "AppData", "Roaming");
        foreach (var folder in Subfolders(roaming)) Add(folder, "AppData\\Roaming");

        // Unity games use AppData\LocalLow\<company>\<game>.
        var localLow = Path.Combine(profile, "AppData", "LocalLow");
        foreach (var company in Subfolders(localLow))
            foreach (var folder in Subfolders(company))
                Add(folder, "AppData\\LocalLow");

        var local = Path.Combine(profile, "AppData", "Local");
        foreach (var folder in Subfolders(local)) Add(folder, "AppData\\Local");

        // Steam Cloud keeps copies in userdata\<account>\<appid>\remote.
        if (game.Source.Equals("Steam", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(game.StoreId) && game.StoreId.All(char.IsDigit))
        {
            var root = string.IsNullOrWhiteSpace(steamRoot) ? FindSteamRoot() : steamRoot;
            if (!string.IsNullOrWhiteSpace(root))
            {
                var userdata = Path.Combine(root, "userdata");
                foreach (var account in Subfolders(userdata))
                {
                    var remote = Path.Combine(account, game.StoreId, "remote");
                    if (Directory.Exists(remote) && HasFiles(remote) &&
                        seen.Add(Path.GetFullPath(remote).TrimEnd(Path.DirectorySeparatorChar)))
                    {
                        found.Add(new SaveLocation(Path.GetFullPath(remote).TrimEnd(Path.DirectorySeparatorChar), 130, "Steam Cloud"));
                    }
                }
            }
        }

        return found
            .OrderByDescending(location => location.Score)
            .ThenBy(location => KindRank(location.Kind))
            .ThenByDescending(location => LastWrite(location.Folder))
            .ToList();
    }

    private static int KindRank(string kind) => kind switch
    {
        "Saved Games" => 0,
        "Steam Cloud" => 0,
        "game folder" => 0,
        "Documents\\My Games" => 1,
        "Documents" => 2,
        "AppData\\Roaming" => 3,
        "AppData\\LocalLow" => 4,
        _ => 5,
    };

    /// <summary>Makes a zip of the save folder in data\saves\&lt;game id&gt;\. Keeps the newest backups.</summary>
    public static SaveBackupInfo? Backup(GameEntry game, int keep = 5)
    {
        var folder = Resolve(game);
        if (folder.Length == 0 || !Directory.Exists(folder) || !HasFiles(folder)) return null;

        try
        {
            var targetDir = AppPaths.SaveBackupsDirFor(game.Id);
            Directory.CreateDirectory(targetDir);
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            var zipPath = Path.Combine(targetDir, "save-" + stamp + ".zip");
            var counter = 2;
            while (File.Exists(zipPath))
                zipPath = Path.Combine(targetDir, "save-" + stamp + "-" + counter++ + ".zip");
            var temp = zipPath + ".tmp";
            if (File.Exists(temp)) File.Delete(temp);

            using (var archive = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
                    archive.CreateEntryFromFile(file, relative, CompressionLevel.Optimal);
                }

                var info = archive.CreateEntry("save-info.txt");
                using var writer = new StreamWriter(info.Open());
                writer.WriteLine("Doudi Launcher save backup");
                writer.WriteLine("Game: " + game.Name);
                writer.WriteLine("Source: " + folder);
                writer.WriteLine("Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            }

            File.Move(temp, zipPath, overwrite: true);

            foreach (var old in Directory.GetFiles(targetDir, "save-*.zip")
                         .Select(p => new FileInfo(p))
                         .OrderByDescending(f => f.LastWriteTimeUtc)
                         .Skip(Math.Max(1, keep)))
            {
                try { old.Delete(); } catch (Exception) { }
            }

            var saved = new FileInfo(zipPath);
            return new SaveBackupInfo(zipPath, saved.LastWriteTime, saved.Length);
        }
        catch (Exception ex)
        {
            App.Log(ex, "saves: backup failed for " + game.Name);
            return null;
        }
    }

    /// <summary>Backs up the saves when the setting is on. Used after a game closes.</summary>
    public static SaveBackupInfo? BackupIfEnabled(GameEntry game)
    {
        try
        {
            if (!Store.LoadSettings().BackupSavesOnExit) return null;
            return Backup(game);
        }
        catch (Exception ex)
        {
            App.Log(ex, "saves: auto backup failed");
            return null;
        }
    }

    /// <summary>Saved backups of a game, newest first.</summary>
    public static List<SaveBackupInfo> ListBackups(string gameId)
    {
        var dir = AppPaths.SaveBackupsDirFor(gameId);
        if (!Directory.Exists(dir)) return new List<SaveBackupInfo>();

        try
        {
            return Directory.GetFiles(dir, "save-*.zip")
                .Select(p => new FileInfo(p))
                .OrderByDescending(f => f.LastWriteTime)
                .Select(f => new SaveBackupInfo(f.FullName, f.LastWriteTime, f.Length))
                .ToList();
        }
        catch (Exception)
        {
            return new List<SaveBackupInfo>();
        }
    }

    /// <summary>Puts a saved zip back into the save folder. Returns a short result line.</summary>
    public static string Restore(GameEntry game, string zipPath)
    {
        if (!File.Exists(zipPath)) throw new FileNotFoundException("The save backup file is missing.", zipPath);

        var folder = Resolve(game);
        if (folder.Length == 0)
            throw new InvalidOperationException("No save folder was found for this game. Pick one with Choose save folder first.");

        // Keep a copy of the current saves before they are replaced.
        try
        {
            if (Directory.Exists(folder) && HasFiles(folder)) Backup(game);
        }
        catch (Exception)
        {
            // A safety copy is nice to have.
        }

        Directory.CreateDirectory(folder);
        var root = Path.GetFullPath(folder);
        var count = 0;

        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
            if (entry.Name.Equals("save-info.txt", StringComparison.OrdinalIgnoreCase)) continue;

            var target = Path.GetFullPath(Path.Combine(root, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
            count++;
        }

        return "Restored " + count + " save file(s) to " + folder + ".";
    }

    // ---------------------------------------------------------------- helpers

    private static IEnumerable<string> Subfolders(string root)
    {
        if (!Directory.Exists(root)) yield break;

        string[] folders;
        try { folders = Directory.GetDirectories(root); }
        catch (Exception) { yield break; }

        foreach (var folder in folders) yield return folder;
    }

    private static bool HasFiles(string folder)
    {
        try
        {
            using var walk = Directory.EnumerateFiles(folder, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                MaxRecursionDepth = 3,
                IgnoreInaccessible = true,
            }).GetEnumerator();
            return walk.MoveNext();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static DateTime LastWrite(string folder)
    {
        try { return Directory.GetLastWriteTimeUtc(folder); }
        catch (Exception) { return DateTime.MinValue; }
    }

    private static string SafeLeaf(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try { return Path.GetFileName(path.TrimEnd('\\', '/')); }
        catch (Exception) { return ""; }
    }

    /// <summary>A name with only letters and digits, lower case. Used to compare game and folder names.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        return Regex.Replace(text, "[^A-Za-z0-9]", "").ToLowerInvariant();
    }

    private static string[] Words(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
        var spaced = Regex.Replace(text, "(?<=[a-z0-9])(?=[A-Z])", " ");
        return Regex.Split(spaced, "[^A-Za-z0-9]+")
            .Select(w => w.ToLowerInvariant())
            .Where(w => w.Length > 0 && !Noise.Contains(w))
            .ToArray();
    }

    /// <summary>How well a folder name matches the game. 0 means no match.</summary>
    public static int ScoreName(string folderName, string wanted, string folderLeaf = "")
    {
        var name = Normalize(folderName);
        if (name.Length == 0) return 0;

        if (wanted.Length > 0)
        {
            if (name == wanted) return 120;
            if (name.Length >= 4 && wanted.Length >= 4 &&
                (name.Contains(wanted) || wanted.Contains(name))) return 85;

            var a = Words(folderName);
            var b = Words(wanted);
            if (a.Length > 0 && b.Length > 0)
            {
                var shared = a.Intersect(b).Count();
                var ratio = shared / (double)Math.Max(a.Length, b.Length);
                if (ratio >= 0.6 && shared > 0) return 50 + (int)(ratio * 30);
            }
        }

        var leaf = Normalize(folderLeaf);
        if (leaf.Length >= 4 && wanted.Length == 0 && name == leaf) return 80;

        return 0;
    }

    private static string FindSteamRoot()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var path = key?.GetValue("SteamPath") as string;
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path)) return path;
        }
        catch (Exception)
        {
            // Steam is optional.
        }

        return "";
    }
}
