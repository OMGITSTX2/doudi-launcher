using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace DoudiLauncher.Services;

/// <summary>
/// Built-in and user colour themes. A user theme is a JSON file in data\themes:
/// { "Base": "Dark", "Colors": { "Accent.Hero": "#FF7A45" } }.
/// The app changes the colour of the brushes it already uses, so the window updates at once.
/// </summary>
public static class ThemeService
{
    public sealed record ThemePalette(string Name, Dictionary<string, string> Colors);

    private static readonly Dictionary<string, string[]> ThemeGradients = new();

    public static readonly string[] BuiltInThemes = { "Dark", "Midnight", "Light", "Forest", "Ocean", "Rose", "Auto" };

    public static List<string> AvailableThemes()
    {
        var names = BuiltInThemes.ToList();

        try
        {
            if (Directory.Exists(AppPaths.ThemesDir))
            {
                foreach (var file in Directory.GetFiles(AppPaths.ThemesDir, "*.json"))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (!names.Contains(name, StringComparer.OrdinalIgnoreCase)) names.Add(name);
                }
            }
        }
        catch (Exception)
        {
            // A theme folder that cannot be read must not stop the app.
        }

        return names;
    }

    /// <summary>Applies a built-in theme name or a user theme file name.</summary>
    public static string Apply(string? themeName)
    {
        var want = string.IsNullOrWhiteSpace(themeName) ? "Dark" : themeName.Trim();
        var palette = PaletteFor(want);
        ApplyPalette(palette);
        return palette.Name;
    }

    private static ThemePalette PaletteFor(string name)
    {
        var builtIn = name.Equals("Dark", StringComparison.OrdinalIgnoreCase) ? "Dark"
            : name.Equals("Midnight", StringComparison.OrdinalIgnoreCase) ? "Midnight"
            : name.Equals("Light", StringComparison.OrdinalIgnoreCase) ? "Light"
            : name.Equals("Forest", StringComparison.OrdinalIgnoreCase) ? "Forest"
            : name.Equals("Ocean", StringComparison.OrdinalIgnoreCase) ? "Ocean"
            : name.Equals("Rose", StringComparison.OrdinalIgnoreCase) ? "Rose"
            : name.Equals("Auto", StringComparison.OrdinalIgnoreCase) ? ResolveAutoTheme()
            : "";

        if (builtIn.Length > 0)
        {
            var paletteName = name.Equals("Auto", StringComparison.OrdinalIgnoreCase) ? "Auto" : builtIn;
            return new ThemePalette(paletteName, BuiltIn(builtIn));
        }

        var file = Path.Combine(AppPaths.ThemesDir, name + ".json");
        if (File.Exists(file))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file));
                var root = document.RootElement;
                var baseName = "Dark";
                var colors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var gradients = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

                foreach (var property in root.EnumerateObject())
                {
                    if (property.Name.Equals("Colors", StringComparison.OrdinalIgnoreCase) &&
                        property.Value.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var color in property.Value.EnumerateObject())
                            if (color.Value.ValueKind == JsonValueKind.String)
                                colors[color.Name] = color.Value.GetString() ?? "";
                    }
                    else if (property.Name.Equals("HeroScrim", StringComparison.OrdinalIgnoreCase) &&
                             property.Value.ValueKind == JsonValueKind.Array)
                    {
                        var stops = property.Value.EnumerateArray()
                            .Where(x => x.ValueKind == JsonValueKind.String)
                            .Select(x => x.GetString() ?? "")
                            .Where(x => x.Length > 0)
                            .ToArray();
                        if (stops.Length >= 5) gradients["HeroScrim"] = stops;
                    }
                    else if (property.Name.Equals("Base", StringComparison.OrdinalIgnoreCase) &&
                             property.Value.ValueKind == JsonValueKind.String)
                    {
                        baseName = property.Value.GetString() ?? "Dark";
                    }
                    else if (property.Value.ValueKind == JsonValueKind.String)
                    {
                        colors[property.Name] = property.Value.GetString() ?? "";
                    }
                }

                var merged = BuiltIn(baseName.Equals("Light", StringComparison.OrdinalIgnoreCase) ? "Light" :
                    baseName.Equals("Midnight", StringComparison.OrdinalIgnoreCase) ? "Midnight" :
                    baseName.Equals("Forest", StringComparison.OrdinalIgnoreCase) ? "Forest" :
                    baseName.Equals("Ocean", StringComparison.OrdinalIgnoreCase) ? "Ocean" :
                    baseName.Equals("Rose", StringComparison.OrdinalIgnoreCase) ? "Rose" : "Dark");

                foreach (var pair in colors)
                    merged[pair.Key] = pair.Value;

                if (gradients.TryGetValue("HeroScrim", out var scrim))
                    ThemeGradients[Path.GetFileNameWithoutExtension(file)] = scrim;

                return new ThemePalette(Path.GetFileNameWithoutExtension(file), merged);
            }
            catch (Exception ex)
            {
                App.Log(ex, "theme: could not read " + name);
            }
        }

        return new ThemePalette("Dark", BuiltIn("Dark"));
    }

    /// <summary>Auto follows the Windows app mode: Light when Windows uses light mode, else Dark.</summary>
    private static string ResolveAutoTheme()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value) return value == 0 ? "Dark" : "Light";
            if (key?.GetValue("AppsUseLightTheme") is long longValue) return longValue == 0 ? "Dark" : "Light";
        }
        catch (Exception)
        {
            // Registry access can fail on a locked-down PC.
        }

        return "Dark";
    }

    private static Dictionary<string, string> BuiltIn(string name)
    {
        var dark = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Surface.Window"] = "#101014",
            ["Surface.Sidebar"] = "#121216",
            ["Surface.Card"] = "#1C1C21",
            ["Surface.CardHover"] = "#202026",
            ["Surface.Elevated"] = "#2A2A30",
            ["Surface.Input"] = "#16161A",
            ["Surface.Hero"] = "#101014",
            ["Border.Card"] = "#26262C",
            ["Border.CardHover"] = "#38383F",
            ["Border.Divider"] = "#222227",
            ["Text.Primary"] = "#FFFFFF",
            ["Text.Secondary"] = "#C7C7CF",
            ["Text.Muted"] = "#A3A3AD",
            ["Text.OnHero"] = "#0B0B0E",
            ["Text.OnAccent"] = "#FFFFFF",
            ["Text.Hero"] = "#FFFFFF",
            ["Text.HeroMuted"] = "#C7C7CF",
            ["Accent.Hero"] = "#26BBFF",
            ["Accent.Blue"] = "#0F7BD8",
            ["Accent.Soft"] = "#12324A",
            ["Accent.Stop"] = "#E5484D",
            ["Status.Success"] = "#4ADE80",
            ["Status.Warning"] = "#F0C850",
            ["Status.Danger"] = "#F87171",
            ["Status.Idle"] = "#A3A3AD",
            ["Scrim.Overlay"] = "#CC101014",
            ["HeroScrimBase"] = "#101014",
        };

        if (name == "Midnight")
        {
            dark["Surface.Window"] = "#0B1020";
            dark["Surface.Sidebar"] = "#0D1326";
            dark["Surface.Card"] = "#151E35";
            dark["Surface.CardHover"] = "#1A263F";
            dark["Surface.Elevated"] = "#22304D";
            dark["Surface.Input"] = "#10182C";
            dark["Surface.Hero"] = "#0B1020";
            dark["Border.Card"] = "#22304D";
            dark["Border.CardHover"] = "#3A507A";
            dark["Border.Divider"] = "#1C2942";
            dark["Text.Primary"] = "#F5F8FF";
            dark["Text.Secondary"] = "#C4D0E8";
            dark["Text.Muted"] = "#91A2C4";
            dark["Accent.Hero"] = "#6EA8FF";
            dark["Accent.Blue"] = "#3B6FD8";
            dark["Accent.Soft"] = "#182B5A";
            dark["Text.OnHero"] = "#08101F";
            dark["Scrim.Overlay"] = "#CC0B1020";
            dark["HeroScrimBase"] = "#0B1020";
        }
        else if (name == "Light")
        {
            dark["Surface.Window"] = "#EEF1F6";
            dark["Surface.Sidebar"] = "#E4E9F2";
            dark["Surface.Card"] = "#FFFFFF";
            dark["Surface.CardHover"] = "#F5F8FD";
            dark["Surface.Elevated"] = "#DFE6F1";
            dark["Surface.Input"] = "#FFFFFF";
            dark["Surface.Hero"] = "#151A24";
            dark["Border.Card"] = "#CDD6E4";
            dark["Border.CardHover"] = "#AAB9D0";
            dark["Border.Divider"] = "#D2DAE7";
            dark["Text.Primary"] = "#151A24";
            dark["Text.Secondary"] = "#3D475A";
            dark["Text.Muted"] = "#637089";
            dark["Accent.Hero"] = "#0F7BD8";
            dark["Accent.Blue"] = "#0B5FB0";
            dark["Accent.Soft"] = "#D6E7F8";
            dark["Text.OnHero"] = "#FFFFFF";
            dark["Text.OnAccent"] = "#FFFFFF";
            dark["Text.Hero"] = "#FFFFFF";
            dark["Text.HeroMuted"] = "#D2D8E6";
            dark["Status.Success"] = "#1B8A4B";
            dark["Status.Warning"] = "#9A6B00";
            dark["Status.Danger"] = "#C7383D";
            dark["Status.Idle"] = "#637089";
            dark["Scrim.Overlay"] = "#CC151A24";
            dark["HeroScrimBase"] = "#0D1118";
        }
        else if (name == "Forest")
        {
            dark["Surface.Window"] = "#0D1411";
            dark["Surface.Sidebar"] = "#101813";
            dark["Surface.Card"] = "#17221C";
            dark["Surface.CardHover"] = "#1C2A22";
            dark["Surface.Elevated"] = "#23342A";
            dark["Surface.Input"] = "#121B16";
            dark["Surface.Hero"] = "#0D1411";
            dark["Border.Card"] = "#24362C";
            dark["Border.CardHover"] = "#3A5445";
            dark["Border.Divider"] = "#1D2C23";
            dark["Text.Primary"] = "#F4FBF6";
            dark["Text.Secondary"] = "#C3D8CA";
            dark["Text.Muted"] = "#8FAD9B";
            dark["Accent.Hero"] = "#4FD1A1";
            dark["Accent.Blue"] = "#1F8A66";
            dark["Accent.Soft"] = "#143A2C";
            dark["Text.OnHero"] = "#07130E";
            dark["Scrim.Overlay"] = "#CC0D1411";
            dark["HeroScrimBase"] = "#0D1411";
        }
        else if (name == "Ocean")
        {
            dark["Surface.Window"] = "#0A151B";
            dark["Surface.Sidebar"] = "#0C1920";
            dark["Surface.Card"] = "#14242D";
            dark["Surface.CardHover"] = "#192D38";
            dark["Surface.Elevated"] = "#233C4A";
            dark["Surface.Input"] = "#0F1E26";
            dark["Surface.Hero"] = "#0A151B";
            dark["Border.Card"] = "#213A47";
            dark["Border.CardHover"] = "#36596B";
            dark["Border.Divider"] = "#1B2F3B";
            dark["Text.Primary"] = "#F5FCFF";
            dark["Text.Secondary"] = "#C2D9E3";
            dark["Text.Muted"] = "#8FAAB8";
            dark["Accent.Hero"] = "#4FD3E8";
            dark["Accent.Blue"] = "#1C86A8";
            dark["Accent.Soft"] = "#123D4A";
            dark["Text.OnHero"] = "#061116";
            dark["Scrim.Overlay"] = "#CC0A151B";
            dark["HeroScrimBase"] = "#0A151B";
        }
        else if (name == "Rose")
        {
            dark["Surface.Window"] = "#160E15";
            dark["Surface.Sidebar"] = "#1A1019";
            dark["Surface.Card"] = "#241722";
            dark["Surface.CardHover"] = "#2C1D2A";
            dark["Surface.Elevated"] = "#3A2537";
            dark["Surface.Input"] = "#1B101B";
            dark["Surface.Hero"] = "#160E15";
            dark["Border.Card"] = "#3A2537";
            dark["Border.CardHover"] = "#59395A";
            dark["Border.Divider"] = "#2C1B2C";
            dark["Text.Primary"] = "#FFF7FC";
            dark["Text.Secondary"] = "#E3C9D9";
            dark["Text.Muted"] = "#B496AA";
            dark["Accent.Hero"] = "#FF7AB8";
            dark["Accent.Blue"] = "#B8447E";
            dark["Accent.Soft"] = "#4A1E35";
            dark["Text.OnHero"] = "#1A0812";
            dark["Scrim.Overlay"] = "#CC160E15";
            dark["HeroScrimBase"] = "#160E15";
        }

        return dark;
    }

    private static void ApplyPalette(ThemePalette palette)
    {
        var app = Application.Current;
        if (app is null) return;

        foreach (var pair in palette.Colors)
        {
            if (pair.Key.Equals("HeroScrimBase", StringComparison.OrdinalIgnoreCase)) continue;
            if (!TryParseColor(pair.Value, out var color)) continue;
            SetBrushColor(app, pair.Key, color);
        }

        // The hero wash follows the window colour unless a custom theme sets its own stops.
        // Light themes keep a dark wash here because the hero text stays light.
        var baseHex = palette.Colors.TryGetValue("HeroScrimBase", out var scrimBase)
            ? scrimBase
            : palette.Colors.TryGetValue("Surface.Window", out var heroHex) ? heroHex : "#101014";
        if (TryParseColor(baseHex, out var hero))
        {
            SetHeroScrim(app, hero, ThemeGradients.TryGetValue(palette.Name, out var customStops) ? customStops : null);
        }
    }

    private static void SetBrushColor(Application app, string key, Color color)
    {
        // Brushes that live in the application resource dictionary are frozen, so the colour
        // cannot be changed in place. A new brush is put in the dictionary instead; every
        // control uses a dynamic resource, so the window changes at once.
        var replacement = new SolidColorBrush(color);
        replacement.Freeze();
        SetResource(app, key, replacement);
    }

    private static void SetResource(Application app, string key, object value)
    {
        foreach (var dictionary in app.Resources.MergedDictionaries)
        {
            if (dictionary.Contains(key))
            {
                dictionary[key] = value;
                return;
            }
        }

        app.Resources[key] = value;
    }

    private static void SetHeroScrim(Application app, Color baseColor, string[]? customStops)
    {
        var colors = customStops is { Length: >= 5 }
            ? customStops.Take(5).Select(s => TryParseColor(s, out var c) ? c : baseColor).ToArray()
            : new[]
            {
                WithAlpha(baseColor, 0xF5),
                WithAlpha(baseColor, 0xE6),
                WithAlpha(baseColor, 0x8C),
                WithAlpha(baseColor, 0x26),
                WithAlpha(baseColor, 0x00),
            };

        var stops = new GradientStopCollection
        {
            new(colors[0], 0),
            new(colors[1], 0.3),
            new(colors[2], 0.55),
            new(colors[3], 0.8),
            new(colors[4], 1),
        };

        var brush = new LinearGradientBrush(stops, new Point(0, 1), new Point(0.85, 0.05));
        brush.Freeze();
        SetResource(app, "HeroScrim", brush);
    }

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static bool TryParseColor(string text, out Color color)
    {
        try
        {
            if (ColorConverter.ConvertFromString(text) is Color parsed)
            {
                color = parsed;
                return true;
            }
        }
        catch (Exception)
        {
            // Not a colour.
        }

        color = Colors.Transparent;
        return false;
    }
}
