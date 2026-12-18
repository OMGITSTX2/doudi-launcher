using System.IO;
using System.Text;
using DoudiLauncher.Models;
using Microsoft.Win32;

namespace DoudiLauncher.Services;

/// <summary>Local Steam data of one game, read from files on this PC. No account and no network.</summary>
public sealed record SteamLocalData(
    string AppId,
    long? PlaytimeSeconds,
    DateTime? LastPlayed,
    int AchievementsUnlocked,
    int AchievementsTotal,
    string CoverPath,
    string BannerPath,
    string IconPath)
{
    public bool HasAnything =>
        PlaytimeSeconds is > 0 || LastPlayed is not null || AchievementsTotal > 0 ||
        CoverPath.Length > 0 || BannerPath.Length > 0 || IconPath.Length > 0;
}

/// <summary>Reads Steam play time, last played, achievements and library artwork from local files.</summary>
public static class SteamLocalDataService
{
    /// <summary>Finds the Steam folder on this PC. Empty when Steam is not installed.</summary>
    public static string FindSteamRoot()
    {
        var candidates = new List<string>();

        try
        {
            var value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (!string.IsNullOrWhiteSpace(value)) candidates.Add(value);
        }
        catch (Exception) { }

        try
        {
            var value = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string;
            if (!string.IsNullOrWhiteSpace(value)) candidates.Add(value);
        }
        catch (Exception) { }

        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"));

        foreach (var candidate in candidates)
        {
            try
            {
                var full = Path.GetFullPath(candidate.Replace('/', '\\'));
                if (Directory.Exists(full)) return full;
            }
            catch (Exception) { }
        }

        return "";
    }

