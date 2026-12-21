using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Reads and writes the files in Launcher\data: games, settings and emulators.</summary>
public static class Store
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        // Keep the file easy to read and edit by hand.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions Compact = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Returns null when there is no list yet (first run).</summary>
    public static List<GameEntry>? LoadGames()
    {
        if (!File.Exists(AppPaths.GamesPath)) return null;

        if (TryLoadGames(AppPaths.GamesPath, out var games)) return games;

        // A broken save must not wipe a large library: try the previous file.
        var backup = AppPaths.GamesPath + ".bak";
        if (File.Exists(backup) && TryLoadGames(backup, out games))
        {
            App.Log("games: main file was broken, loaded the backup");
            return games;
        }

        return null;
    }

    private static bool TryLoadGames(string path, out List<GameEntry> games)
    {
        games = new List<GameEntry>();

        try
        {
            var text = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(text)) return false;

            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;

            if (root.ValueKind == JsonValueKind.Array)
            {
                var list = JsonSerializer.Deserialize<List<GameEntry>>(text, Options);
                if (list is null) return false;
                list.RemoveAll(g => g is null);
                foreach (var game in list) game.Normalize();
                games = list;
                return true;
            }

            // Old app versions could save one game as one object. Read it as a list of one.
            if (root.ValueKind == JsonValueKind.Object)
            {
                var one = JsonSerializer.Deserialize<GameEntry>(text, Options);
                if (one is null) return false;
                one.Normalize();
                games = new List<GameEntry> { one };
                return true;
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "games: read failed for " + Path.GetFileName(path));
        }

        return false;
    }

    public static void SaveGames(IEnumerable<GameEntry> games)
    {
        AppPaths.EnsureDirs();
        var list = games.ToList();

        try
        {
            if (File.Exists(AppPaths.GamesPath))
                File.Copy(AppPaths.GamesPath, AppPaths.GamesPath + ".bak", overwrite: true);
        }
        catch (Exception)
        {
            // A backup copy is nice to have, not required.
        }

        WriteAtomic(AppPaths.GamesPath, JsonSerializer.Serialize(list, Options));
        BackupService.SyncAfterSave();
        CloudSyncService.RequestSync();
    }

    public static void SaveGamesQuiet(IEnumerable<GameEntry> games)
    {
        AppPaths.EnsureDirs();
        WriteAtomic(AppPaths.GamesPath, JsonSerializer.Serialize(games.ToList(), Options));
    }

    /// <summary>Writes a game list to another path, for example the sync folder. Keeps the previous copy as .bak.</summary>
    public static void WriteGamesTo(string path, IEnumerable<GameEntry> games)
    {
        try
        {
            if (File.Exists(path)) File.Copy(path, path + ".bak", overwrite: true);
        }
        catch (Exception)
        {
            // A backup copy is nice to have, not required.
        }

        WriteAtomic(path, JsonSerializer.Serialize(games.ToList(), Options));
    }

    /// <summary>Reads a games.json file from any folder, for example the sync folder. Null when missing or broken.</summary>
    public static List<GameEntry>? LoadGamesFrom(string path)
    {
        if (!File.Exists(path)) return null;
        if (TryLoadGames(path, out var games)) return games;
        if (File.Exists(path + ".bak") && TryLoadGames(path + ".bak", out games)) return games;
        return null;
    }

    public static AppSettings LoadSettings()
    {
        if (!File.Exists(AppPaths.SettingsPath)) return new AppSettings();

        if (TryLoadSettings(AppPaths.SettingsPath, out var settings)) return settings;

        // Keep the broken file for diagnosis, then try the previous save.
        try { File.Copy(AppPaths.SettingsPath, AppPaths.SettingsPath + ".broken", overwrite: true); } catch (Exception) { }
        var backup = AppPaths.SettingsPath + ".bak";
        if (File.Exists(backup) && TryLoadSettings(backup, out settings))
        {
            App.Log("settings: main file was broken, loaded the backup");
            return settings;
        }

        App.Log("settings: read failed, using defaults");
        return new AppSettings();
    }

    private static bool TryLoadSettings(string path, out AppSettings settings)
    {
        settings = new AppSettings();
        try
        {
            var text = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(text)) return false;
            settings = JsonSerializer.Deserialize<AppSettings>(text, Options) ?? new AppSettings();
            NormalizeSettings(settings);
            return true;
        }
        catch (Exception ex)
        {
            App.Log(ex, "settings: read failed for " + Path.GetFileName(path));
            return false;
        }
    }

    public static void SaveSettings(AppSettings settings)
    {
        AppPaths.EnsureDirs();

        try
        {
            if (File.Exists(AppPaths.SettingsPath))
                File.Copy(AppPaths.SettingsPath, AppPaths.SettingsPath + ".bak", overwrite: true);
        }
        catch (Exception)
        {
            // A backup copy is nice to have, not required.
        }

        WriteAtomic(AppPaths.SettingsPath, JsonSerializer.Serialize(settings, Options));
        BackupService.SyncAfterSave();
    }

    public static List<EmulatorEntry> LoadEmulators()
    {
        try
        {
            if (!File.Exists(AppPaths.EmulatorsPath)) return EmulatorCatalog.Defaults();
            var text = File.ReadAllText(AppPaths.EmulatorsPath);
            var list = JsonSerializer.Deserialize<List<EmulatorEntry>>(text, Options);
            if (list is null) return EmulatorCatalog.Defaults();
            list.RemoveAll(e => e is null);
            foreach (var emulator in list)
            {
                emulator.Id ??= "";
                emulator.Name ??= "";
                emulator.Executable ??= "";
                emulator.Arguments ??= "\"{ImagePath}\"";
                emulator.Platforms ??= "";
            }
            return list;
        }
        catch (Exception ex)
        {
            App.Log(ex, "emulators: read failed");
            return EmulatorCatalog.Defaults();
        }
    }

    public static void SaveEmulators(IEnumerable<EmulatorEntry> emulators)
    {
        AppPaths.EnsureDirs();
        WriteAtomic(AppPaths.EmulatorsPath, JsonSerializer.Serialize(emulators.ToList(), Options));
        BackupService.SyncAfterSave();
    }

    private static void NormalizeSettings(AppSettings settings)
    {
        settings.Theme = string.IsNullOrWhiteSpace(settings.Theme) ? "Dark" : settings.Theme;
        settings.ViewMode = string.IsNullOrWhiteSpace(settings.ViewMode) ? "Details" : settings.ViewMode;
        settings.SortBy = string.IsNullOrWhiteSpace(settings.SortBy) ? "Name" : settings.SortBy;
        settings.GroupBy = string.IsNullOrWhiteSpace(settings.GroupBy) ? "None" : settings.GroupBy;
        settings.LastGameId ??= "";
        settings.SyncFolder ??= "";
        settings.IgnoredUpdateVersion ??= "";
        settings.IgdbClientId ??= "";
        settings.IgdbClientSecret ??= "";
        if (double.IsNaN(settings.WindowWidth) || double.IsInfinity(settings.WindowWidth) || settings.WindowWidth <= 0) settings.WindowWidth = 1400;
        if (double.IsNaN(settings.WindowHeight) || double.IsInfinity(settings.WindowHeight) || settings.WindowHeight <= 0) settings.WindowHeight = 860;
        if (double.IsNaN(settings.WindowLeft) || double.IsInfinity(settings.WindowLeft) ||
            double.IsNaN(settings.WindowTop) || double.IsInfinity(settings.WindowTop))
        {
            settings.HasWindowBounds = false;
            settings.WindowLeft = 0;
            settings.WindowTop = 0;
        }
        settings.Presets ??= new List<FilterPresetEntry>();
        settings.Presets.RemoveAll(p => p is null);

        foreach (var preset in settings.Presets)
        {
            preset.Name ??= "";
            preset.Search ??= "";
            preset.FilterKey ??= "All";
            preset.Genre ??= "";
            preset.Platform ??= "";
            preset.Source ??= "";
            preset.Completion ??= "";
            preset.Tag ??= "";
            preset.Category ??= "";
            preset.Collection ??= "";
            preset.SortBy ??= "Name";
            preset.GroupBy ??= "None";
        }
    }

    private static void WriteAtomic(string path, string text)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, text);

        // Antivirus, cloud sync and other readers can hold the file for a moment.
        // Try the replace a few times before the error goes up.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(temp, path, overwrite: true);
                return;
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(40 * (attempt + 1));
            }
            catch (UnauthorizedAccessException) when (attempt < 5)
            {
                Thread.Sleep(40 * (attempt + 1));
            }
        }
    }
}
