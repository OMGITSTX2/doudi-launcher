using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>The filter values chosen in the top bar.</summary>
public sealed class LibraryFilter
{
    public string Search { get; set; } = "";
    public string FilterKey { get; set; } = "All";
    public string Genre { get; set; } = "";
    public string Platform { get; set; } = "";
    public string Source { get; set; } = "";
    public string Completion { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Category { get; set; } = "";
    public string Collection { get; set; } = "";

    public bool IsDefault =>
        string.IsNullOrWhiteSpace(Search) &&
        FilterKey == "All" &&
        string.IsNullOrWhiteSpace(Genre) &&
        string.IsNullOrWhiteSpace(Platform) &&
        string.IsNullOrWhiteSpace(Source) &&
        string.IsNullOrWhiteSpace(Completion) &&
        string.IsNullOrWhiteSpace(Tag) &&
        string.IsNullOrWhiteSpace(Category) &&
        string.IsNullOrWhiteSpace(Collection);
}

/// <summary>Search, filter, sort and group the game library.</summary>
public static class GameFiltering
{
    public static readonly string[] FilterKeys =
    {
        "All", "Favorites", "Recently played", "Unplayed", "Played", "Running", "Completed", "Hidden", "No exe yet", "Needs attention", "Installed",
    };

    public static readonly string[] SortKeys =
    {
        "Name", "Last played", "Play time", "Size on disk", "Release date", "Date added", "User score", "Completion", "Developer", "Publisher", "Source",
    };

    public static readonly string[] GroupKeys =
    {
        "None", "Source", "Completion", "Genre", "Platform", "Favorite",
    };

    public static readonly string[] CompletionStatuses =
    {
        "Not Played", "Playing", "Played", "Completed", "Abandoned", "On Hold", "Plan to Play",
    };

    public static List<GameEntry> Apply(IEnumerable<GameEntry> games, AppSettings settings, LibraryFilter filter)
    {
        var query = SearchQuery.Parse(filter.Search);
        var list = games.Where(g => Matches(g, settings, filter, query)).ToList();
        Sort(list, settings.SortBy, settings.SortDescending);
        return list;
    }

    /// <summary>The filter that a saved preset or smart list describes.</summary>
    public static LibraryFilter FromPreset(FilterPresetEntry preset) => new()
    {
        Search = preset.Search ?? "",
        FilterKey = string.IsNullOrWhiteSpace(preset.FilterKey) ? "All" : preset.FilterKey,
        Genre = preset.Genre ?? "",
        Platform = preset.Platform ?? "",
        Source = preset.Source ?? "",
        Completion = preset.Completion ?? "",
        Tag = preset.Tag ?? "",
        Category = preset.Category ?? "",
        Collection = preset.Collection ?? "",
    };

    /// <summary>How many games a saved preset or smart list shows now, with the current settings.</summary>
    public static int CountForPreset(IEnumerable<GameEntry> games, AppSettings settings, FilterPresetEntry preset) =>
        Apply(games, settings, FromPreset(preset)).Count;

    public static bool Matches(GameEntry g, AppSettings settings, LibraryFilter filter) =>
        Matches(g, settings, filter, SearchQuery.Parse(filter.Search));

    private static bool Matches(GameEntry g, AppSettings settings, LibraryFilter filter, SearchQuery query)
    {
        // Hidden games stay out of the normal views until the user turns on Show hidden or picks the Hidden filter.
        var hiddenMode = filter.FilterKey.Equals("Hidden", StringComparison.OrdinalIgnoreCase);

        if (hiddenMode)
        {
            if (!g.Hidden) return false;
        }
        else if (g.Hidden && !settings.ShowHidden)
        {
            return false;
        }

        switch (filter.FilterKey)
        {
            case "Favorites":
                if (!g.Favorite) return false;
                break;
            case "Recently played":
                if (g.LastPlayed is null || g.LastPlayed.Value.Date < DateTime.Today.AddDays(-30)) return false;
                break;
            case "Unplayed":
                if (g.PlaytimeSeconds > 0 || g.PlayCount > 0) return false;
                break;
            case "Played":
                if (g.PlaytimeSeconds <= 0 && g.PlayCount <= 0) return false;
                break;
            case "Running":
                if (!g.IsRunning) return false;
                break;
            case "Completed":
                if (!g.CompletionStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)) return false;
                break;
            case "No exe yet":
                if (g.CanPlay) return false;
                break;
            case "Needs attention":
                if (!g.NeedsAttention) return false;
                break;
            case "Installed":
                if (!g.CanPlay && !Directory.Exists(g.Folder)) return false;
                break;
        }

        if (!HasValue(g.Genres, filter.Genre)) return false;
        if (!HasValue(g.Platforms, filter.Platform)) return false;
        if (!HasValue(g.Tags, filter.Tag)) return false;
        if (!HasValue(g.Categories, filter.Category)) return false;
        if (!HasValue(g.Collections, filter.Collection)) return false;

        if (!string.IsNullOrWhiteSpace(filter.Source) &&
            !g.SourceDisplay.Equals(filter.Source, StringComparison.OrdinalIgnoreCase)) return false;

        if (!string.IsNullOrWhiteSpace(filter.Completion) &&
            !g.CompletionStatus.Equals(filter.Completion, StringComparison.OrdinalIgnoreCase)) return false;

