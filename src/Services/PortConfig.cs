using System.IO;

namespace DoudiLauncher.Services;

/// <summary>
/// Reads the game path from a port's own settings file, inside the port folder.
/// The launcher keeps no game path of its own.
/// </summary>
public static class PortConfig
{
    /// <summary>Returns "" when the port folder has no game path.</summary>
    public static string ReadGameExe(string portFolder)
    {
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                MaxRecursionDepth = 2,
                IgnoreInaccessible = true,
            };

            foreach (var ini in Directory.EnumerateFiles(portFolder, "*.ini", options))
            {
                var value = ReadLine(ini);
                if (value is not null) return value;
            }
        }
        catch (Exception)
        {
            // Unreadable folders are skipped.
        }

        return "";
    }

    private static string? ReadLine(string iniPath)
    {
        try
        {
            foreach (var line in File.ReadLines(iniPath))
            {
                var trimmed = line.Trim();
                if (!trimmed.StartsWith("GameExe", StringComparison.OrdinalIgnoreCase)) continue;

                var index = trimmed.IndexOf('=');
                if (index < 0) continue;

                var value = trimmed[(index + 1)..].Trim().Trim('"');
                if (value.Length > 0) return value;
            }
        }
        catch (Exception)
        {
            // Unreadable files are skipped.
        }

        return null;
    }
}
