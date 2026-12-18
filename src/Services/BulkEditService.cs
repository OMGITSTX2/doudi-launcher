using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>What a bulk edit changes. "Keep" leaves that field alone.</summary>
public sealed record BulkEditOptions(
    string Status = "Keep",
    string Favorite = "Keep",
    string AddGenre = "",
    string AddTags = "",
    string AddCollection = "",
    bool BackupSaves = false);

public sealed record BulkEditResult(int Changed, int Backups, int Skipped);

/// <summary>Applies one bulk edit to many games at once.</summary>
public static class BulkEditService
{
    public static BulkEditResult Apply(IEnumerable<GameEntry> games, BulkEditOptions options, DateTime? now = null)
    {
        var when = now ?? DateTime.Now;
        var changed = 0;
        var backups = 0;
        var skipped = 0;

        foreach (var game in games)
        {
            if (game is null) continue;
            if (ApplyTo(game, options, when)) changed++;
            if (options.BackupSaves)
            {
                if (SaveGameService.Backup(game) is not null) backups++;
                else skipped++;
            }
        }

        return new BulkEditResult(changed, backups, skipped);
    }

    /// <summary>Changes one game. Returns true when something changed.</summary>
    public static bool ApplyTo(GameEntry game, BulkEditOptions options, DateTime now)
    {
        var before = (game.CompletionStatus, game.Favorite, game.Genres.Count, game.Tags.Count, game.Collections.Count);

        if (!string.IsNullOrWhiteSpace(options.Status) && !options.Status.Equals("Keep", StringComparison.OrdinalIgnoreCase))
            game.CompletionStatus = options.Status.Trim();

        if (options.Favorite.Equals("Add", StringComparison.OrdinalIgnoreCase)) game.Favorite = true;
        else if (options.Favorite.Equals("Remove", StringComparison.OrdinalIgnoreCase)) game.Favorite = false;

        AddValues(game.Genres, options.AddGenre);
        AddValues(game.Tags, options.AddTags);
        AddValues(game.Collections, options.AddCollection);

        var changed = before != (game.CompletionStatus, game.Favorite, game.Genres.Count, game.Tags.Count, game.Collections.Count);
        if (changed)
        {
            game.Modified = now;
            game.NotifyLibraryChanged();
        }

        return changed;
    }

    /// <summary>Splits a comma or semicolon list into clean values.</summary>
    public static List<string> SplitValues(string? text) =>
        (text ?? "")
            .Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(v => v.Trim())
            .Where(v => v.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static void AddValues(List<string> target, string? text)
    {
        foreach (var value in SplitValues(text))
        {
            if (!target.Any(existing => existing.Equals(value, StringComparison.OrdinalIgnoreCase)))
                target.Add(value);
        }
    }
}
