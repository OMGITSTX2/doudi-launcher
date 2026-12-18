using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

/// <summary>Shows both versions of each sync conflict and lets the user pick the copy to keep.</summary>
public partial class SyncConflictWindow : Window
{
    private readonly List<(SyncConflict Conflict, RadioButton Local, RadioButton Remote)> _rows = new();

    /// <summary>The chosen copy for each game id: true keeps the folder copy, false keeps this PC.</summary>
    public Dictionary<string, bool> Choices { get; } = new(StringComparer.OrdinalIgnoreCase);

    public SyncConflictWindow(IReadOnlyList<SyncConflict> conflicts)
    {
        InitializeComponent();
        var index = 0;

        foreach (var conflict in conflicts)
        {
            var local = conflict.Local;
            var remote = conflict.Remote;
            var key = local?.Id ?? remote?.Id ?? "";
            index++;

            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = local?.Name ?? remote?.Name ?? "Game",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Text.Primary"),
                Margin = new Thickness(0, 0, 0, 8),
            });

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var group = "conflict-" + index;
            var rbLocal = new RadioButton { Content = "Keep this PC", IsChecked = true, GroupName = group, FontWeight = FontWeights.SemiBold };
            var rbRemote = new RadioButton { Content = "Keep the sync folder", GroupName = group, FontWeight = FontWeights.SemiBold };

            var left = new StackPanel();
            left.Children.Add(rbLocal);
            left.Children.Add(SummaryText(local));
            Grid.SetColumn(left, 0);

            var right = new StackPanel();
            right.Children.Add(rbRemote);
            right.Children.Add(SummaryText(remote));
            Grid.SetColumn(right, 2);

            grid.Children.Add(left);
            grid.Children.Add(right);
            panel.Children.Add(grid);

            if (key.Length > 0) _rows.Add((conflict, rbLocal, rbRemote));

            ConflictsPanel.Children.Add(new Border
            {
                Background = (Brush)FindResource("Surface.Elevated"),
                BorderBrush = (Brush)FindResource("Border.Card"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 10),
                Child = panel,
            });
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private TextBlock SummaryText(GameEntry? game) => new()
    {
        Text = Summarize(game),
        FontSize = 12,
        Foreground = (Brush)FindResource("Text.Secondary"),
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 6, 4, 0),
        MaxWidth = 340,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    /// <summary>A short, readable summary of a game for the side-by-side comparison.</summary>
    public static string Summarize(GameEntry? game)
    {
        if (game is null) return "Missing on this side.";
        var lines = new List<string>
        {
            "Name: " + (string.IsNullOrWhiteSpace(game.Name) ? game.Id : game.Name),
            "Status: " + (string.IsNullOrWhiteSpace(game.CompletionStatus) ? "Not Played" : game.CompletionStatus) +
                (game.Favorite ? "  ·  Favorite" : ""),
            "Play time: " + (game.PlaytimeSeconds > 0 ? DisplayText.Playtime(game.PlaytimeSeconds) : "none"),
            "Last played: " + (game.LastPlayed is null ? "never" : game.LastPlayed.Value.ToString("d MMM yyyy HH:mm")),
            "Folder: " + (string.IsNullOrWhiteSpace(game.Folder) ? "not set" : game.Folder),
        };
        if (game.PlaytimeSeconds == 0 && game.PlayCount > 0) lines[2] = "Play time: launched " + game.PlayCount + " time(s)";
        if (!string.IsNullOrWhiteSpace(game.Description))
        {
            var text = game.Description.Trim();
            lines.Add("Description: " + (text.Length > 120 ? text[..120] + "…" : text));
        }
        if (game.Modified is not null) lines.Add("Saved: " + game.Modified.Value.ToString("d MMM yyyy HH:mm"));
        return string.Join("\n", lines);
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        Choices.Clear();
        foreach (var (conflict, _, remote) in _rows)
        {
            var id = conflict.Local?.Id ?? conflict.Remote?.Id ?? "";
            if (id.Length > 0) Choices[id] = remote.IsChecked == true;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
