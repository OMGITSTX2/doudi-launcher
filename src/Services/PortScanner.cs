using System.IO;
using System.Text.RegularExpressions;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Finds the port exe and the port launcher exe inside a folder.</summary>
public static class PortScanner
{
    // Exe names we know how to start.
    private static readonly string[] RuntimeNames =
    {
        "vodka.exe",
        "minixs.exe",
        "shadder-v10-engine.exe",
        "tequila.exe",
    };

    private static readonly string[] LauncherNames =
    {
        "vodka-launcher.exe",
        "minivi-launcher-portable.exe",
        "minivs.exe",
        "shadder.exe",
        "tequila-launcher.exe",
    };

    // A platform tag at the end of a folder name: "tequila-win64" is the port Tequila.
    private static readonly Regex PlatformTag = new(
        @"(?:[-_ .](?:win64|win32|win|x64|x86|amd64|windows|pc|64bit|32bit))+$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] SkipFolders =
    {
        "SourceFiles", "Launcher", "bin", "obj", "licenses", "scripts", "linux",
    };

    // A folder of another launcher, like "SomeLauncher-1.2.3", is not a port.
    private static readonly Regex OtherLauncherFolder = new(
        @"launcher[-_ ]?\d+(?:\.\d+)+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] SkipExeParts =
    {
        "vcredist", "dxsetup", "dxwebsetup", "unins", "crashreport", "crashpad", "report",
    };

    /// <summary>Checks the immediate subfolders of a game folder for ports that are already installed.</summary>
    public static List<PortEntry> SeedFromRoot(string root)
    {
        var ports = new List<PortEntry>();
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return ports;

        IEnumerable<string> folders;
        try
        {
            folders = Directory.GetDirectories(root);
        }
        catch (Exception)
        {
            return ports;
        }

        foreach (var dir in folders.OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(dir);

            if (name.StartsWith('.') ||
                SkipFolders.Contains(name, StringComparer.OrdinalIgnoreCase) ||
                OtherLauncherFolder.IsMatch(name))
            {
                continue;
            }

            var entry = Detect(dir, name, knownOnly: true);
            if (entry is not null) ports.Add(entry);
        }

        return ports;
    }

    /// <summary>
    /// Looks for the port exe and its launcher. With knownOnly, only the known exe names count.
    /// </summary>
    public static PortEntry? Detect(string folder, string name, bool knownOnly)
    {
        var exes = EnumerateExes(folder)
            .Select(p => Path.GetRelativePath(folder, p))
            .ToList();

        if (exes.Count == 0) return null;

        var portName = CleanName(name);

        // The launcher first, so the port exe is never taken as the launcher exe.
        var gui = exes.FirstOrDefault(p => LauncherNames.Contains(FileName(p), StringComparer.OrdinalIgnoreCase));

        if (gui is null && !knownOnly)
        {
            gui = exes.FirstOrDefault(p => FileName(p).Contains("launcher", StringComparison.OrdinalIgnoreCase));
        }

        var runtime = exes.FirstOrDefault(p => RuntimeNames.Contains(FileName(p), StringComparer.OrdinalIgnoreCase));

        if (runtime is null && !knownOnly)
        {
            runtime = exes.FirstOrDefault(p =>
                !IsSame(p, gui) && FileName(p).Contains("engine", StringComparison.OrdinalIgnoreCase));
        }

        // A new port with no known exe name: its main exe has the port name, like tequila.exe.
        if (runtime is null && !knownOnly)
        {
            runtime = exes.FirstOrDefault(p =>
                !IsSame(p, gui) &&
                string.Equals(Path.GetFileNameWithoutExtension(FileName(p)), portName, StringComparison.OrdinalIgnoreCase));
        }

        if (runtime is null && gui is null) return null;

        return new PortEntry
        {
            Id = MakeId(portName),
            Name = portName,
            Folder = folder,
            Runtime = runtime ?? "",
            Launcher = gui ?? "",
            Arguments = StartRules.ArgumentsFor(runtime),
        };
    }

    private static bool IsSame(string? a, string? b) =>
        a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> EnumerateExes(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder, "*.exe", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    MaxRecursionDepth = 3,
                    IgnoreInaccessible = true,
                })
                .Where(p =>
                {
                    var file = FileName(p);
                    return !SkipExeParts.Any(part => file.Contains(part, StringComparison.OrdinalIgnoreCase));
                })
                .OrderBy(p => p.Count(c => c is '/' or '\\'))
                .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }

    private static string FileName(string path) => Path.GetFileName(path);

    /// <summary>True for the exe of a port, or of a port's own launcher. A game exe is never one of these.</summary>
    public static bool IsPortExe(string path)
    {
        var name = FileName(path);

        return RuntimeNames.Contains(name, StringComparer.OrdinalIgnoreCase) ||
               LauncherNames.Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The name a port shows: the folder name without its platform tag.
    /// "tequila-win64" gives "Tequila". The first letter goes to upper case.
    /// </summary>
    public static string CleanName(string name)
    {
        var raw = (name ?? "").Trim();
        var clean = PlatformTag.Replace(raw, "").Trim(' ', '-', '_', '.');
        if (clean.Length == 0) return raw;
        return char.ToUpperInvariant(clean[0]) + clean[1..];
    }

    public static string MakeId(string name)
    {
        var chars = name.ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '-')
            .ToArray();

        var id = new string(chars).Trim('-');
        while (id.Contains("--")) id = id.Replace("--", "-");
        return string.IsNullOrWhiteSpace(id) ? "port" : id;
    }
}
