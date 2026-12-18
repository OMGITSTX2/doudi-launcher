using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Per-game journal notes: add, remove and search them.</summary>
public static class JournalService
{
    public const int MaxEntries = 500;

    /// <summary>Adds a note at the top of the journal. Empty text is ignored.</summary>
    public static JournalEntry? Add(GameEntry game, string? text, bool spoiler, DateTime? when = null)
    {
        var clean = (text ?? "").Trim();
        if (clean.Length == 0) return null;

        var now = when ?? DateTime.Now;
        var entry = new JournalEntry { Date = now, Text = clean, Spoiler = spoiler };
        game.Journal ??= new List<JournalEntry>();
        game.Journal.Insert(0, entry);
        if (game.Journal.Count > MaxEntries) game.Journal.RemoveRange(MaxEntries, game.Journal.Count - MaxEntries);
        game.Modified = now;
        return entry;
    }

    public static bool Delete(GameEntry game, JournalEntry entry)
    {
        if (game.Journal is null || entry is null) return false;
        var removed = game.Journal.Remove(entry);
        if (removed) game.Modified = DateTime.Now;
        return removed;
    }

    /// <summary>Entries that match the search text. An empty search returns every entry.</summary>
    public static List<JournalEntry> Filter(IEnumerable<JournalEntry>? entries, string? query)
    {
        var list = (entries ?? Enumerable.Empty<JournalEntry>()).Where(e => e is not null).ToList();
        var text = (query ?? "").Trim();
        if (text.Length == 0) return list;
        return list.Where(e => (e.Text ?? "").Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
    }
}
