using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>The backlog board: four columns (Now, Next, Later, Done) that hold any open game.</summary>
public static class BacklogBoardService
{
    public static readonly string[] Columns = { "Now", "Next", "Later", "Done" };

    /// <summary>The column of a game. A game without a column sits in Later until you move it.</summary>
    public static string ColumnFor(GameEntry game)
    {
        var value = (game.BacklogColumn ?? "").Trim();
        return Columns.FirstOrDefault(c => c.Equals(value, StringComparison.OrdinalIgnoreCase)) ?? "Later";
    }

    /// <summary>Moves a game to a column. Returns true when the column changed.</summary>
    public static bool Move(GameEntry game, string column)
    {
        var wanted = Columns.FirstOrDefault(c => c.Equals((column ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        if (wanted is null) return false;
        if (ColumnFor(game).Equals(wanted, StringComparison.OrdinalIgnoreCase) &&
            (game.BacklogColumn ?? "").Trim().Length > 0) return false;

        game.BacklogColumn = wanted;
        game.Modified = DateTime.Now;
        return true;
    }

    /// <summary>The games of each column, in the order they were given.</summary>
    public static Dictionary<string, List<GameEntry>> Buckets(IEnumerable<GameEntry> games)
    {
        var buckets = new Dictionary<string, List<GameEntry>>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in Columns) buckets[column] = new List<GameEntry>();

        foreach (var game in games)
        {
            if (game is null) continue;
            buckets[ColumnFor(game)].Add(game);
        }

        return buckets;
    }
}
