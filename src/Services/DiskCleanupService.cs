using System.IO;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Finds old, large games and moves a game folder to another drive without losing its paths.</summary>
public static class DiskCleanupService
{
    /// <summary>A short reason when a game was not played for a long time, or empty when it is recent.</summary>
    public static string StaleReason(GameEntry game, DateTime now, int months = 6)
    {
        if (game is null) return "";
        if (game.CompletionStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
            game.CompletionStatus.Equals("Abandoned", StringComparison.OrdinalIgnoreCase)) return "";

        if (game.LastPlayed is null) return "Never played";
        if (game.LastPlayed.Value < now.AddMonths(-months)) return "Not played for " + months + "+ months";
        return "";
    }

    /// <summary>Changes the start of a path from one folder to another. Other paths stay the same.</summary>
    public static string Rebase(string? path, string oldRoot, string newRoot)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        var oldClean = Path.GetFullPath(oldRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var newClean = Path.GetFullPath(newRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        string full;
        try { full = Path.GetFullPath(path); }
        catch (Exception) { return path; }

        if (full.Equals(oldClean, StringComparison.OrdinalIgnoreCase)) return newClean;
        if (full.StartsWith(oldClean + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return newClean + full[oldClean.Length..];
        return path;
    }

    /// <summary>
    /// Moves the game folder and updates every path of the game that was inside it:
    /// exe, working folder, installer, uninstaller, game image, chosen save folder, profiles and ports.
    /// </summary>
    public static bool MoveGameFolder(GameEntry game, string newFolder, out string error)
    {
        error = "";
        if (game is null) { error = "No game was picked."; return false; }
        if (string.IsNullOrWhiteSpace(game.Folder) || !Directory.Exists(game.Folder))
        {
            error = "The game folder does not exist any more.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(newFolder))
        {
            error = "Pick a new folder first.";
            return false;
        }

        string oldRoot, newRoot;
        try
        {
            oldRoot = Path.GetFullPath(game.Folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            newRoot = Path.GetFullPath(newFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex)
        {
            error = "The new folder path is not valid: " + ex.Message;
            return false;
        }

        if (oldRoot.Equals(newRoot, StringComparison.OrdinalIgnoreCase))
        {
            error = "The game is already in that folder.";
            return false;
        }
        if (oldRoot.StartsWith(newRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            error = "Pick a folder outside the current game folder.";
            return false;
        }

        try
        {
            if (Directory.Exists(newRoot))
            {
                if (Directory.EnumerateFileSystemEntries(newRoot).Any())
                {
                    error = "The new folder already has files. Pick an empty folder or a new one.";
                    return false;
                }
                Directory.Delete(newRoot);
            }

            var parent = Path.GetDirectoryName(newRoot);
            if (!string.IsNullOrWhiteSpace(parent)) Directory.CreateDirectory(parent);

            try
            {
                Directory.Move(oldRoot, newRoot);
            }
            catch (IOException)
            {
                // A different drive cannot be renamed, so copy then remove the old folder.
                CopyFolder(oldRoot, newRoot);
                Directory.Delete(oldRoot, recursive: true);
            }
        }
        catch (Exception ex)
        {
            error = "Could not move the folder: " + ex.Message;
            try
            {
                if (Directory.Exists(newRoot) && Directory.Exists(oldRoot)) Directory.Delete(newRoot, recursive: true);
            }
            catch (Exception) { }
            return false;
        }

        game.Folder = newRoot;
        game.Exe = Rebase(game.Exe, oldRoot, newRoot);
        game.WorkingDirectory = Rebase(game.WorkingDirectory, oldRoot, newRoot);
        game.InstallerPath = Rebase(game.InstallerPath, oldRoot, newRoot);
        game.UninstallerPath = Rebase(game.UninstallerPath, oldRoot, newRoot);
        game.ImagePath = Rebase(game.ImagePath, oldRoot, newRoot);
        game.SaveFolder = Rebase(game.SaveFolder, oldRoot, newRoot);
        foreach (var profile in game.LaunchProfiles)
            profile.WorkingDirectory = Rebase(profile.WorkingDirectory, oldRoot, newRoot);
        foreach (var port in game.Ports)
        {
            port.Folder = Rebase(port.Folder, oldRoot, newRoot);
            port.Launcher = Rebase(port.Launcher, oldRoot, newRoot);
        }

        game.Modified = DateTime.Now;
        game.NotifyLibraryChanged();
        return true;
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: false);
        foreach (var dir in Directory.GetDirectories(from))
            CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir)));
    }
}
