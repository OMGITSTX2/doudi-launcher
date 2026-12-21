using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>One command in the Ctrl+K palette.</summary>
public sealed record PaletteCommand(string Id, string Title, string Subtitle, string Keywords);

/// <summary>One row in the Ctrl+K palette: a game or a command.</summary>
public sealed record PaletteResult(GameEntry? Game, string CommandId, string Title, string Subtitle, string Kind, int Score = 0);

/// <summary>Pure search and ranking for the command palette.</summary>
public static class CommandSearch
{
    public static List<PaletteCommand> Commands(bool hasSelectedGame)
    {
        var list = new List<PaletteCommand>
        {
            new("add-game", "Add game", "Add a game folder", "new create folder"),
            new("import-games", "Import installed games", "Find games from Steam, Epic, GOG and more", "steam epic gog store scan"),
            new("health", "Library health", "Find missing files, duplicates and missing details", "check repair missing duplicate problems"),
            new("statistics", "Statistics", "Play time, sessions and charts", "stats charts playtime"),
            new("random", "Random game", "Pick a random game from the current view", "pick random"),
            new("fullscreen", "Fullscreen", "Open the full screen view", "tv controller"),
            new("play-next", "Play next", "Choose the next game from favorites, history and goals", "suggest queue backlog"),
            new("bulk-metadata", "Fill missing metadata", "Download metadata and artwork for many games", "bulk batch queue fill missing art"),
            new("repair-moved", "Find moved game folders", "Find games on another drive and repair their paths", "moved missing drive usb scan repair"),
            new("sync-now", "Sync library now", "Two-way sync with the sync folder", "merge cloud folder"),
            new("cloud-sync", "Cloud sync now", "Send and receive games with your PC and phones", "cloud phone android ios sync account"),
            new("check-updates", "Check for updates", "Look for a newer Doudi Launcher release", "version new download"),
            new("disk-cleanup", "Disk cleanup advisor", "Sort games by size, find old games and move a game folder to another drive", "space size old stale move drive disk cleanup"),
            new("steam-import", "Import Steam local data", "Read play time, achievements and artwork from local Steam files", "steam playtime achievements art local"),
            new("bulk-edit", "Bulk edit selected games", "Change status, favorite, genres, tags, collections and saves for many games", "batch multiple select edit status tags"),
            new("first-run", "Open setup guide", "Show the welcome guide for theme, stores and first games", "welcome wizard setup first run help"),
        };

        if (hasSelectedGame)
        {
            list.Add(new("play-selected", "Play selected game", "Start the selected game", "launch run start"));
            list.Add(new("edit-selected", "Edit selected game", "Change details, pictures, links and actions", "details metadata"));
            list.Add(new("metadata-selected", "Download metadata for selected game", "Look up Steam Store or IGDB", "steam igdb art"));
            list.Add(new("favorite-selected", "Toggle favorite for selected game", "Add or remove the selected game from favorites", "star"));
            list.Add(new("shortcut-selected", "Create desktop shortcut for selected game", "Make a shortcut on the desktop", "link desktop"));
            list.Add(new("folder-selected", "Open selected game folder", "Open the game folder in File Explorer", "explorer files"));
            list.Add(new("backup-saves-selected", "Back up saves for selected game", "Zip the save folder of the selected game", "save backup copy"));
            list.Add(new("open-save-folder-selected", "Open save folder of selected game", "Open the save folder that the launcher found", "save files"));
            list.Add(new("play-next-selected", "Play selected game with its active profile", "Start the selected game", "profile launch"));
            list.Add(new("journal-selected", "Open journal for selected game", "Dated notes with spoilers and search", "notes diary spoiler log"));
            list.Add(new("capture-selected", "Capture screenshot for selected game", "Save the screen to data\\screenshots", "screenshot capture screen f12"));
            list.Add(new("bulk-edit-selected", "Bulk edit selected game", "Change many games at once", "batch tags status"));
        }

        list.AddRange(new PaletteCommand[]
        {
            new("filter-all", "Filter: All games", "Clear the filters and show every game", "clear reset"),
            new("filter-favorites", "Filter: Favorites", "Show only favorite games", "star"),
            new("filter-recent", "Filter: Recently played", "Show games played in the last 30 days", "recent history"),
            new("filter-unplayed", "Filter: Unplayed", "Show games with no play time", "never"),
            new("filter-attention", "Filter: Needs attention", "Show missing games, exes and emulators", "missing broken"),
            new("filter-installed", "Filter: Installed", "Show games whose folder exists on this PC", "disk"),
            new("toggle-hidden", "Show or hide hidden games", "Toggle hidden games in all views", "hide unhide"),
            new("view-details", "View: Details", "Use the Details view", "details"),
            new("view-grid", "View: Grid", "Use the Grid view", "grid covers"),
            new("view-list", "View: List", "Use the List view", "list rows"),
            new("view-board", "View: Board", "Use the backlog board with Now, Next, Later and Done", "board backlog kanban columns"),
            new("show-filters", "Show or hide filters", "Open the filter panel", "filter search"),
            new("reload", "Reload library from disk", "Read games.json again", "refresh f5"),
            new("settings", "Settings", "Themes, startup, backup, sync and IGDB keys", "options preferences theme"),
        });

        return list;
    }

