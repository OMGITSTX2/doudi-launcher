using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>The new games and the changed games from one drop on the main window.</summary>
public sealed class DropResult
{
    public List<GameEntry> Added { get; } = new();
    public List<GameEntry> ExeSet { get; } = new();
}

/// <summary>Turns dropped folders and program files into library changes.</summary>
public static class DropImporter
{
    private static readonly string[] ProgramExtensions = { ".exe", ".bat", ".cmd", ".lnk" };

    public static bool IsProgram(string path) =>
        ProgramExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A folder adds a game without an exe. An exe, bat, cmd or lnk file sets the exe of a game
    /// with the same folder that has no exe yet, or adds a new game at once. New games go into
    /// <paramref name="games"/> during the call, so the id callback sees them.
    /// </summary>
    public static DropResult Apply(IEnumerable<string> paths, IList<GameEntry> games,
        Func<string, string> newId, Func<GameEntry, bool> isRunning)
    {
        var result = new DropResult();

        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                var full = DisplayText.NormalizeFolder(path);
                if (games.Any(g => string.Equals(DisplayText.NormalizeFolder(g.Folder), full, StringComparison.OrdinalIgnoreCase)))
                    continue;

                var name = Path.GetFileName(full);
                if (string.IsNullOrWhiteSpace(name)) name = full;

                var game = new GameEntry
                {
                    Id = newId(name),
                    Name = name,
                    Folder = full,
                    Added = DateTime.Now,
                    CompletionStatus = "Not Played",
                    Ports = PortScanner.SeedFromRoot(full),
                };

                games.Add(game);
                result.Added.Add(game);
                continue;
            }

            if (!File.Exists(path) || !IsProgram(path)) continue;

            var exe = Path.GetFullPath(path);
            if (games.Any(g => g.HasExe && string.Equals(g.Exe.Trim(), exe, StringComparison.OrdinalIgnoreCase)))
                continue;

            var folder = DisplayText.NormalizeFolder(Path.GetDirectoryName(exe));

            // A dropped exe fills the empty (or broken) exe of a game that is already in the list.
            var existing = games.FirstOrDefault(g =>
                (!g.HasExe || g.IsMissingExe) &&
                !isRunning(g) &&
                string.Equals(DisplayText.NormalizeFolder(g.Folder), folder, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                existing.Exe = exe;
                existing.Status = "Ready";
                existing.Modified = DateTime.Now;
                existing.NotifyLibraryChanged();
                result.ExeSet.Add(existing);
                continue;
            }

            var fileName = Path.GetFileNameWithoutExtension(exe);
            if (string.IsNullOrWhiteSpace(fileName)) fileName = Path.GetFileName(exe);

            var added = new GameEntry
            {
                Id = newId(fileName),
                Name = fileName,
                Folder = folder,
                Exe = exe,
                Added = DateTime.Now,
                CompletionStatus = "Not Played",
                Ports = PortScanner.SeedFromRoot(folder),
            };

            games.Add(added);
            result.Added.Add(added);
        }

        return result;
    }
}
