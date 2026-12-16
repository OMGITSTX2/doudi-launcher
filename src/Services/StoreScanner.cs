using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using DoudiLauncher.Models;
using Microsoft.Win32;

namespace DoudiLauncher.Services;

/// <summary>
/// Finds installed games in the stores on this PC (Steam, Epic Games, GOG, EA, Ubisoft Connect,
/// Battle.net and Xbox folders). Everything is read from local files and the registry.
/// </summary>
public static class StoreScanner
{
    private static readonly string[] SkipNames =
    {
        "steamworks common redistributables", "steam linux runtime", "steamvr", "proton",
        "steam play", "redistributable", "vcredist", "directx", "wallpaper engine",
        "ea app", "origin", "ubisoft connect", "uplay", "battle.net", "blizzard battle.net",
        "epic games launcher", "gog galaxy",
    };

    public static List<StoreGameCandidate> ScanAll()
    {
        var list = new List<StoreGameCandidate>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(StoreGameCandidate? candidate)
        {
            if (candidate is null) return;
            if (string.IsNullOrWhiteSpace(candidate.Name) || string.IsNullOrWhiteSpace(candidate.Folder)) return;
            if (!Directory.Exists(candidate.Folder)) return;

            var name = candidate.Name.Trim();
            if (SkipNames.Any(s => name.Equals(s, StringComparison.OrdinalIgnoreCase) ||
                                   name.Contains(s, StringComparison.OrdinalIgnoreCase) &&
                                   s.Length > 12 && s is not "ea app" and not "origin" and not "uplay" and not "steamvr")) return;

            var key = candidate.Folder.TrimEnd('\\', '/');
            if (!seen.Add(key)) return;
            list.Add(candidate);
        }

        Try(() => { foreach (var c in ScanSteam()) Add(c); }, "Steam");
        Try(() => { foreach (var c in ScanEpic()) Add(c); }, "Epic");
        Try(() => { foreach (var c in ScanGog()) Add(c); }, "GOG");
        Try(() => { foreach (var c in ScanUninstall("EA")) Add(c); }, "EA");
        Try(() => { foreach (var c in ScanUninstall("Ubisoft Connect")) Add(c); }, "Ubisoft");
        Try(() => { foreach (var c in ScanUninstall("Battle.net")) Add(c); }, "Battle.net");
        Try(() => { foreach (var c in ScanXboxFolder()) Add(c); }, "Xbox");

        return list.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void Try(Action action, string source)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            App.Log(ex, "store scan: " + source + " failed");
        }
    }

    // ---------------------------------------------------------------- Steam

    private static List<StoreGameCandidate> ScanSteam()
    {
        var found = new List<StoreGameCandidate>();
        var steamRoot = ReadRegistry(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath")
                        ?? ReadRegistry(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath")
                        ?? ReadRegistry(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");

        if (string.IsNullOrWhiteSpace(steamRoot) || !Directory.Exists(steamRoot)) return found;

        steamRoot = Path.GetFullPath(steamRoot.Replace('/', '\\'));
        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steamRoot };

        var vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            var text = File.ReadAllText(vdf);
            foreach (Match match in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase))
            {
                var path = match.Groups[1].Value.Replace("\\\\", "\\");
                if (Directory.Exists(path)) libraries.Add(Path.GetFullPath(path));
            }
        }

        foreach (var library in libraries)
        {
            var apps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(apps)) continue;

            foreach (var manifest in Directory.GetFiles(apps, "appmanifest_*.acf"))
            {
                try
                {
                    var text = File.ReadAllText(manifest);
                    var appId = Value(text, "appid");
                    var name = Value(text, "name");
                    var installDir = Value(text, "installdir");
                    var size = long.TryParse(Value(text, "SizeOnDisk"), out var bytes) ? bytes : 0;
                    var buildId = Value(text, "buildid");

                    if (name.Length == 0 || installDir.Length == 0) continue;
                    if (SkipNames.Any(s => name.Contains(s, StringComparison.OrdinalIgnoreCase))) continue;

                    var folder = Path.Combine(apps, "common", installDir);
                    if (!Directory.Exists(folder)) continue;

                    var exe = FindLikelyExe(folder, name);

                    found.Add(new StoreGameCandidate
                    {
                        Name = name,
                        Folder = folder,
                        Exe = exe ?? "",
                        Source = "Steam",
                        StoreId = appId,
                        LaunchUri = appId.Length > 0 ? "steam://rungameid/" + appId : "",
                        InstallSizeBytes = size,
                        Version = buildId.Length > 0 ? "build " + buildId : "",
                    });
                }
                catch (Exception)
                {
                    // One broken manifest must not stop the scan.
                }
            }
        }

        return found;
    }

    private static string Value(string text, string key)
    {
        var match = Regex.Match(text, "\"" + Regex.Escape(key) + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : "";
    }

    // ---------------------------------------------------------------- Epic Games

    private static List<StoreGameCandidate> ScanEpic()
    {
        var found = new List<StoreGameCandidate>();
        var manifests = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");

        if (!Directory.Exists(manifests)) return found;

        foreach (var file in Directory.GetFiles(manifests, "*.item"))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file));
                var root = document.RootElement;
                var name = Str(root, "DisplayName");
                var folder = Str(root, "InstallLocation");
                var launch = Str(root, "LaunchExecutable");
                if (name.Length == 0 || folder.Length == 0 || !Directory.Exists(folder)) continue;

                var exe = launch.Length > 0 ? Path.Combine(folder, launch.Replace('/', '\\')) : "";
                if (!File.Exists(exe)) exe = "";

                var appName = Str(root, "AppName");
                var catalogId = Str(root, "CatalogItemId");
                var ns = Str(root, "CatalogNamespace");
                var uri = appName.Length > 0 && catalogId.Length > 0 && ns.Length > 0
                    ? $"com.epicgames.launcher://apps/{ns}%3A{catalogId}%3A{appName}?action=launch&silent=true"
                    : "";

                var size = 0L;
                if (root.TryGetProperty("InstallSize", out var sizeValue) && sizeValue.TryGetInt64(out var parsed)) size = parsed;

                found.Add(new StoreGameCandidate
                {
                    Name = name,
                    Folder = folder,
                    Exe = exe,
                    Source = "Epic Games",
                    StoreId = appName.Length > 0 ? appName : catalogId,
                    LaunchUri = uri,
                    InstallSizeBytes = size,
                    Version = Str(root, "AppVersionString"),
                });
            }
            catch (Exception)
            {
                // One broken manifest must not stop the scan.
            }
        }

        return found;
    }

    private static string Str(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    // ---------------------------------------------------------------- GOG

    private static List<StoreGameCandidate> ScanGog()
    {
        var found = new List<StoreGameCandidate>();

        foreach (var hive in new[] { @"SOFTWARE\WOW6432Node\GOG.com\Games", @"SOFTWARE\GOG.com\Games" })
        {
            using var root = Registry.LocalMachine.OpenSubKey(hive);
            if (root is null) continue;

            foreach (var subName in root.GetSubKeyNames())
            {
                try
                {
                    using var key = root.OpenSubKey(subName);
                    if (key is null) continue;

                    var name = key.GetValue("gameName") as string ?? "";
                    var folder = key.GetValue("path") as string ?? "";
                    var id = key.GetValue("gameID") as string ?? subName;
                    if (name.Length == 0 || folder.Length == 0 || !Directory.Exists(folder)) continue;

                    var exe = FindGogExe(folder, id, name);

                    found.Add(new StoreGameCandidate
                    {
                        Name = name,
                        Folder = folder,
                        Exe = exe ?? "",
                        Source = "GOG",
                        StoreId = id,
                        LaunchUri = id.Length > 0 ? "goggalaxy://openGameView/" + id : "",
                    });
                }
                catch (Exception)
                {
                    // One broken entry must not stop the scan.
                }
            }
        }

        return found;
    }

    private static string? FindGogExe(string folder, string gameId, string name)
    {
        try
        {
            var info = Path.Combine(folder, "goggame-" + gameId + ".info");
            if (File.Exists(info))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(info));
                if (document.RootElement.TryGetProperty("playTasks", out var tasks) && tasks.ValueKind == JsonValueKind.Array)
                {
                    string? fallback = null;
                    foreach (var task in tasks.EnumerateArray())
                    {
                        var path = Str(task, "path");
                        if (path.Length == 0) continue;
                        var full = Path.Combine(folder, path.Replace('/', '\\'));
                        if (!File.Exists(full)) continue;
                        var primary = task.TryGetProperty("isPrimary", out var p) && p.ValueKind == JsonValueKind.True;
                        if (primary) return full;
                        fallback ??= full;
                    }

                    if (fallback is not null) return fallback;
                }
            }
        }
        catch (Exception)
        {
            // Fall through to a folder scan.
        }

        return FindLikelyExe(folder, name);
    }

    // ---------------------------------------------------------------- EA, Ubisoft, Battle.net

    private static List<StoreGameCandidate> ScanUninstall(string source)
    {
        var found = new List<StoreGameCandidate>();

        var publisherWanted = source switch
        {
            "EA" => new[] { "Electronic Arts" },
            "Ubisoft Connect" => new[] { "Ubisoft" },
            "Battle.net" => new[] { "Blizzard" },
            _ => Array.Empty<string>(),
        };

        var sourceLabel = source == "EA" ? "EA" : source;

        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            RegistryKey? baseKey;
            try
            {
                baseKey = hive == Registry.LocalMachine
                    ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view)
                    : RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view);
            }
            catch (Exception)
            {
                continue;
            }

            using (baseKey)
            {
                using var uninstall = baseKey?.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                if (uninstall is null) continue;

                foreach (var subName in uninstall.GetSubKeyNames())
                {
                    try
                    {
                        using var key = uninstall.OpenSubKey(subName);
                        if (key is null) continue;

                        var name = key.GetValue("DisplayName") as string ?? "";
                        var publisher = key.GetValue("Publisher") as string ?? "";
                        if (name.Length == 0 || publisher.Length == 0) continue;
                        if (!publisherWanted.Any(p => publisher.Contains(p, StringComparison.OrdinalIgnoreCase))) continue;
                        if (SkipNames.Any(s => name.Equals(s, StringComparison.OrdinalIgnoreCase))) continue;
                        if (name.Contains("redistributable", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("update", StringComparison.OrdinalIgnoreCase) && name.Contains("ea", StringComparison.OrdinalIgnoreCase)) continue;

                        var folder = key.GetValue("InstallLocation") as string ?? "";
                        var icon = key.GetValue("DisplayIcon") as string ?? "";
                        var exe = "";

                        if (icon.Length > 0)
                        {
                            var candidate = icon.Split(',')[0].Trim().Trim('"');
                            if (File.Exists(candidate) && candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe = candidate;
                        }

                        if (folder.Length == 0 || !Directory.Exists(folder))
                        {
                            if (exe.Length > 0) folder = Path.GetDirectoryName(exe) ?? "";
                        }

                        if (folder.Length == 0 || !Directory.Exists(folder)) continue;

                        if (exe.Length == 0) exe = FindLikelyExe(folder, name) ?? "";

                        var size = 0L;
                        if (key.GetValue("EstimatedSize") is int kb) size = kb * 1024L;

                        found.Add(new StoreGameCandidate
                        {
                            Name = name,
                            Folder = folder,
                            Exe = exe,
                            Source = sourceLabel,
                            StoreId = subName,
                            InstallSizeBytes = size,
                            Version = key.GetValue("DisplayVersion") as string ?? "",
                        });
                    }
                    catch (Exception)
                    {
                        // One broken entry must not stop the scan.
                    }
                }
            }
        }

        return found;
    }

    // ---------------------------------------------------------------- Xbox folder

    private static List<StoreGameCandidate> ScanXboxFolder()
    {
        var found = new List<StoreGameCandidate>();
        var root = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\", "XboxGames");
        if (!Directory.Exists(root)) return found;

        foreach (var folder in Directory.GetDirectories(root))
        {
            var name = Path.GetFileName(folder);
            var content = Path.Combine(folder, "Content");
            var exe = FindLikelyExe(Directory.Exists(content) ? content : folder, name);
            if (exe is null) continue;

            found.Add(new StoreGameCandidate
            {
                Name = name.Replace('-', ' ').Trim(),
                Folder = folder,
                Exe = exe,
                Source = "Xbox",
                StoreId = name,
            });
        }

        return found;
    }

    // ---------------------------------------------------------------- helpers

    private static string? FindLikelyExe(string folder, string name)
    {
        try
        {
            var guess = GameScanner.GuessExe(folder, name);
            if (guess is not null) return guess;

            return GameScanner.ExeFiles(folder).FirstOrDefault();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? ReadRegistry(RegistryKey hive, string path, string value)
    {
        try
        {
            using var key = hive.OpenSubKey(path);
            return key?.GetValue(value) as string;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
