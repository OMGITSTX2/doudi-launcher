using System.IO;
using System.Text.Json;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Both versions of a game that changed at the same moment on two PCs.</summary>
public sealed record SyncConflict(GameEntry Local, GameEntry Remote);

/// <summary>What a two-way sync changed.</summary>
public sealed record SyncMergeResult(
    List<GameEntry> Merged,
    List<string> Conflicts,
    int LocalNewer,
    int RemoteNewer,
    int AddedToLocal,
    int AddedToRemote)
{
    /// <summary>The local and remote copies of each unresolved conflict.</summary>
    public List<SyncConflict> ConflictItems { get; init; } = new();
}

/// <summary>The result of a two-way sync with the sync folder.</summary>
public sealed record SyncOutcome(string Summary, SyncMergeResult Games, int FilesCopied, bool ChangedLocal, bool Cancelled = false);

/// <summary>
/// Two-way sync of the library with a folder (for example a cloud drive folder).
/// Games are merged one by one: the newer edit wins and conflicts are reported, never lost.
/// </summary>
public static class SyncService
{
    private static readonly object Gate = new();
    private static bool _running;

    /// <summary>
    /// Optional UI hook. It shows both versions of each conflict and returns a choice per game id:
    /// true keeps the folder copy, false keeps this PC, and null cancels the sync.
    /// </summary>
    public static Func<IReadOnlyList<SyncConflict>, IReadOnlyDictionary<string, bool>?>? ConflictResolver { get; set; }

    private static readonly JsonSerializerOptions CompareOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    /// <summary>
    /// Merges two game lists by game id. The newer Modified time wins; equal times with different data are conflicts.
    /// When preferRemote has an entry for a conflict, that copy is used instead of reporting it.
    /// </summary>
    public static SyncMergeResult MergeGames(IEnumerable<GameEntry> local, IEnumerable<GameEntry> remote,
        IReadOnlyDictionary<string, bool>? preferRemote = null)
    {
        var localList = local.Where(g => g is not null).ToList();
        var remoteList = remote.Where(g => g is not null).ToList();
        var merged = new List<GameEntry>();
        var conflicts = new List<string>();
        var conflictItems = new List<SyncConflict>();
        var localNewer = 0;
        var remoteNewer = 0;
        var addedToLocal = 0;
        var addedToRemote = 0;

        var localById = new Dictionary<string, GameEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in localList)
        {
            var key = Key(game);
            if (key.Length == 0 || localById.ContainsKey(key)) continue;
            localById[key] = game;
        }

