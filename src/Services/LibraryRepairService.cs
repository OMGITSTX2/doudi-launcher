using System.IO;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>A found game folder that can repair a missing game.</summary>
public sealed record MoveProposal(GameEntry Game, string NewFolder, string NewExe, string MatchedBy);

/// <summary>
/// Finds a moved game folder under a root folder and repairs the game paths and its ports.
/// Used after games are copied to another drive or a USB disk.
/// </summary>
public static class LibraryRepairService
{
    private static readonly HashSet<string> SkipFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows", "Program Files", "Program Files (x86)", "ProgramData", "Users", "AppData",
        "$Recycle.Bin", "System Volume Information", "Recovery", "PerfLogs", "data", "artwork",
        "node_modules", ".git", "bin", "obj",
    };

    /// <summary>Games that have a missing folder or a missing exe.</summary>
    public static List<GameEntry> NeedingRepair(IEnumerable<GameEntry> games) =>
        games.Where(g => g is not null && g.NeedsAttention && !string.IsNullOrWhiteSpace(g.Folder)).ToList();

    /// <summary>
    /// Looks for folders under the root that match games with missing files.
    /// The folder name must equal the old folder name or the game name, or contain the game name.
    /// </summary>
    public static List<MoveProposal> FindMatches(IEnumerable<GameEntry> games, string searchRoot, int maxDepth = 3)
    {
        var proposals = new List<MoveProposal>();
        var wanted = NeedingRepair(games);
        if (wanted.Count == 0 || string.IsNullOrWhiteSpace(searchRoot) || !Directory.Exists(searchRoot)) return proposals;

        var candidates = CollectFolders(searchRoot, maxDepth);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games)
            if (game is not null && !string.IsNullOrWhiteSpace(game.Folder) && Directory.Exists(game.Folder))
                taken.Add(DisplayText.NormalizeFolder(game.Folder));

        foreach (var game in wanted)
        {
            var oldFolder = DisplayText.NormalizeFolder(game.Folder);
            var oldLeaf = SafeLeaf(game.Folder);
            var wantedName = SaveGameService.Normalize(game.Name);
            var wantedLeaf = SaveGameService.Normalize(oldLeaf);
            var exeName = game.HasExe ? SafeLeaf(game.Exe) : "";

            string? bestFolder = null;
            var bestScore = 0;
            var matchedBy = "";

            foreach (var folder in candidates)
            {
                var canonical = DisplayText.NormalizeFolder(folder);
                if (taken.Contains(canonical)) continue;
                if (canonical.Equals(oldFolder, StringComparison.OrdinalIgnoreCase)) continue;

                var leaf = SaveGameService.Normalize(SafeLeaf(folder));
                var score = 0;
                var how = "";

                if (wantedLeaf.Length > 0 && leaf == wantedLeaf) { score = 100; how = "same folder name"; }
                else if (wantedName.Length > 0 && leaf == wantedName) { score = 95; how = "same game name"; }
                else if (wantedName.Length >= 4 && leaf.Length >= 4 && (leaf.Contains(wantedName) || wantedName.Contains(leaf))) { score = 70; how = "similar name"; }
                else if (wantedLeaf.Length >= 4 && leaf.Length >= 4 && (leaf.Contains(wantedLeaf) || wantedLeaf.Contains(leaf))) { score = 65; how = "similar folder name"; }
                else if (wantedName.Length >= 4 && folder.Contains(game.Name, StringComparison.OrdinalIgnoreCase)) { score = 60; how = "name inside folder path"; }

                if (score == 0) continue;

                // A game with an exe must find an exe in the new folder; a game without one only needs the folder.
                if (game.HasExe)
                {
                    var foundExe = FindExeIn(folder, oldFolder, game, exeName);
                    if (foundExe.Length == 0)
                    {
                        var guess = GameScanner.GuessExe(folder, game.Name);
                        if (guess is null) continue;
                        score -= 5;
                    }
                    else if (exeName.Length > 0 && SafeLeaf(foundExe).Equals(exeName, StringComparison.OrdinalIgnoreCase))
                    {
                        score += 15;
                        how += ", same exe";
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestFolder = folder;
                    matchedBy = how;
                }
            }

            if (bestFolder is null) continue;

            var newExe = game.HasExe ? FindExeIn(bestFolder, oldFolder, game, exeName) : "";
            if (game.HasExe && newExe.Length == 0) newExe = GameScanner.GuessExe(bestFolder, game.Name) ?? "";
            proposals.Add(new MoveProposal(game, bestFolder, newExe, matchedBy));
            taken.Add(DisplayText.NormalizeFolder(bestFolder));
        }

        return proposals;
    }

    /// <summary>Applies a move: the game folder, exe, working folder, save folder inside the old game folder and ports follow.</summary>
    public static void Apply(GameEntry game, MoveProposal proposal)
    {
        var oldFolder = DisplayText.NormalizeFolder(game.Folder);
        var newFolder = DisplayText.NormalizeFolder(proposal.NewFolder);

        if (oldFolder.Length > 0 && !oldFolder.Equals(newFolder, StringComparison.OrdinalIgnoreCase))
        {
            game.Folder = newFolder;
            if (!string.IsNullOrWhiteSpace(game.Exe) && File.Exists(proposal.NewExe)) game.Exe = proposal.NewExe;
            if (!string.IsNullOrWhiteSpace(game.WorkingDirectory))
                game.WorkingDirectory = Remap(game.WorkingDirectory, oldFolder, newFolder);
            if (!string.IsNullOrWhiteSpace(game.SaveFolder))
                game.SaveFolder = Remap(game.SaveFolder, oldFolder, newFolder);
            if (!string.IsNullOrWhiteSpace(game.InstallerPath))
                game.InstallerPath = Remap(game.InstallerPath, oldFolder, newFolder);
            if (!string.IsNullOrWhiteSpace(game.UninstallerPath))
                game.UninstallerPath = Remap(game.UninstallerPath, oldFolder, newFolder);

            foreach (var port in game.Ports)
            {
                if (string.IsNullOrWhiteSpace(port.Folder)) continue;
                var portFolder = Remap(port.Folder, oldFolder, newFolder);
                if (Directory.Exists(portFolder)) port.Folder = portFolder;
            }
        }

        game.Modified = DateTime.Now;
        game.NotifyLibraryChanged();
    }

    private static string Remap(string path, string oldRoot, string newRoot)
    {
        var full = DisplayText.NormalizeFolder(path);
        if (full.Equals(oldRoot, StringComparison.OrdinalIgnoreCase)) return newRoot;
        if (oldRoot.Length == 0 || !full.StartsWith(oldRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return path;
        return Path.Combine(newRoot, full[(oldRoot.Length + 1)..]);
    }

    private static string FindExeIn(string folder, string oldFolder, GameEntry game, string exeName)
    {
        if (exeName.Length > 0 && game.HasExe)
        {
            // The exe may keep the same relative path inside the moved folder.
            var oldExe = DisplayText.NormalizeFolder(game.Exe);
            if (oldFolder.Length > 0 && oldExe.StartsWith(oldFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                var relative = oldExe[(oldFolder.Length + 1)..];
                var candidate = Path.Combine(folder, relative);
                if (File.Exists(candidate)) return candidate;
            }

            try
            {
                var same = Directory.EnumerateFiles(folder, exeName, new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    MaxRecursionDepth = 3,
                    IgnoreInaccessible = true,
                }).FirstOrDefault();
                if (same is not null) return same;
            }
            catch (Exception)
            {
                // Fall through to the name guess.
            }
        }

        return "";
    }

    private static List<string> CollectFolders(string root, int maxDepth)
    {
        var list = new List<string>();
        var queue = new Queue<(string Path, int Depth)>();
        queue.Enqueue((Path.GetFullPath(root), 0));
        var visited = 0;

        while (queue.Count > 0 && visited < 20000)
        {
            var (dir, depth) = queue.Dequeue();
            visited++;

            string[] children;
            try { children = Directory.GetDirectories(dir); }
            catch (Exception) { continue; }

            foreach (var child in children)
            {
                try
                {
                    var info = new FileInfo(child);
                    if (info.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                }
                catch (Exception) { continue; }

                var name = SafeLeaf(child);
                if (name.Length == 0 || name.StartsWith('.') || SkipFolders.Contains(name)) continue;

                list.Add(child);
                if (depth + 1 < maxDepth) queue.Enqueue((child, depth + 1));
            }
        }

        return list;
    }

    private static string SafeLeaf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try { return Path.GetFileName(path.TrimEnd('\\', '/')); }
        catch (Exception) { return ""; }
    }
}
