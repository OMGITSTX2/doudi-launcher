using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>One suggestion from the Play next list.</summary>
public sealed record PlayNextEntry(GameEntry Game, int Score, string Reason, string Goal);

/// <summary>Ranking that helps choose the next game from favorites, play history and goals.</summary>
public static class PlayNextService
{
    private static readonly string[] ClosedStatuses = { "Completed", "Abandoned" };

    /// <summary>Monday 00:00 of the week that holds the date.</summary>
    public static DateTime WeekStart(DateTime today)
    {
        var offset = ((int)today.DayOfWeek + 6) % 7;
        return today.Date.AddDays(-offset);
    }

    /// <summary>Play time this week in seconds, from the saved sessions.</summary>
    public static long WeekSeconds(GameEntry game, DateTime today)
    {
        var start = WeekStart(today);
        var end = start.AddDays(7);
        return game.Sessions
            .Where(s => s.Start >= start && s.Start < end)
            .Sum(s => Math.Max(0, s.Seconds));
    }

    /// <summary>True when the game is finished or given up, so it is not suggested.</summary>
    public static bool IsClosed(GameEntry game) =>
        ClosedStatuses.Any(s => game.CompletionStatus.Equals(s, StringComparison.OrdinalIgnoreCase));

    /// <summary>A short line about the goal, or empty when the game has no goal. A goal is done when the game is completed.</summary>
    public static string GoalProgress(GameEntry game, DateTime today)
    {
        var parts = new List<string>();
        var completed = game.CompletionStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase);

        if (game.GoalFinishBy is not null)
        {
            var date = game.GoalFinishBy.Value.Date;
            if (completed) parts.Add("Goal done");
            else
            {
                var days = (date - today.Date).Days;
                if (days < 0) parts.Add("Goal overdue by " + (-days) + (days == -1 ? " day" : " days"));
                else if (days == 0) parts.Add("Goal finishes today");
                else parts.Add("Finish by " + date.ToString("d MMM") + " · " + days + (days == 1 ? " day left" : " days left"));
            }
        }

        if (game.WeeklyGoalMinutes > 0)
        {
            var played = WeekSeconds(game, today) / 60;
            if (completed) parts.Add("Weekly goal met");
            else if (played >= game.WeeklyGoalMinutes) parts.Add("Weekly goal met: " + played + "m of " + game.WeeklyGoalMinutes + "m");
            else parts.Add("Weekly goal: " + played + "m of " + game.WeeklyGoalMinutes + "m");
        }

        return string.Join("  ·  ", parts);
    }

    /// <summary>An open finish-date goal that is due soon or late, for ranking and warnings.</summary>
    public static bool GoalDueSoon(GameEntry game, DateTime today, out string reason, int withinDays = 30)
    {
        reason = "";
        if (game.GoalFinishBy is null || IsClosed(game)) return false;

        var days = (game.GoalFinishBy.Value.Date - today.Date).Days;
        if (days < 0)
        {
            reason = "Goal is overdue by " + (-days) + (days == -1 ? " day" : " days");
            return true;
        }

        if (days <= withinDays) reason = "Goal is due in " + days + (days == 1 ? " day" : " days");
        return false;
    }

    /// <summary>Ranked games to play next. Closed, hidden and unplayable games are left out.</summary>
    public static List<PlayNextEntry> Rank(IEnumerable<GameEntry> games, DateTime today, int limit = 12)
    {
        var list = new List<PlayNextEntry>();

        foreach (var game in games)
        {
            if (game is null || game.Hidden || IsClosed(game)) continue;

            var score = 0;
            var reasons = new List<string>();

            if (game.Favorite) { score += 40; reasons.Add("Favorite"); }

            var status = game.CompletionStatus;
            if (status.Equals("Playing", StringComparison.OrdinalIgnoreCase)) { score += 15; reasons.Add("In progress"); }
            else if (game.PlaytimeSeconds <= 0 && game.PlayCount <= 0) { score += 25; reasons.Add("Not played yet"); }

            if (game.LastPlayed is { } last)
            {
                var days = (today.Date - last.Date).Days;
                if (days >= 0 && days <= 6) { score += 35; reasons.Add(days == 0 ? "Played today" : "Played " + days + (days == 1 ? " day ago" : " days ago")); }
                else if (days <= 30) { score += 22; reasons.Add("Played " + days + " days ago"); }
                else if (days > 90) { score += 10; reasons.Add("Not played in " + (days / 30) + " months"); }
            }

            var overdue = GoalDueSoon(game, today, out var goalReason);
            if (overdue) { score += 60; reasons.Insert(0, goalReason); }

            if (game.GoalFinishBy is not null && !overdue && goalReason.Length > 0) { score += 45; reasons.Insert(0, goalReason); }

            if (game.WeeklyGoalMinutes > 0 && WeekSeconds(game, today) < game.WeeklyGoalMinutes * 60L)
            {
                score += 20;
                reasons.Add("Weekly goal not met yet");
            }

            var reason = reasons.Count > 0 ? string.Join("  ·  ", reasons.Take(2)) : "In your library";
            list.Add(new PlayNextEntry(game, score, reason, GoalProgress(game, today)));
        }

        return list
            .OrderByDescending(entry => entry.Score)
            .ThenByDescending(entry => entry.Game.LastPlayed ?? DateTime.MinValue)
            .ThenBy(entry => entry.Game.SortingKey, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
    }
}