        var remoteById = new Dictionary<string, GameEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in remoteList)
        {
            var key = Key(game);
            if (key.Length == 0 || remoteById.ContainsKey(key)) continue;
            remoteById[key] = game;
        }

        foreach (var game in localList)
        {
            var key = Key(game);
            if (key.Length == 0 || !ReferenceEquals(localById[key], game)) continue;

            if (!remoteById.TryGetValue(key, out var other))
            {
                merged.Add(game);
                addedToRemote++;
                continue;
            }

            var localTime = game.Modified ?? DateTime.MinValue;
            var remoteTime = other.Modified ?? DateTime.MinValue;

            if (localTime > remoteTime)
            {
                merged.Add(game);
                localNewer++;
            }
            else if (remoteTime > localTime)
            {
                merged.Add(other);
                remoteNewer++;
            }
            else if (!SameJson(game, other))
            {
                if (preferRemote is not null && preferRemote.TryGetValue(key, out var takeRemote))
                {
                    merged.Add(takeRemote ? other : game);
                    if (takeRemote) remoteNewer++;
                }
                else
                {
                    conflicts.Add(DisplayName(game));
                    conflictItems.Add(new SyncConflict(game, other));
                    merged.Add(game);
                }
            }
            else
            {
                merged.Add(game);
            }
        }

        foreach (var other in remoteList)
        {
            var key = Key(other);
            if (key.Length == 0 || !ReferenceEquals(remoteById[key], other)) continue;
            if (localById.ContainsKey(key)) continue;
            merged.Add(other);
            addedToLocal++;
        }

        return new SyncMergeResult(merged, conflicts, localNewer, remoteNewer, addedToLocal, addedToRemote)
        {
            ConflictItems = conflictItems,
        };
    }

    /// <summary>Two-way sync with a folder: merge game lists, then copy newer artwork, themes, scripts, settings and emulators.</summary>
    public static SyncOutcome SyncWithFolder(string folder,
        Func<IReadOnlyList<SyncConflict>, IReadOnlyDictionary<string, bool>?>? conflictResolver = null)
    {
        if (string.IsNullOrWhiteSpace(folder)) throw new InvalidOperationException("Pick a sync folder first.");

        var target = Path.GetFullPath(folder);
        var data = Path.GetFullPath(AppPaths.DataDir);

        if (target.Equals(data, StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(data + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            data.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The sync folder must be a different folder than the data folder.");
        }

        lock (Gate)
        {
            if (_running) throw new InvalidOperationException("A sync is already running.");
            _running = true;
        }

        try
        {
            AppPaths.EnsureDirs();
            Directory.CreateDirectory(target);

            var remoteGamesPath = Path.Combine(target, "games.json");
            var localGames = Store.LoadGames() ?? new List<GameEntry>();
            var remoteGames = Store.LoadGamesFrom(remoteGamesPath) ?? new List<GameEntry>();

            var merge = MergeGames(localGames, remoteGames);

            if (merge.ConflictItems.Count > 0)
            {
                var resolver = conflictResolver ?? ConflictResolver;
                if (resolver is not null)
                {
                    var choices = resolver(merge.ConflictItems);
                    if (choices is null)
                        return new SyncOutcome("Sync cancelled. Nothing was changed.", merge, 0, false, Cancelled: true);
                    merge = MergeGames(localGames, remoteGames, choices);
                }
            }

            var changedLocal = merge.AddedToLocal > 0 || merge.RemoteNewer > 0;
            var changedRemote = merge.AddedToRemote > 0 || merge.LocalNewer > 0;

            if (changedLocal || (File.Exists(remoteGamesPath) && !File.Exists(AppPaths.GamesPath)))
                Store.WriteGamesTo(AppPaths.GamesPath, merge.Merged);

            if (changedRemote || !File.Exists(remoteGamesPath))
                Store.WriteGamesTo(remoteGamesPath, merge.Merged);

            var copied = 0;
            copied += CopyFolderBothWays(AppPaths.ArtDir, Path.Combine(target, "artwork"));
            copied += CopyFolderBothWays(AppPaths.ThemesDir, Path.Combine(target, "themes"));
            copied += CopyFolderBothWays(AppPaths.ScriptsDir, Path.Combine(target, "scripts"));
            copied += CopyFileBothWays(AppPaths.SettingsPath, Path.Combine(target, "settings.json"));
            copied += CopyFileBothWays(AppPaths.EmulatorsPath, Path.Combine(target, "emulators.json"));

            try
            {
                File.WriteAllText(Path.Combine(target, "last-sync.txt"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " Doudi Launcher " + BackupService.BuildVersion() + " (two-way)");
            }
            catch (Exception)
            {
                // The marker file is nice to have.
            }

            var parts = new List<string>
            {
                merge.AddedToLocal + " added here",
                merge.AddedToRemote + " added to the folder",
                merge.RemoteNewer + " updated here",
                merge.LocalNewer + " sent to the folder",
            };
            if (merge.Conflicts.Count > 0)
                parts.Add(merge.Conflicts.Count + " conflict(s) kept local: " + string.Join(", ", merge.Conflicts.Take(3)));
            if (copied > 0) parts.Add(copied + " file(s) copied");

            return new SyncOutcome("Sync done: " + string.Join(" · ", parts) + ".", merge, copied, changedLocal);
        }
        finally
        {
            _running = false;
        }
    }

    /// <summary>Used after a save when AutoSync is on. Never throws.</summary>
    public static void SyncAfterSave()
    {
        try
        {
            var settings = Store.LoadSettings();
            if (!settings.AutoSync || string.IsNullOrWhiteSpace(settings.SyncFolder)) return;
            SyncWithFolder(settings.SyncFolder);
        }
        catch (Exception ex)
        {
            App.Log(ex, "sync: two-way sync failed");
        }
    }

    private static string Key(GameEntry game) => (game.Id ?? "").Trim();

    private static string DisplayName(GameEntry game) =>
        string.IsNullOrWhiteSpace(game.Name) ? game.Id : game.Name;

    private static bool SameJson(GameEntry a, GameEntry b)
    {
        try
        {
            return JsonSerializer.Serialize(a, CompareOptions) == JsonSerializer.Serialize(b, CompareOptions);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static int CopyFileBothWays(string localPath, string remotePath)
    {
        var copied = 0;
        try
        {
            var hasLocal = File.Exists(localPath);
            var hasRemote = File.Exists(remotePath);
            if (!hasLocal && hasRemote)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(localPath)!);
                File.Copy(remotePath, localPath, overwrite: true);
                copied++;
            }
            else if (hasLocal && !hasRemote)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(remotePath)!);
                File.Copy(localPath, remotePath, overwrite: true);
                copied++;
            }
            else if (hasLocal && hasRemote)
            {
                var local = new FileInfo(localPath);
                var remote = new FileInfo(remotePath);
                if (local.Length == remote.Length && local.LastWriteTimeUtc == remote.LastWriteTimeUtc) return 0;

                if (local.LastWriteTimeUtc > remote.LastWriteTimeUtc) File.Copy(localPath, remotePath, overwrite: true);
                else File.Copy(remotePath, localPath, overwrite: true);
                copied++;
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "sync: file copy failed for " + Path.GetFileName(localPath));
        }

        return copied;
    }

    private static int CopyFolderBothWays(string localDir, string remoteDir)
    {
        var copied = 0;
        if (!Directory.Exists(localDir) && !Directory.Exists(remoteDir)) return 0;

        copied += CopyNewerOneWay(localDir, remoteDir);
        copied += CopyNewerOneWay(remoteDir, localDir);
        return copied;
    }

    private static int CopyNewerOneWay(string fromDir, string toDir)
    {
        if (!Directory.Exists(fromDir)) return 0;
        var copied = 0;

        try
        {
            foreach (var file in Directory.GetFiles(fromDir, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(fromDir, file);
                var destination = Path.Combine(toDir, relative);

                if (File.Exists(destination))
                {
                    var from = new FileInfo(file);
                    var to = new FileInfo(destination);
                    if (to.Length == from.Length && to.LastWriteTimeUtc >= from.LastWriteTimeUtc) continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination, overwrite: true);
                copied++;
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "sync: folder copy failed");
        }

        return copied;
    }
}
