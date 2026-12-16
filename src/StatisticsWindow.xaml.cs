using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class StatisticsWindow : Window
{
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
        var ports = games.SelectMany(g => g.Ports).ToList();
        var totalPlaytime = games.Sum(g => g.PlaytimeSeconds) + ports.Sum(p => p.PlaytimeSeconds);
        var totalSessions = games.Sum(g => g.Sessions.Count);
        var favorites = games.Count(g => g.Favorite);
        var completed = games.Count(g => g.CompletionStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase));
        var hidden = games.Count(g => g.Hidden);
        var installSize = games.Sum(g => g.InstallSizeBytes);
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
        if (installSize > 0) AddStat("Size on disk", DisplayText.Size(installSize));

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

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
