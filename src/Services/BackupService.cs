using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace DoudiLauncher.Services;

/// <summary>Backups and optional folder sync of the launcher data.</summary>
public static class BackupService
{
    private static readonly object Gate = new();
    private static bool _syncing;

    /// <summary>Copies the library to the sync folder after a save, when auto sync is on.</summary>
    public static void SyncAfterSave()
    {
        if (_syncing) return;

        try
        {
            var settings = Store.LoadSettings();
            if (!settings.AutoSync || string.IsNullOrWhiteSpace(settings.SyncFolder)) return;

            // Two-way merge, so two PCs that share one folder keep each other's edits.
            SyncService.SyncWithFolder(settings.SyncFolder);
        }
        catch (Exception ex)
        {
            App.Log(ex, "sync: failed");
        }
    }

    /// <summary>Copies games, settings, emulators, artwork, themes and scripts to a folder.</summary>
    public static void SyncToFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;

        var target = Path.GetFullPath(folder);
        var data = Path.GetFullPath(AppPaths.DataDir);

        // Never sync a folder into itself.
        if (target.Equals(data, StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(data + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            data.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        lock (Gate)
        {
            if (_syncing) return;
            _syncing = true;
        }

        try
        {
            Directory.CreateDirectory(target);

            foreach (var file in new[] { AppPaths.GamesPath, AppPaths.SettingsPath, AppPaths.EmulatorsPath })
            {
                if (File.Exists(file)) CopyIfNewer(file, Path.Combine(target, Path.GetFileName(file)));
            }

            CopyFolder(AppPaths.ArtDir, Path.Combine(target, "artwork"));
            CopyFolder(AppPaths.ThemesDir, Path.Combine(target, "themes"));
            CopyFolder(AppPaths.ScriptsDir, Path.Combine(target, "scripts"));

            File.WriteAllText(Path.Combine(target, "last-sync.txt"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " Doudi Launcher " + BuildVersion());
        }
        finally
        {
            _syncing = false;
        }
    }

    private static void CopyFolder(string source, string target)
    {
        if (!Directory.Exists(source)) return;

        try
        {
            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(source, file);
                var destination = Path.Combine(target, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                CopyIfNewer(file, destination);
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "sync: copy folder failed");
        }
    }

    private static void CopyIfNewer(string source, string destination)
    {
        try
        {
            if (File.Exists(destination))
            {
                var from = new FileInfo(source);
                var to = new FileInfo(destination);
                if (to.Length == from.Length && to.LastWriteTimeUtc >= from.LastWriteTimeUtc) return;
            }

            File.Copy(source, destination, overwrite: true);
        }
        catch (Exception ex)
        {
            App.Log(ex, "sync: copy failed for " + Path.GetFileName(source));
        }
    }

    /// <summary>Writes a zip with the library and its pictures. Returns the number of files in it.</summary>
    public static int CreateBackup(string zipPath)
    {
        AppPaths.EnsureDirs();
        var full = Path.GetFullPath(zipPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var temp = full + ".tmp";
        if (File.Exists(temp)) File.Delete(temp);

        var count = 0;

        try
        {
        using (var archive = ZipFile.Open(temp, ZipArchiveMode.Create))
        {
            var data = Path.GetFullPath(AppPaths.DataDir);
            var logDir = Path.GetFullPath(AppPaths.LogDir);
            var backupsDir = Path.GetFullPath(AppPaths.BackupsDir);

            foreach (var file in Directory.GetFiles(data, "*", SearchOption.AllDirectories))
            {
                var fileFull = Path.GetFullPath(file);
                if (fileFull.StartsWith(logDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                if (fileFull.StartsWith(backupsDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                if (fileFull.Equals(full, StringComparison.OrdinalIgnoreCase)) continue;
                if (fileFull.Equals(temp, StringComparison.OrdinalIgnoreCase)) continue;
                if (fileFull.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                if (fileFull.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) continue;

                var relative = Path.GetRelativePath(data, fileFull).Replace('\\', '/');
                archive.CreateEntryFromFile(fileFull, relative, CompressionLevel.Optimal);
                count++;
            }

            var manifest = archive.CreateEntry("backup-info.txt");
            using var writer = new StreamWriter(manifest.Open());
            writer.WriteLine("Doudi Launcher backup");
            writer.WriteLine("Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            writer.WriteLine("Version: " + BuildVersion());
            writer.WriteLine("Files: " + count);
        }

            File.Move(temp, full, overwrite: true);
            return count;
        }
        catch
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
            throw;
        }
    }

    /// <summary>Makes one automatic backup a day and keeps the newest five. Returns the new zip path, or null.</summary>
    public static string? AutoBackupIfDue()
    {
        try
        {
            var settings = Store.LoadSettings();
            if (!settings.AutoBackup) return null;

            Directory.CreateDirectory(AppPaths.AutoBackupsDir);
            var existing = Directory.GetFiles(AppPaths.AutoBackupsDir, "auto-*.zip")
                .Select(path => new FileInfo(path))
                .OrderByDescending(info => info.LastWriteTimeUtc)
                .ToList();

            if (existing.Any(info => info.LastWriteTime.Date == DateTime.Today)) return null;

            var target = Path.Combine(AppPaths.AutoBackupsDir, "auto-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
            CreateBackup(target);

            foreach (var old in existing.Skip(4)) // The new file plus four old files = five.
            {
                try { old.Delete(); } catch (Exception) { }
            }

            return target;
        }
        catch (Exception ex)
        {
            App.Log(ex, "auto backup failed");
            return null;
        }
    }

    /// <summary>Restores a backup zip into Launcher\data. Returns a short result line.</summary>
    public static string RestoreBackup(string zipPath)
    {
        var temp = Path.Combine(Path.GetTempPath(), "doudi-restore-" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(temp);
            ZipFile.ExtractToDirectory(zipPath, temp, overwriteFiles: true);

            if (!File.Exists(Path.Combine(temp, "games.json")))
                throw new InvalidOperationException("This zip is not a Doudi Launcher backup: games.json is missing.");

            using (var check = JsonDocument.Parse(File.ReadAllText(Path.Combine(temp, "games.json"))))
            {
                if (check.RootElement.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object))
                    throw new InvalidOperationException("The games.json in this backup is not valid.");
            }

            // Keep the current library in a safety zip before it is replaced.
            try
            {
                Directory.CreateDirectory(AppPaths.BackupsDir);
                CreateBackup(Path.Combine(AppPaths.BackupsDir,
                    "before-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip"));
            }
            catch (Exception)
            {
                // A safety copy is nice to have.
            }

            var data = Path.GetFullPath(AppPaths.DataDir);
            Directory.CreateDirectory(data);
            var logs = Path.GetFullPath(AppPaths.LogDir);
            var count = 0;

            foreach (var file in Directory.GetFiles(temp, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(temp, file);
                if (relative.StartsWith("backup-info.txt", StringComparison.OrdinalIgnoreCase)) continue;

                var target = Path.GetFullPath(Path.Combine(data, relative));
                if (!target.StartsWith(data + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    !target.Equals(data, StringComparison.OrdinalIgnoreCase)) continue;
                if (target.StartsWith(logs + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, overwrite: true);
                count++;
            }

            return "Restored " + count + " file(s) from the backup.";
        }
        finally
        {
            try
            {
                if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
            }
            catch (Exception)
            {
                // Temp folder cleanup.
            }
        }
    }

    public static string BuildVersion()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "?" : version.Major + "." + version.Minor + "." + Math.Max(0, version.Build);
    }
}
