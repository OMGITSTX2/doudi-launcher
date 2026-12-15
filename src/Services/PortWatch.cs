using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace DoudiLauncher.Services;

/// <summary>
/// Reads the public PortWatch VI data file and finds the entry for a repo.
/// PortWatch writes the file every 3 hours. The launcher keeps it for one run only.
/// </summary>
public static class PortWatch
{
    private const string TrackerUrl = "https://portwatch-vi.xyz/data/tracker.json";

    private static readonly HttpClient Http = Create();
    private static List<PortWatchInfo>? _cache;

    private static HttpClient Create() => Net.Create(TimeSpan.FromSeconds(30));

    /// <summary>Null when PortWatch does not know the repo, or the site is unreachable.</summary>
    public static async Task<PortWatchInfo?> FindAsync(RepoLink link, CancellationToken token = default)
    {
        try
        {
            _cache ??= await LoadAsync(token);
        }
        catch (Exception)
        {
            return null;
        }

        return _cache.FirstOrDefault(entry =>
            string.Equals(entry.Repo, link.Slug, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<List<PortWatchInfo>> LoadAsync(CancellationToken token)
    {
        using var response = await Net.SendAsync(Http, TrackerUrl, HttpCompletionOption.ResponseContentRead, token);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var list = new List<PortWatchInfo>();

        foreach (var group in new[] { "efforts", "tools", "candidates", "flagged" })
        {
            if (!document.RootElement.TryGetProperty(group, out var entries) ||
                entries.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var entry in entries.EnumerateArray())
            {
                var repo = Text(entry, "repo");
                if (repo.Length == 0) continue;

                var game = entry.TryGetProperty("gta", out var gameValue) ? gameValue : default;

                list.Add(new PortWatchInfo(
                    Repo: repo,
                    Name: Text(entry, "name"),
                    Summary: Text(entry, "summary"),
                    Approach: Text(entry, "approach"),
                    Target: Text(entry, "target"),
                    Gpu: Texts(entry, "gpu"),
                    Milestones: Milestones(game),
                    Fps: Fps(game)));
            }
        }

        return list;
    }

    private static string Milestones(JsonElement game)
    {
        if (game.ValueKind != JsonValueKind.Object) return "";

        var steps = new List<string>();
        if (Flag(game, "loads")) steps.Add("exe runs");
        if (Flag(game, "boots")) steps.Add("first frame");
        if (Flag(game, "menu")) steps.Add("main menu");
        if (Flag(game, "world")) steps.Add("in the world");
        if (Flag(game, "playable")) steps.Add("playable");

        return string.Join(", ", steps);
    }

    private static bool Flag(JsonElement game, string name) =>
        game.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out var number) && number > 0;

    private static double? Fps(JsonElement game) =>
        game.ValueKind == JsonValueKind.Object && game.TryGetProperty("fps", out var value) &&
        value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var fps) && fps > 0
            ? fps
            : null;

    private static string Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static string[] Texts(JsonElement entry, string name)
    {
        if (!entry.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
            return Array.Empty<string>();

        return value.EnumerateArray()
            .Where(x => x.ValueKind == JsonValueKind.String)
            .Select(x => x.GetString() ?? "")
            .Where(x => x.Length > 0)
            .ToArray();
    }
}