    public static List<PaletteResult> Search(string? query, IEnumerable<GameEntry> games, bool hasSelectedGame, int limit = 24)
    {
        var text = (query ?? "").Trim();
        var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.ToLowerInvariant())
            .ToArray();
        var lowerQuery = text.ToLowerInvariant();
        var results = new List<PaletteResult>();

        foreach (var command in Commands(hasSelectedGame))
        {
            var haystack = (command.Title + " " + command.Subtitle + " " + command.Keywords).ToLowerInvariant();
            if (tokens.Length > 0 && !tokens.All(t => haystack.Contains(t))) continue;

            var score = tokens.Length == 0 ? 500 : 300;
            if (tokens.Length > 0)
            {
                var title = command.Title.ToLowerInvariant();
                if (title.Equals(lowerQuery, StringComparison.OrdinalIgnoreCase)) score += 1000;
                else if (title.StartsWith(lowerQuery, StringComparison.OrdinalIgnoreCase)) score += 800;
                else if (title.Contains(lowerQuery, StringComparison.OrdinalIgnoreCase)) score += 600;
            }

            results.Add(new PaletteResult(null, command.Id, command.Title, command.Subtitle, "Command", score));
        }

        foreach (var game in games.Where(g => g is not null))
        {
            var parts = new List<string> { game.Name ?? "", game.SortingName ?? "", game.ExeName ?? "", game.SourceDisplay ?? "" };
            parts.AddRange(game.Genres);
            parts.AddRange(game.Tags);
            parts.AddRange(game.Collections);
            parts.AddRange(game.Developers);
            var haystack = string.Join(" ", parts).ToLowerInvariant();
            if (tokens.Length > 0 && !tokens.All(t => haystack.Contains(t))) continue;

            var score = tokens.Length == 0 ? 200 : 350;
            if (tokens.Length > 0)
            {
                var name = (game.Name ?? "").ToLowerInvariant();
                if (name.Equals(lowerQuery, StringComparison.OrdinalIgnoreCase)) score += 1100;
                else if (name.StartsWith(lowerQuery, StringComparison.OrdinalIgnoreCase)) score += 900;
                else if (name.Contains(lowerQuery, StringComparison.OrdinalIgnoreCase)) score += 700;
            }

            var subtitleParts = new List<string> { game.SourceDisplay ?? "" };
            if (!string.IsNullOrWhiteSpace(game.PrimaryMeta)) subtitleParts.Add(game.PrimaryMeta);
            if (game.PlaytimeSeconds > 0) subtitleParts.Add(game.PlaytimeDisplay ?? "");
            results.Add(new PaletteResult(game, "", game.Name ?? "", string.Join("  ·  ", subtitleParts), "Game", score));
        }

        return results
            .OrderByDescending(result => result.Score)
            .ThenBy(result => result.Kind == "Game" ? 1 : 0)
            .ThenBy(result => result.Title, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
    }
}
