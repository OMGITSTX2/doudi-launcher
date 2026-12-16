using System.Text;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>
/// The text in the search box. Plain words match any text field. "Two words" matches a phrase.
/// field:value matches one field, -term leaves matches out, and is:favorite or is:missing
/// matches the state of a game. Every part must match.
/// </summary>
public sealed class SearchQuery
{
    private static readonly HashSet<string> Fields = new(StringComparer.OrdinalIgnoreCase)
    {
        "name", "folder", "exe", "notes", "note", "description", "desc",
        "developer", "developers", "dev", "publisher", "publishers", "pub",
        "genre", "genres", "tag", "tags", "category", "categories",
        "collection", "collections", "source", "status", "completion",
        "platform", "platforms", "series", "feature", "features",
        "region", "regions", "rating", "ratings", "year", "version", "is",
    };

    private readonly List<Func<GameEntry, bool>> _terms;

    private SearchQuery(List<Func<GameEntry, bool>> terms) => _terms = terms;

    public static SearchQuery Parse(string? text)
    {
        var terms = new List<Func<GameEntry, bool>>();

        foreach (var token in Tokenize(text ?? ""))
        {
            Func<GameEntry, bool>? test = token.Field.Length == 0
                ? g => GameFiltering.ContainsTerm(g, token.Value)
                : FieldTest(token.Field, token.Value);

            if (test is null)
            {
                // The field name is not known, or is:value has no meaning: search the token as plain text.
                var raw = token.Field + ":" + token.Value;
                var negate = token.Negate;
                terms.Add(negate
                    ? g => !GameFiltering.ContainsTerm(g, raw)
                    : g => GameFiltering.ContainsTerm(g, raw));
                continue;
            }

            var check = test;
            terms.Add(token.Negate ? g => !check(g) : check);
        }

        return new SearchQuery(terms);
    }

    public bool Matches(GameEntry game)
    {
        foreach (var term in _terms)
            if (!term(game)) return false;
        return true;
    }

    private static IEnumerable<Token> Tokenize(string text)
    {
        var index = 0;

        while (index < text.Length)
        {
            while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
            if (index >= text.Length) break;

            var negate = false;
            if (text[index] == '-' && index + 1 < text.Length && !char.IsWhiteSpace(text[index + 1]))
            {
                negate = true;
                index++;
            }

            var field = "";
            var start = index;
            var probe = index;
            while (probe < text.Length && (char.IsLetter(text[probe]) || text[probe] == '-' || text[probe] == '_')) probe++;

            if (probe > start && probe < text.Length && text[probe] == ':')
            {
                var candidate = text[start..probe];
                if (Fields.Contains(candidate))
                {
                    field = candidate.ToLowerInvariant();
                    index = probe + 1;
                }
            }

            var value = ReadValue(text, ref index);
            if (value.Length > 0) yield return new Token(negate, field, value);
        }
    }

    private static string ReadValue(string text, ref int index)
    {
        if (index >= text.Length) return "";

        if (text[index] == '"')
        {
            index++;
            var builder = new StringBuilder();

            while (index < text.Length && text[index] != '"')
            {
                builder.Append(text[index]);
                index++;
            }

            if (index < text.Length && text[index] == '"') index++;
            return builder.ToString().Trim();
        }

        var start = index;
        while (index < text.Length && !char.IsWhiteSpace(text[index])) index++;
        return text[start..index].Trim('"').Trim();
    }

    private static Func<GameEntry, bool>? FieldTest(string field, string value)
    {
        return field switch
        {
            "is" => IsTest(value),
            "name" => g => Contains(g.Name, value) || Contains(g.SortingName, value),
            "folder" => g => Contains(g.Folder, value),
            "exe" => g => Contains(g.Exe, value) || Contains(g.ExeName, value),
            "notes" or "note" => g => Contains(g.Notes, value),
            "description" or "desc" => g => Contains(g.Description, value),
            "developer" or "developers" or "dev" => ListTest(g => g.Developers, value),
            "publisher" or "publishers" or "pub" => ListTest(g => g.Publishers, value),
            "genre" or "genres" => ListTest(g => g.Genres, value),
            "tag" or "tags" => ListTest(g => g.Tags, value),
            "category" or "categories" => ListTest(g => g.Categories, value),
            "collection" or "collections" => ListTest(g => g.Collections, value),
            "platform" or "platforms" => ListTest(g => g.Platforms, value),
            "series" => ListTest(g => g.Series, value),
            "feature" or "features" => ListTest(g => g.Features, value),
            "region" or "regions" => ListTest(g => g.Regions, value),
            "rating" or "ratings" => ListTest(g => g.AgeRatings, value),
            "source" => g => Contains(g.SourceDisplay, value),
            "status" or "completion" => g => g.CompletionStatus.Equals(value, StringComparison.OrdinalIgnoreCase),
            "year" => g => MatchesYear(g.ReleaseDate, value),
            "version" => g => Contains(g.Version, value),
            _ => null,
        };
    }

    private static Func<GameEntry, bool>? IsTest(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "favorite" or "favourite" or "fav" => g => g.Favorite,
            "hidden" => g => g.Hidden,
            "missing" or "attention" => g => g.NeedsAttention,
            "unplayed" or "new" => g => g.PlaytimeSeconds <= 0 && g.PlayCount <= 0,
            "played" => g => g.PlaytimeSeconds > 0 || g.PlayCount > 0,
            "completed" or "complete" => g => g.CompletionStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase),
            "running" => g => g.IsRunning,
            "ready" or "playable" => g => g.CanPlay,
            "emulator" => g => g.HasEmulator,
            _ => null,
        };
    }

    private static Func<GameEntry, bool> ListTest(Func<GameEntry, List<string>> pick, string value) =>
        g => pick(g).Any(v => Contains(v, value));

    private static bool MatchesYear(string? releaseDate, string value)
    {
        if (string.IsNullOrWhiteSpace(releaseDate)) return false;
        if (!int.TryParse(value.Trim(), out var wanted)) return false;
        var digits = new string(releaseDate.Where(char.IsDigit).ToArray());
        return digits.Length >= 4 && int.TryParse(digits[..4], out var year) && year == wanted;
    }

    private static bool Contains(string? text, string value) =>
        !string.IsNullOrWhiteSpace(text) && text.Contains(value, StringComparison.OrdinalIgnoreCase);

    private readonly record struct Token(bool Negate, string Field, string Value);
}
