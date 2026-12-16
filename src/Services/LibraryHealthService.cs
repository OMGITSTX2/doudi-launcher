using System.IO;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

public enum HealthKind
{
    Missing,
    Duplicate,
    Details,
}

/// <summary>One problem or useful hint about a game in the library.</summary>
public sealed record HealthIssue(GameEntry Game, HealthKind Kind, string Title, string Detail);

/// <summary>Finds missing files, duplicate entries and games with missing details.</summary>
public static class LibraryHealthService
{
    public static List<HealthIssue> Scan(IEnumerable<GameEntry> games, IEnumerable<EmulatorEntry> emulators)
    {
        var list = games.Where(g => g is not null).ToList();
        var emulatorList = emulators.ToList();
        var issues = new List<HealthIssue>();

        void Add(GameEntry game, HealthKind kind, string title, string detail) =>
            issues.Add(new HealthIssue(game, kind, title, detail));

        foreach (var game in list)
        {
            if (game.IsMissingFolder)
                Add(game, HealthKind.Missing, "Missing game folder", game.Folder);

            if (game.IsMissingExe)
                Add(game, HealthKind.Missing, "Missing game exe", string.IsNullOrWhiteSpace(game.Exe) ? "No exe picked yet." : game.Exe);

            if (game.IsMissingImage)
                Add(game, HealthKind.Missing, "No game image",
                    string.IsNullOrWhiteSpace(game.ImagePath) ? "Pick a game image for the emulator." : game.ImagePath);

            if (game.HasEmulator)
            {
                var emulator = EmulatorCatalog.Find(emulatorList, game.EmulatorId);
                if (emulator is null)
                    Add(game, HealthKind.Missing, "Missing emulator profile", game.EmulatorId);
                else if (string.IsNullOrWhiteSpace(emulator.Executable) || !File.Exists(emulator.Executable))
                    Add(game, HealthKind.Missing, "Missing emulator exe",
                        emulator.Name + (string.IsNullOrWhiteSpace(emulator.Executable) ? "" : "  ·  " + emulator.Executable));
            }

            if (!game.HasExe && !game.HasLaunchUri && !game.HasEmulator)
                Add(game, HealthKind.Missing, "No exe picked yet", "Press Play in the launcher to pick the game exe.");

            foreach (var port in game.Ports)
            {
                if (string.IsNullOrWhiteSpace(port.Folder) || !Directory.Exists(port.Folder))
                {
                    Add(game, HealthKind.Missing, "Missing port folder", port.Name + (string.IsNullOrWhiteSpace(port.Folder) ? "" : "  ·  " + port.Folder));
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(port.Runtime) && !PortFileExists(port, port.Runtime))
                    Add(game, HealthKind.Missing, "Missing port exe", port.Name + "  ·  " + port.Runtime);

                if (!string.IsNullOrWhiteSpace(port.Launcher) && !PortFileExists(port, port.Launcher))
                    Add(game, HealthKind.Missing, "Missing port launcher", port.Name + "  ·  " + port.Launcher);
            }

            if (GameArt.Count(game) == 0 && string.IsNullOrWhiteSpace(game.ArtPath) && string.IsNullOrWhiteSpace(game.CoverPath))
                Add(game, HealthKind.Details, "No artwork", "Add a banner or cover picture in Edit, or use Download metadata.");

            if (string.IsNullOrWhiteSpace(game.Description) && string.IsNullOrWhiteSpace(game.Notes))
                Add(game, HealthKind.Details, "No description", "Add a description or notes in Edit, or use Download metadata.");
        }

        // Duplicate names, folders, exe paths and ids can cause confusion after a move or hand edit.
        AddDuplicateGroup(issues, list.Where(g => !string.IsNullOrWhiteSpace(g.Name))
            .GroupBy(g => g.Name.Trim().ToLowerInvariant())
            .Where(group => group.Count() > 1), "Duplicate name", game => game.Name);

        AddDuplicateGroup(issues, list.Select(g => (Game: g, Key: DisplayText.NormalizeFolder(g.Folder)))
            .Where(x => x.Key.Length > 0)
            .GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Select(x => x.Game)),
            "Duplicate folder", game => game.Folder);

        AddDuplicateGroup(issues, list.Select(g => (Game: g, Key: NormalizePath(g.Exe)))
            .Where(x => x.Key.Length > 0)
            .GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Select(x => x.Game)),
            "Duplicate exe", game => game.Exe);

        AddDuplicateGroup(issues, list.Where(g => !string.IsNullOrWhiteSpace(g.Id))
            .GroupBy(g => g.Id.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1), "Duplicate id", game => game.Id);

        return issues
            .OrderBy(issue => issue.Kind)
            .ThenBy(issue => issue.Game.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(issue => issue.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void AddDuplicateGroup(List<HealthIssue> issues, IEnumerable<IEnumerable<GameEntry>> groups,
        string title, Func<GameEntry, string> detail)
    {
        foreach (var group in groups)
        {
            var members = group.ToList();
            foreach (var game in members)
            {
                var others = members.Where(other => !ReferenceEquals(other, game))
                    .Select(other => string.IsNullOrWhiteSpace(other.Name) ? other.Id : other.Name)
                    .Where(name => !string.IsNullOrWhiteSpace(name));
                issues.Add(new HealthIssue(game, HealthKind.Duplicate, title, string.Join(", ", others)));
            }
        }
    }

    private static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            return Path.GetFullPath(path.Trim().Trim('"'));
        }
        catch (Exception)
        {
            return path.Trim();
        }
    }

    private static bool PortFileExists(PortEntry port, string relative)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(relative)) return false;
            if (Path.IsPathRooted(relative)) return File.Exists(relative);

            var root = Path.GetFullPath(port.Folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
            return File.Exists(full);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
