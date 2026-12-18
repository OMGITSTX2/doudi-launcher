using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class StatisticsWindow : Window
{
    public bool AddGameRequested { get; private set; }

    public StatisticsWindow(IEnumerable<GameEntry> games)
    {
        InitializeComponent();
        Build(games.ToList());
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Build(List<GameEntry> games)
    {
        EmptyBanner.Visibility = games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var ports = games.SelectMany(g => g.Ports).ToList();
        var totalPlaytime = games.Sum(g => g.PlaytimeSeconds) + ports.Sum(p => p.PlaytimeSeconds);
        var totalSessions = games.Sum(g => g.Sessions.Count);
        var favorites = games.Count(g => g.Favorite);
        var completed = games.Count(g => g.CompletionStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase));
        var hidden = games.Count(g => g.Hidden);
        var installSize = games.Sum(g => g.InstallSizeBytes);
        var savedSessions = games.SelectMany(g => g.Sessions).ToList();
        var longestSession = savedSessions.Count > 0 ? savedSessions.Max(s => Math.Max(0, s.Seconds)) : 0;
        var averageSession = savedSessions.Count > 0 ? savedSessions.Sum(s => Math.Max(0, s.Seconds)) / savedSessions.Count : 0;
        var launches = games.Sum(g => g.PlayCount) + ports.Sum(p => p.PlayCount);
        var serialized = games.All(g => g.Added is null)
            ? "No dates saved yet."
            : "Oldest game added " + DisplayText.When(games.Where(g => g.Added is not null).Min(g => g.Added!.Value)) +
              "  ·  Newest " + DisplayText.When(games.Where(g => g.Added is not null).Max(g => g.Added!.Value));

        SubtitleText.Text = serialized + (hidden > 0 ? "  ·  " + hidden + " hidden" : "");

        AddStat("Games", games.Count.ToString());
        AddStat("Favorites", favorites.ToString());
        AddStat("Completed", completed.ToString());
        AddStat("Total play time", totalPlaytime > 0 ? DisplayText.Playtime(totalPlaytime) : "0m");
        AddStat("Play sessions", totalSessions.ToString());
        AddStat("Ports", ports.Count.ToString());
        AddStat("Launches", launches.ToString());
        AddStat("Longest session", longestSession > 0 ? DisplayText.Playtime(longestSession) : "0m");
        AddStat("Average session", averageSession > 0 ? DisplayText.Playtime(averageSession) : "0m");
        if (installSize > 0) AddStat("Size on disk", DisplayText.Size(installSize));

        BuildActivity(games);

        // Most played games, with their ports added.
        var most = games
            .Select(g => (Game: g, Seconds: g.PlaytimeSeconds + g.Ports.Sum(p => p.PlaytimeSeconds),
                          Launches: g.PlayCount + g.Ports.Sum(p => p.PlayCount)))
            .Where(x => x.Seconds > 0)
            .OrderByDescending(x => x.Seconds)
            .Take(8)
            .ToList();

        if (most.Count == 0) AddEmpty(MostPanel, "No play time recorded yet. Start a game and it is counted here.");
        else
        {
            foreach (var item in most)
            {
                var right = DisplayText.Playtime(item.Seconds) +
                            (item.Launches > 0 ? "  ·  " + item.Launches + (item.Launches == 1 ? " launch" : " launches") : "");
                AddRow(MostPanel, item.Game.Name, right);
            }
        }

        // Recent activity: saved sessions first, then last-played games.
        var sessions = new List<(DateTime When, string Name, string What)>();
        foreach (var game in games)
        {
            foreach (var session in game.Sessions)
                sessions.Add((session.Start, game.Name, DisplayText.Playtime(session.Seconds)));
            foreach (var port in game.Ports)
                if (port.LastPlayed is not null && port.PlaytimeSeconds > 0)
                    sessions.Add((port.LastPlayed.Value, game.Name + " / " + port.Name, DisplayText.Playtime(port.PlaytimeSeconds)));
        }

        var recent = sessions.OrderByDescending(s => s.When).Take(10).ToList();

        if (recent.Count == 0)
        {
            var played = games.Where(g => g.LastPlayed is not null).OrderByDescending(g => g.LastPlayed).Take(8).ToList();
            if (played.Count == 0) AddEmpty(RecentPanel, "No games started yet.");
            else
                foreach (var game in played)
                    AddRow(RecentPanel, game.Name, DisplayText.When(game.LastPlayed!.Value));
        }
        else
        {
            foreach (var item in recent)
                AddRow(RecentPanel, item.Name, item.What + "  ·  " + DisplayText.When(item.When));
        }

        foreach (var status in GameFiltering.CompletionStatuses)
        {
            var count = games.Count(g => g.CompletionStatus.Equals(status, StringComparison.OrdinalIgnoreCase));
            AddRow(CompletionPanel, status, count.ToString());
        }

        BuildGoals(games);

        foreach (var group in games.GroupBy(g => g.SourceDisplay).OrderByDescending(g => g.Count()))
            AddRow(SourcePanel, group.Key, group.Count().ToString());

        if (games.Count == 0) AddEmpty(SourcePanel, "No games in the library yet.");

        var genres = games.SelectMany(g => g.Genres)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .GroupBy(s => s, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Take(10)
            .ToList();

        if (genres.Count == 0) AddEmpty(GenrePanel, "Add genres in Edit game or with Download metadata.");
        else
            foreach (var genre in genres) AddRow(GenrePanel, genre.Key, genre.Count().ToString());
    }

    /// <summary>Goals of the library: finish dates and weekly play goals, with progress bars.</summary>
    private void BuildGoals(List<GameEntry> games)
    {
        var today = DateTime.Today;
        var withGoals = games
            .Where(g => g.GoalFinishBy is not null || g.WeeklyGoalMinutes > 0)
            .OrderBy(g => g.GoalFinishBy ?? DateTime.MaxValue)
            .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (withGoals.Count == 0)
        {
            AddEmpty(GoalPanel, "No goals yet. Open Edit game and set a finish date or a weekly play goal.");
            return;
        }

        foreach (var game in withGoals)
        {
            var progress = PlayNextService.GoalProgress(game, today);
            var completed = game.CompletionStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase);
            var overdue = !completed && game.GoalFinishBy is not null && game.GoalFinishBy.Value.Date < today;

            var name = new TextBlock
            {
                Text = game.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Text.Primary"),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            GoalPanel.Children.Add(name);

            var state = new TextBlock
            {
                Text = progress,
                FontSize = 12,
                Foreground = (Brush)FindResource(completed ? "Status.Success" : overdue ? "Status.Danger" : "Text.Secondary"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0),
                MaxWidth = 320,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            GoalPanel.Children.Add(state);

            if (game.WeeklyGoalMinutes > 0)
            {
                var playedMinutes = PlayNextService.WeekSeconds(game, today) / 60.0;
                var bar = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = game.WeeklyGoalMinutes,
                    Value = Math.Min(game.WeeklyGoalMinutes, playedMinutes),
                    Height = 6,
                    Margin = new Thickness(0, 6, 0, 0),
                    MaxWidth = 320,
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                GoalPanel.Children.Add(bar);
            }

            GoalPanel.Children.Add(new Border { Height = 1, Background = (Brush)FindResource("Border.Divider"), Margin = new Thickness(0, 10, 0, 10) });
        }
    }

    /// <summary>One bar per day for the last 14 days, built from the saved sessions.</summary>
    private void BuildActivity(List<GameEntry> games)
    {
        ActivityChart.Children.Clear();
        ActivityChart.ColumnDefinitions.Clear();

        var today = DateTime.Today;
        var days = Enumerable.Range(0, 14).Select(i => today.AddDays(-13 + i)).ToList();
        var totals = days.ToDictionary(d => d, _ => 0L);
        var counts = days.ToDictionary(d => d, _ => 0);

        foreach (var game in games)
        {
            foreach (var session in game.Sessions)
            {
                var day = session.Start.Date;
                if (!totals.ContainsKey(day)) continue;
                totals[day] += Math.Max(0, session.Seconds);
                counts[day]++;
            }
        }

        var max = totals.Values.DefaultIfEmpty(0).Max();
        if (max == 0)
        {
            ActivityHint.Text = "No saved sessions in the last 14 days. Start and close a game to see daily play time here.";
        }
        else
        {
            var busiest = days.First(d => totals[d] == max);
            ActivityHint.Text = "Play time per day from saved sessions, last 14 days. Busiest day: " +
                                DisplayText.Playtime(max) + " on " + busiest.ToString("d MMM") + ".";
        }

        for (var i = 0; i < days.Count; i++)
        {
            ActivityChart.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var day = days[i];
            var seconds = totals[day];
            var column = new Grid { Margin = new Thickness(4, 0, 4, 0) };
            column.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            column.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var bar = new Border
            {
                Height = max <= 0 || seconds <= 0 ? 3 : Math.Max(6, 112.0 * seconds / max),
                CornerRadius = new CornerRadius(5),
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = (Brush)FindResource(seconds > 0 ? "Accent.Hero" : "Surface.Elevated"),
                Opacity = seconds > 0 ? 1.0 : 0.8,
                Margin = new Thickness(0, 0, 0, 6),
                ToolTip = day.ToString("ddd d MMM") + "  ·  " +
                          (seconds > 0
                              ? DisplayText.Playtime(seconds) + "  ·  " + counts[day] + (counts[day] == 1 ? " session" : " sessions")
                              : "No sessions"),
            };
            Grid.SetRow(bar, 0);
            column.Children.Add(bar);

            var labels = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            labels.Children.Add(new TextBlock
            {
                Text = day.ToString("ddd"),
                FontSize = 10,
                Foreground = (Brush)FindResource(day == today ? "Text.Primary" : "Text.Muted"),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            labels.Children.Add(new TextBlock
            {
                Text = day.Day.ToString(),
                FontSize = 11,
                FontWeight = day == today ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = (Brush)FindResource(day == today ? "Text.Primary" : "Text.Secondary"),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            Grid.SetRow(labels, 1);
            column.Children.Add(labels);

            Grid.SetColumn(column, i);
            ActivityChart.Children.Add(column);
        }
    }

    private void AddStat(string label, string value)
    {
        var valueText = new TextBlock
        {
            Text = value,
            FontFamily = (FontFamily)FindResource("Font.Display"),
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Primary"),
        };
        var labelText = new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = (Brush)FindResource("Text.Muted"),
            Margin = new Thickness(0, 2, 0, 0),
        };

        var stack = new StackPanel();
        stack.Children.Add(valueText);
        stack.Children.Add(labelText);

        var card = new Border
        {
            Style = (Style)FindResource("SectionCard"),
            Width = 168,
            Height = 92,
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 12, 12),
            Child = stack,
        };

        StatsPanel.Children.Add(card);
    }

    private void AddRow(StackPanel panel, string left, string right)
    {
        var leftText = new TextBlock
        {
            Text = left,
            FontSize = 13,
            Foreground = (Brush)FindResource("Text.Secondary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        var rightText = new TextBlock
        {
            Text = right,
            FontSize = 12,
            Foreground = (Brush)FindResource("Text.Muted"),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 170,
            TextAlignment = TextAlignment.Right,
        };

        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(leftText, 0);
        Grid.SetColumn(rightText, 1);
        grid.Children.Add(leftText);
        grid.Children.Add(rightText);
        panel.Children.Add(grid);
    }

    private void AddEmpty(StackPanel panel, string text)
    {
        panel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 12,
            Foreground = (Brush)FindResource("Text.Muted"),
            TextWrapping = TextWrapping.Wrap,
        });
    }

    private void AddGame_Click(object sender, RoutedEventArgs e)
    {
        AddGameRequested = true;
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
