using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Adds a port from a zip file. The zip is extracted into its own folder in the game folder.</summary>
public static class PortImporter
{
    /// <summary>Extracts a port zip into its own folder. The folder goes into the game folder.</summary>
    public static PortEntry Import(string zipPath, string? root = null)
    {
        if (!File.Exists(zipPath)) throw new FileNotFoundException("The zip file was not found.", zipPath);

        AppPaths.EnsureDirs();

        // Every port gets its own folder next to the other ports of the game.
        var baseName = MakeFolderName(Path.GetFileNameWithoutExtension(zipPath));
        var target = UniqueFolder(Path.Combine(root ?? AppPaths.GameRoot, baseName));

        var temp = Path.Combine(Path.GetTempPath(), "doudi-import-" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(temp);
            ZipFile.ExtractToDirectory(zipPath, temp, overwriteFiles: true);

            // A zip with one top folder should not add that extra level.
            var content = temp;
            var entries = Directory.GetFileSystemEntries(temp);
            if (entries.Length == 1 && Directory.Exists(entries[0]))
            {
                content = entries[0];
            }

            MoveFolder(content, target);

            var folderName = Path.GetFileName(target);
            var name = PortScanner.CleanName(folderName);
            var entry = PortScanner.Detect(target, folderName, knownOnly: false)
                        ?? new PortEntry { Id = PortScanner.MakeId(name), Name = name, Folder = target };

            entry.Folder = target;
            entry.Name = name;
            return entry;
        }
        finally
        {
            TryDelete(temp);
        }
    }

    /// <summary>
    /// Puts one downloaded file (an exe, for example) into a new folder in the game folder.
    /// </summary>
    public static PortEntry ImportFile(string filePath, string folderName, string? root = null)
    {
        if (!File.Exists(filePath)) throw new FileNotFoundException("The downloaded file is missing.", filePath);

        AppPaths.EnsureDirs();

        var target = UniqueFolder(Path.Combine(root ?? AppPaths.GameRoot, MakeFolderName(folderName)));
        Directory.CreateDirectory(target);

        var destination = Path.Combine(target, Path.GetFileName(filePath));

        try
        {
            File.Move(filePath, destination);
        }
        catch (IOException)
        {
            File.Copy(filePath, destination, overwrite: true);
        }

        var diskName = Path.GetFileName(target);
        var name = PortScanner.CleanName(diskName);
        var entry = PortScanner.Detect(target, diskName, knownOnly: false)
                    ?? new PortEntry
                    {
                        Id = PortScanner.MakeId(name),
                        Name = name,
                        Folder = target,
                        Runtime = Path.GetFileName(destination),
                    };

        entry.Folder = target;
        entry.Name = name;

        if (string.IsNullOrWhiteSpace(entry.Runtime)) entry.Runtime = Path.GetFileName(destination);

        return entry;
    }

    private static string MakeFolderName(string raw)
    {
        var name = Regex.Replace(raw, "[^A-Za-z0-9 ._-]", " ").Trim();
        name = Regex.Replace(name, "\\s+", " ");
        if (string.IsNullOrWhiteSpace(name)) name = "Port";
        if (name.Length > 60) name = name[..60].Trim();
        return name;
    }

    private static string UniqueFolder(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path)) return path;

        for (var i = 2; i < 1000; i++)
        {
            var candidate = path + "-" + i;
            if (!Directory.Exists(candidate) && !File.Exists(candidate)) return candidate;
        }

        throw new IOException("Could not make a free folder name for " + path);
    }

    private static void MoveFolder(string source, string target)
    {
        if (Directory.Exists(target) || File.Exists(target))
            throw new IOException("The folder already exists: " + target);

        var parent = Path.GetDirectoryName(target);
        if (parent is not null) Directory.CreateDirectory(parent);

        try
        {
            Directory.Move(source, target);
        }
        catch (IOException)
        {
            CopyFolder(source, target);
        }
    }

    private static void CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);

        foreach (var dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, dir)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)), overwrite: true);
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception)
        {
            // Leftover temp files do not matter.
        }
    }
}