    /// <summary>Reads the Valve KeyValues text format into nested string dictionaries.</summary>
    public static Dictionary<string, object> ParseKeyValues(string text)
    {
        var root = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        var stack = new Stack<Dictionary<string, object>>();
        stack.Push(root);

        var tokens = Tokenize(text ?? "");
        var index = 0;

        while (index < tokens.Count)
        {
            var token = tokens[index];
            if (token == "}")
            {
                if (stack.Count > 1) stack.Pop();
                index++;
                continue;
            }

            if (token == "{")
            {
                index++;
                continue;
            }

            // A key is followed by a value or a brace block. A stray token without a value is skipped.
            if (index + 1 >= tokens.Count)
            {
                stack.Peek()[token] = "";
                break;
            }

            var next = tokens[index + 1];
            if (next == "{")
            {
                var child = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                stack.Peek()[token] = child;
                stack.Push(child);
                index += 2;
            }
            else if (next == "}")
            {
                stack.Peek()[token] = "";
                index++;
            }
            else
            {
                stack.Peek()[token] = Unescape(next);
                index += 2;
            }
        }

        return root;
    }

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var i = 0;

        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c) || c == '\uFEFF')
            {
                i++;
                continue;
            }

            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n') i++;
                continue;
            }

            if (c == '{' || c == '}')
            {
                tokens.Add(c.ToString());
                i++;
                continue;
            }

            if (c == '"')
            {
                var builder = new StringBuilder();
                i++;
                while (i < text.Length && text[i] != '"')
                {
                    if (text[i] == '\\' && i + 1 < text.Length)
                    {
                        builder.Append(text[i]).Append(text[i + 1]);
                        i += 2;
                    }
                    else
                    {
                        builder.Append(text[i]);
                        i++;
                    }
                }
                if (i < text.Length) i++;
                tokens.Add(builder.ToString());
                continue;
            }

            var word = new StringBuilder();
            while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '{' && text[i] != '}' && text[i] != '"')
            {
                word.Append(text[i]);
                i++;
            }
            if (word.Length > 0) tokens.Add(word.ToString());
        }

        return tokens;
    }

    private static string Unescape(string value) =>
        value.Replace("\\\\", "\\").Replace("\\\"", "\"");

    private static Dictionary<string, object>? GetDict(Dictionary<string, object>? parent, string key)
    {
        if (parent is null) return null;
        return parent.TryGetValue(key, out var value) ? value as Dictionary<string, object> : null;
    }

    private static string GetString(Dictionary<string, object>? parent, string key)
    {
        if (parent is null) return "";
        return parent.TryGetValue(key, out var value) && value is string text ? text : "";
    }

    private static Dictionary<string, object>? AppsSection(Dictionary<string, object> root)
    {
        var software = GetDict(root, "UserLocalConfigStore") ?? GetDict(root, "UserRoamingConfigStore");
        var valve = GetDict(software, "Software");
        valve = GetDict(valve, "Valve");
        var steam = GetDict(valve, "Steam");
        return GetDict(steam, "apps") ?? GetDict(steam, "Apps");
    }

    /// <summary>Reads play time and last played for one app from localconfig.vdf text.</summary>
    public static (long Seconds, DateTime? LastPlayed)? ReadPlaytimeFromText(string localConfigText, string appId)
    {
        try
        {
            var root = ParseKeyValues(localConfigText);
            var apps = AppsSection(root);
            var app = GetDict(apps, appId);
            if (app is null) return null;

            var hasPlaytime = long.TryParse(GetString(app, "Playtime"), out var seconds);
            var hasLast = long.TryParse(GetString(app, "LastPlayed"), out var lastUnix);

            DateTime? last = null;
            if (hasLast && lastUnix > 0)
            {
                try { last = DateTimeOffset.FromUnixTimeSeconds(lastUnix).LocalDateTime; }
                catch (Exception) { last = null; }
            }

            if (!hasPlaytime && last is null) return null;
            return (hasPlaytime ? Math.Max(0, seconds) : 0, last);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Counts unlocked and total achievements in an achievements.vdf text.</summary>
    public static (int Unlocked, int Total) ReadAchievementsFromText(string vdfText)
    {
        try
        {
            var root = ParseKeyValues(vdfText);
            var stats = GetDict(root, "stats") ?? root;
            var unlocked = 0;
            var total = 0;

            foreach (var pair in stats)
            {
                if (pair.Value is not Dictionary<string, object> entry) continue;
                if (!entry.TryGetValue("achieved", out var achieved) && !entry.TryGetValue("earned", out achieved)) continue;
                total++;
                if (achieved is string flag && flag.Trim() == "1") unlocked++;
            }

            return (unlocked, total);
        }
        catch (Exception)
        {
            return (0, 0);
        }
    }

    /// <summary>Reads everything the local Steam files have for one app id.</summary>
    public static SteamLocalData Read(string steamRoot, string appId)
    {
        var empty = new SteamLocalData(appId, null, null, 0, 0, "", "", "");
        if (string.IsNullOrWhiteSpace(steamRoot) || string.IsNullOrWhiteSpace(appId) || !Directory.Exists(steamRoot))
            return empty;

        long? playtime = null;
        DateTime? lastPlayed = null;
        var unlocked = 0;
        var total = 0;

        try
        {
            var userData = Path.Combine(steamRoot, "userdata");
            if (Directory.Exists(userData))
            {
                var users = Directory.GetDirectories(userData)
                    .OrderByDescending(d => SafeWriteTime(Path.Combine(d, "config", "localconfig.vdf")))
                    .ToList();

                foreach (var user in users)
                {
                    var config = Path.Combine(user, "config", "localconfig.vdf");
                    if (File.Exists(config))
                    {
                        var timed = ReadPlaytimeFromText(File.ReadAllText(config), appId);
                        if (timed is not null)
                        {
                            playtime = timed.Value.Seconds;
                            lastPlayed = timed.Value.LastPlayed;
                            break;
                        }
                    }
                }

                foreach (var user in users)
                {
                    var achievements = Path.Combine(user, appId, "stats", "achievements.vdf");
                    if (!File.Exists(achievements)) continue;
                    var counts = ReadAchievementsFromText(File.ReadAllText(achievements));
                    if (counts.Total > 0)
                    {
                        unlocked = counts.Unlocked;
                        total = counts.Total;
                        break;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "steam local: read failed for " + appId);
        }

        string cover = "", banner = "", icon = "";
        try
        {
            var cache = Path.Combine(steamRoot, "appcache", "librarycache");
            cover = FirstExisting(cache, appId + "_library_600x900.jpg", appId + "_library_600x900.png");
            banner = FirstExisting(cache, appId + "_library_hero.jpg", appId + "_library_hero.png", appId + "_header.jpg");
            icon = FirstExisting(cache, appId + "_logo.png", appId + "_icon.png");
        }
        catch (Exception) { }

        return new SteamLocalData(appId, playtime, lastPlayed, unlocked, total, cover, banner, icon);
    }

    private static string FirstExisting(string folder, params string[] names)
    {
        foreach (var name in names)
        {
            var path = Path.Combine(folder, name);
            if (File.Exists(path)) return path;
        }
        return "";
    }

    private static DateTime SafeWriteTime(string path)
    {
        try { return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue; }
        catch (Exception) { return DateTime.MinValue; }
    }

    /// <summary>
    /// Copies play time, last played, achievements and artwork into the game.
    /// Returns true when the game changed. Existing longer play time and newer last played stay.
    /// </summary>
    public static bool Import(GameEntry game, SteamLocalData data)
    {
        if (game is null || data is null) return false;
        var changed = false;

        if (data.PlaytimeSeconds is > 0 && data.PlaytimeSeconds.Value > game.PlaytimeSeconds)
        {
            game.PlaytimeSeconds = data.PlaytimeSeconds.Value;
            changed = true;
        }

        if (data.LastPlayed is not null && (game.LastPlayed is null || data.LastPlayed > game.LastPlayed))
        {
            game.LastPlayed = data.LastPlayed;
            changed = true;
        }

        if (data.AchievementsTotal > 0 &&
            (game.AchievementsTotal != data.AchievementsTotal || game.AchievementsUnlocked != data.AchievementsUnlocked))
        {
            game.AchievementsUnlocked = Math.Clamp(data.AchievementsUnlocked, 0, data.AchievementsTotal);
            game.AchievementsTotal = data.AchievementsTotal;
            changed = true;
        }

        try
        {
            var folder = AppPaths.ArtDirFor(game.Id);
            if (data.CoverPath.Length > 0 && File.Exists(data.CoverPath))
            {
                Directory.CreateDirectory(folder);
                var target = Path.Combine(folder, "cover-steam" + Path.GetExtension(data.CoverPath).ToLowerInvariant());
                File.Copy(data.CoverPath, target, overwrite: true);
                if (!target.Equals(game.CoverPath, StringComparison.OrdinalIgnoreCase))
                {
                    game.CoverPath = target;
                    changed = true;
                }
            }

            if (data.BannerPath.Length > 0 && File.Exists(data.BannerPath) && string.IsNullOrWhiteSpace(game.ArtPath) &&
                GameArt.Files(game).Count == 0)
            {
                Directory.CreateDirectory(folder);
                var target = Path.Combine(folder, "steam-banner" + Path.GetExtension(data.BannerPath).ToLowerInvariant());
                File.Copy(data.BannerPath, target, overwrite: true);
                changed = true;
            }

            if (data.IconPath.Length > 0 && File.Exists(data.IconPath))
            {
                Directory.CreateDirectory(folder);
                var target = Path.Combine(folder, "icon-steam" + Path.GetExtension(data.IconPath).ToLowerInvariant());
                File.Copy(data.IconPath, target, overwrite: true);
                if (!target.Equals(game.IconPath, StringComparison.OrdinalIgnoreCase))
                {
                    game.IconPath = target;
                    changed = true;
                }
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "steam local: artwork copy failed for " + game.Name);
        }

        if (changed)
        {
            game.Modified = DateTime.Now;
            game.NotifyLibraryChanged();
        }

        return changed;
    }
}
