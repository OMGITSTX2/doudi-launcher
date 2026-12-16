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
        Pick(current);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Pick(GameEntry? avoid)
    {
        if (_pool.Count == 0) return;

        var candidates = _pool.Count > 1 && avoid is not null
            ? _pool.Where(g => !ReferenceEquals(g, avoid)).ToList()
            : _pool;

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
        Chosen = _current;
        DialogResult = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