        return query.Matches(g);
    }

    private static bool HasValue(List<string> values, string wanted) =>
        string.IsNullOrWhiteSpace(wanted) || values.Any(v => v.Equals(wanted, StringComparison.OrdinalIgnoreCase));

    /// <summary>One plain word or phrase of the search box: any text field can match it.</summary>
    internal static bool ContainsTerm(GameEntry g, string term)
    {
        if (Contains(g.Name, term) || Contains(g.SortingName, term) || Contains(g.Folder, term) ||
            Contains(g.Exe, term) || Contains(g.Description, term) || Contains(g.Notes, term) ||
            Contains(g.ReleaseDate, term) || Contains(g.Version, term) || Contains(g.Source, term) ||
            Contains(g.CompletionStatus, term) || Contains(g.ExeName, term)) return true;

        if (g.Genres.Any(v => Contains(v, term)) || g.Developers.Any(v => Contains(v, term)) ||
            g.Publishers.Any(v => Contains(v, term)) || g.Platforms.Any(v => Contains(v, term)) ||
            g.Tags.Any(v => Contains(v, term)) || g.Categories.Any(v => Contains(v, term)) ||
            g.Collections.Any(v => Contains(v, term)) ||
            g.Features.Any(v => Contains(v, term)) || g.Series.Any(v => Contains(v, term)) ||
            g.Regions.Any(v => Contains(v, term)) || g.AgeRatings.Any(v => Contains(v, term)) ||
            g.Links.Any(v => Contains(v.Name, term) || Contains(v.Url, term)) ||
            g.Actions.Any(v => Contains(v.Name, term) || Contains(v.Path, term))) return true;

        return false;
    }

    private static bool Contains(string? text, string term) =>
        !string.IsNullOrWhiteSpace(text) && text.Contains(term, StringComparison.OrdinalIgnoreCase);

    public static void Sort(List<GameEntry> list, string sortBy, bool descending)
    {
        Comparison<GameEntry> comparison = sortBy switch
        {
            "Last played" => (a, b) => Compare(a.LastPlayed ?? DateTime.MinValue, b.LastPlayed ?? DateTime.MinValue),
            "Play time" => (a, b) => a.PlaytimeSeconds.CompareTo(b.PlaytimeSeconds),
            "Size on disk" => (a, b) => a.InstallSizeBytes.CompareTo(b.InstallSizeBytes),
            "Release date" => (a, b) => Compare(ParseDate(a.ReleaseDate), ParseDate(b.ReleaseDate)),
            "Date added" => (a, b) => Compare(a.Added ?? DateTime.MinValue, b.Added ?? DateTime.MinValue),
            "User score" => (a, b) => Compare(a.UserScore ?? -1, b.UserScore ?? -1),
            "Completion" => (a, b) => CompletionOrder(a.CompletionStatus).CompareTo(CompletionOrder(b.CompletionStatus)),
            "Developer" => (a, b) => string.Compare(First(a.Developers), First(b.Developers), StringComparison.OrdinalIgnoreCase),
            "Publisher" => (a, b) => string.Compare(First(a.Publishers), First(b.Publishers), StringComparison.OrdinalIgnoreCase),
            "Source" => (a, b) => string.Compare(a.SourceDisplay, b.SourceDisplay, StringComparison.OrdinalIgnoreCase),
            _ => (a, b) => string.Compare(a.SortingKey, b.SortingKey, StringComparison.OrdinalIgnoreCase),
        };

        list.Sort((a, b) =>
        {
            var result = comparison(a, b);
            if (result == 0 && !ReferenceEquals(a, b))
                result = string.Compare(a.SortingKey, b.SortingKey, StringComparison.OrdinalIgnoreCase);
            return descending ? -result : result;
        });
    }

    private static int Compare<T>(T a, T b) where T : IComparable<T> => a.CompareTo(b);

    private static DateTime ParseDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return DateTime.MinValue;
        if (DateTime.TryParse(text, out var date)) return date;
        if (text.Length >= 4 && int.TryParse(text[..4], out var year)) return new DateTime(Math.Clamp(year, 1, 9999), 1, 1);
        return DateTime.MinValue;
    }

    private static string First(List<string> values) => values.Count > 0 ? values[0] : "";

    private static int CompletionOrder(string? status)
    {
        var index = Array.FindIndex(CompletionStatuses, s => s.Equals(status, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? 99 : index;
    }

    public static string GroupKey(GameEntry game, string groupBy) => groupBy switch
    {
        "Source" => game.SourceDisplay,
        "Completion" => string.IsNullOrWhiteSpace(game.CompletionStatus) ? "Not Played" : game.CompletionStatus,
        "Genre" => game.Genres.Count > 0 ? game.Genres[0] : "No genre",
        "Platform" => game.Platforms.Count > 0 ? game.Platforms[0] : "PC",
        "Favorite" => game.Favorite ? "Favorites" : "Other games",
        _ => "",
    };

    public static List<string> AllValues(IEnumerable<GameEntry> games, Func<GameEntry, IEnumerable<string>> pick)
    {
        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games)
            foreach (var value in pick(game))
                if (!string.IsNullOrWhiteSpace(value)) values.Add(value);
        var list = values.ToList();
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }
}
