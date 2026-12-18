using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class PlayNextWindow : Window
{
    /// <summary>The game the user chose to play.</summary>
    public GameEntry? ChosenGame { get; private set; }

    /// <summary>The game the user wants to see in the library.</summary>
    public GameEntry? ShowGame { get; private set; }

    public PlayNextWindow(IEnumerable<GameEntry> games, DateTime today)
    {
        InitializeComponent();
        Build(PlayNextService.Rank(games, today, 20));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Build(List<PlayNextEntry> entries)
    {
        ListPanel.Children.Clear();

        if (entries.Count == 0)
        {
            StatusText.Text = "No open games to suggest. Add a game or mark a few as not completed.";
            ListPanel.Children.Add(new TextBlock
            {
                Text = "Nothing to suggest yet. Add games to the library or change a completed game back to Playing.",
                FontSize = 13,
                Foreground = (Brush)FindResource("Text.Muted"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 10, 10, 10),
                MaxWidth = 560,
                HorizontalAlignment = HorizontalAlignment.Left,
            });
            return;
        }

        StatusText.Text = entries.Count == 1 ? "1 game to play next" : entries.Count + " games to play next";

        for (var i = 0; i < entries.Count; i++)
            ListPanel.Children.Add(BuildRow(i + 1, entries[i]));
    }

    private Border BuildRow(int rank, PlayNextEntry entry)
    {
        var game = entry.Game;
        var border = new Border
        {
            Background = (Brush)FindResource("Surface.Card"),
            BorderBrush = (Brush)FindResource("Border.Card"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
            Margin = new Thickness(4, 3, 4, 3),
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var rankText = new TextBlock
        {
            Text = rank.ToString(),
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Muted"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(rankText, 0);
        grid.Children.Add(rankText);

        var cover = new Border
        {
            Width = 44,
            Height = 60,
            CornerRadius = new CornerRadius(6),
            Background = (Brush)FindResource("Surface.Card"),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Image { Source = GameArt.Cover(game), Stretch = Stretch.UniformToFill },
        };
        Grid.SetColumn(cover, 1);
        grid.Children.Add(cover);

        var text = new StackPanel { Margin = new Thickness(12, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = game.Name,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Primary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        text.Children.Add(new TextBlock
        {
            Text = entry.Reason,
            FontSize = 12,
            Foreground = (Brush)FindResource("Text.Secondary"),
            Margin = new Thickness(0, 3, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });
        if (entry.Goal.Length > 0)
        {
            text.Children.Add(new TextBlock
            {
                Text = entry.Goal,
                FontSize = 11,
                Foreground = (Brush)FindResource("Status.Warning"),
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        var meta = game.PlaytimeDisplay + "  ·  " + game.LastPlayedDisplay;
        text.Children.Add(new TextBlock
        {
            Text = meta,
            FontSize = 11,
            Foreground = (Brush)FindResource("Text.Muted"),
            Margin = new Thickness(0, 3, 0, 0),
        });
        Grid.SetColumn(text, 2);
        grid.Children.Add(text);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var play = new Button
        {
            Content = "▶  Play",
            Style = (Style)FindResource("HeroButton"),
            Height = 34,
            Width = 92,
            FontSize = 12,
            IsEnabled = game.CanPlay || game.HasEmulator,
            ToolTip = game.CanPlay || game.HasEmulator ? "Start this game." : "Pick the exe in the library first.",
        };
        System.Windows.Controls.ToolTipService.SetShowOnDisabled(play, true);
        play.Click += (_, _) => { ChosenGame = game; DialogResult = true; };
        buttons.Children.Add(play);

        var show = new Button
        {
            Content = "Show",
            Style = (Style)FindResource("TonalButton"),
            Height = 34,
            Width = 70,
            FontSize = 12,
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = "Show this game in the library.",
        };
        show.Click += (_, _) => { ShowGame = game; DialogResult = true; };
        buttons.Children.Add(show);

        Grid.SetColumn(buttons, 3);
        grid.Children.Add(buttons);

        border.Child = grid;
        border.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2 && (game.CanPlay || game.HasEmulator))
            {
                ChosenGame = game;
                DialogResult = true;
            }
        };
        return border;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
