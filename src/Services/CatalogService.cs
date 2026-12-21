using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>
/// Makes a tracker entry from an online catalog result (Steam Store or IGDB).
/// The entry has no folder and no exe: the game stays in the list to track it.
/// </summary>
public static class CatalogService
{
    /// <summary>Status of a new catalog game. The user changes it when they start or finish the game.</summary>
    public const string DefaultStatus = "Plan to Play";

    /// <summary>Makes a game id from the game name that no game in the library uses yet.</summary>
    public static string UniqueId(IEnumerable<GameEntry> existing, string name)
    {
        var baseId = string.IsNullOrWhiteSpace(name) ? "game" : PortScanner.MakeId(name);

        var taken = new HashSet<string>(
            (existing ?? Enumerable.Empty<GameEntry>()).Select(g => g?.Id ?? ""),
            StringComparer.OrdinalIgnoreCase);

        var id = baseId;
        var number = 2;
        while (taken.Contains(id))
        {
            id = baseId + "-" + number;
            number++;
        }

        return id;
    }

    /// <summary>Copies the catalog details into a new game with no folder or exe.</summary>
    public static GameEntry CreateEntry(string id, MetadataResult result)
    {
        var now = DateTime.Now;
        var game = new GameEntry
        {
            Id = id,
            Name = string.IsNullOrWhiteSpace(result.Name) ? "Game" : result.Name.Trim(),
            Description = (result.Description ?? "").Trim(),
            Genres = result.Genres.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Developers = result.Developers.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Publishers = result.Publishers.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Platforms = result.Platforms.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Tags = result.Tags.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            ReleaseDate = (result.ReleaseDate ?? "").Trim(),
            CriticScore = result.CriticScore,
            CommunityScore = result.CommunityScore,
            Source = result.Source ?? "",
            StoreId = result.Id ?? "",
            CompletionStatus = DefaultStatus,
            Added = now,
            Modified = now,
        };

        if (!string.IsNullOrWhiteSpace(result.Website))
            game.Links.Add(new LinkEntry { Name = "Website", Url = result.Website.Trim() });

        return game;
    }
}
