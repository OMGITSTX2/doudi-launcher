using System.Windows;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class RandomGameWindow : Window
{
    private readonly List<GameEntry> _pool;
    private readonly Random _random = new();
    private GameEntry? _current;

    /// <summary>The game the user chose to play. Null when the window was only closed.</summary>
    public GameEntry? Chosen { get; private set; }

    public RandomGameWindow(IEnumerable<GameEntry> pool, GameEntry? current)
    {
        InitializeComponent();
        _pool = pool.ToList();

        AvoidRecentBox.Checked += (_, _) => Pick(_current);
        AvoidRecentBox.Unchecked += (_, _) => Pick(_current);
        FavoritesBox.Checked += (_, _) => Pick(_current);
        FavoritesBox.Unchecked += (_, _) => Pick(_current);
        UnplayedBox.Checked += (_, _) => Pick(_current);
        UnplayedBox.Unchecked += (_, _) => Pick(_current);

        Pick(current);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private bool MatchesFilters(GameEntry game)
    {
        if (AvoidRecentBox.IsChecked == true && game.LastPlayed is not null &&
            game.LastPlayed.Value.Date >= DateTime.Today.AddDays(-7))
            return false;

        if (FavoritesBox.IsChecked == true && !game.Favorite) return false;
        if (UnplayedBox.IsChecked == true && (game.PlaytimeSeconds > 0 || game.PlayCount > 0)) return false;
        return true;
    }

    private void Pick(GameEntry? avoid)
    {
        var candidates = _pool.Where(MatchesFilters).ToList();

        if (candidates.Count > 1 && avoid is not null)
        {
            var withoutCurrent = candidates.Where(g => !ReferenceEquals(g, avoid)).ToList();
            if (withoutCurrent.Count > 0) candidates = withoutCurrent;
        }

        PoolText.Text = candidates.Count == 1
            ? "1 game matches the filters"
            : candidates.Count + " games match the filters";

        if (candidates.Count == 0)
        {
            _current = null;
            CoverImage.Source = null;
            NameText.Text = "No matching games";
            MetaText.Text = _pool.Count == 0
                ? "There are no games in the current view."
                : "Change the filters to pick from more games.";
            PlayButton.IsEnabled = false;
            PlayButton.ToolTip = "No game to play. Change the filters or add a game.";
            AnotherButton.IsEnabled = false;
            AnotherButton.ToolTip = "Change the filters or add more games to pick again.";
            return;
        }

        PlayButton.IsEnabled = true;
        PlayButton.ToolTip = "Play this game.";
        AnotherButton.IsEnabled = true;
        AnotherButton.ToolTip = "Pick a different random game.";
        _current = candidates[_random.Next(candidates.Count)];
        CoverImage.Source = GameArt.Cover(_current);
        NameText.Text = _current.Name;
        var meta = _current.PrimaryMeta;
        if (string.IsNullOrWhiteSpace(meta)) meta = _current.SourceDisplay;
        MetaText.Text = meta + (string.IsNullOrWhiteSpace(meta) ? "" : "  ·  ") + _current.PlaytimeDisplay;
    }

    private void Another_Click(object sender, RoutedEventArgs e) => Pick(_current);

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        Chosen = _current;
        DialogResult = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
