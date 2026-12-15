using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Reads and writes Launcher\data\games.json.</summary>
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

    /// <summary>Returns null when there is no list yet (first run).</summary>
    public static List<GameEntry>? LoadGames()
    {
        try
        {
            if (!File.Exists(AppPaths.GamesPath)) return null;

            return JsonSerializer.Deserialize<List<GameEntry>>(File.ReadAllText(AppPaths.GamesPath), Options)
                   ?? new List<GameEntry>();
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static void SaveGames(IEnumerable<GameEntry> games)
    {
        Directory.CreateDirectory(AppPaths.DataDir);
        File.WriteAllText(AppPaths.GamesPath, JsonSerializer.Serialize(games.ToList(), Options));
    }

}
