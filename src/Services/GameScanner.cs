using System.IO;
using System.Text.RegularExpressions;

namespace DoudiLauncher.Services;

/// <summary>Finds games and their exe in a folder.</summary>
public static class GameScanner
{
    private static readonly string[] Skip =
    {
        "unins", "setup", "install", "vcredist", "dxsetup", "dxwebsetup", "redist", "dotnet",
        "crash", "report", "helper", "touchup", "eula", "cef", "subprocess", "benchmark",
    };

    /// <summary>Every game folder under the root. The exe is not kept: the user picks it on the first Play.</summary>
    public static List<(string Folder, string Name)> ScanFolder(string root)
    {
        var found = new List<(string, string)>();

        IEnumerable<string> folders;
        try
        {
            folders = Directory.GetDirectories(root);
        }
        catch (Exception)
        {
            return found;
        }

        foreach (var folder in folders.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(folder);

            if (name.StartsWith('.') || name.Equals("Launcher", StringComparison.OrdinalIgnoreCase)) continue;

            try
            {
                if (Directory.GetFiles(folder, "*.exe").Length == 0 &&
                    Directory.GetDirectories(folder).Length == 0) continue;
            }
            catch (Exception)
            {
                continue;
            }

            // A folder counts as a game when it holds an exe that looks like one.
            if (GuessExe(folder, name) is null) continue;

            found.Add((folder, name));
        }

        return found;
    }

    /// <summary>The exe files in a folder and its sub folders, best pick first.</summary>
    public static List<string> ExeFiles(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder, "*.exe", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    MaxRecursionDepth = 4,
                    IgnoreInaccessible = true,
                })
                .Where(IsGameExe)
                .OrderBy(p => p.Count(c => c is '/' or '\\'))
                .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception)
        {
            return new List<string>();
        }
    }

    /// <summary>The exe that most likely starts the game, or null when no exe looks right.</summary>
    public static string? GuessExe(string folder, string name)
    {
        var exes = ExeFiles(folder);
        if (exes.Count == 0) return null;

        var wanted = Words(name);

        var best = exes
            .Select(exe => (Exe: exe, Score: Score(exe, wanted)))
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => new FileInfo(x.Exe).Length)
            .First();

        return best.Score > 0 ? best.Exe : null;
    }

    /// <summary>A bigger score means the file name looks more like the game name.</summary>
    private static int Score(string exe, string[] wanted)
    {
        var file = Path.GetFileNameWithoutExtension(exe);
        var words = Words(file);

        var score = 0;

        if (wanted.Length > 0 && words.Length > 0)
        {
            if (words.SequenceEqual(wanted)) score += 1000;
            else if (words.All(wanted.Contains) || wanted.All(words.Contains)) score += 500;
            else if (Similar(words, wanted) >= 0.6) score += 250;
        }

        if (file.Contains("game", StringComparison.OrdinalIgnoreCase)) score += 60;
        if (file.Contains("shipping", StringComparison.OrdinalIgnoreCase)) score += 40;
        if (file.Contains("win64", StringComparison.OrdinalIgnoreCase)) score += 20;

        try
        {
            score += (int)Math.Min(50, new FileInfo(exe).Length / 1048576);
        }
        catch (Exception)
        {
            // The size is only a tie breaker.
        }

        return score;
    }

    private static readonly HashSet<string> Noise = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "a", "an", "of", "and", "game", "win64", "win32", "shipping", "x64", "x86", "binaries",
    };

    /// <summary>The words of a name, lower case, without the noise words.</summary>
    private static string[] Words(string text)
    {
        var clean = Regex.Replace(text, @"(?<=[a-z])(?=[A-Z])", " ");
        clean = Regex.Replace(clean, @"[^A-Za-z0-9]+", " ");

        return clean.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.ToLowerInvariant())
            .Where(w => !Noise.Contains(w))
            .ToArray();
    }

    private static double Similar(string[] a, string[] b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;

        var shared = a.Intersect(b).Count();
        return shared / (double)Math.Max(a.Length, b.Length);
    }

    private static bool IsGameExe(string path)
    {
        // A game folder can hold ports. Their exe files are not the game.
        if (PortScanner.IsPortExe(path)) return false;

        var file = Path.GetFileNameWithoutExtension(path);

        return !Skip.Any(part => file.Contains(part, StringComparison.OrdinalIgnoreCase));
    }
}
