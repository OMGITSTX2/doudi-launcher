using System.Windows;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

/// <summary>Bulk edit for the selected games: status, favorite, genres, tags, collections and save backups.</summary>
public partial class BulkEditWindow : Window
{
    private readonly List<GameEntry> _games;

    public BulkEditResult Result { get; private set; } = new(0, 0, 0);

    public BulkEditWindow(IEnumerable<GameEntry> games)
    {
        InitializeComponent();
        _games = games.Where(g => g is not null).Distinct().ToList();

        var statuses = new List<string> { "Keep" };
        statuses.AddRange(GameFiltering.CompletionStatuses);
        StatusBox.ItemsSource = statuses;
        StatusBox.SelectedIndex = 0;

        FavoriteBox.ItemsSource = new[] { "Keep", "Add", "Remove" };
        FavoriteBox.SelectedIndex = 0;

        var names = string.Join(", ", _games.Take(3).Select(g => g.Name));
        if (_games.Count > 3) names += " and " + (_games.Count - 3) + " more";
        SummaryText.Text = "Editing " + _games.Count + (_games.Count == 1 ? " game: " : " games: ") + names;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (_games.Count == 0)
        {
            StatusText.Text = "No games were selected.";
            return;
        }

        var options = new BulkEditOptions(
            Status: StatusBox.SelectedItem as string ?? "Keep",
            Favorite: FavoriteBox.SelectedItem as string ?? "Keep",
            AddGenre: GenreBox.Text,
            AddTags: TagsBox.Text,
            AddCollection: CollectionBox.Text,
            BackupSaves: BackupBox.IsChecked == true);

        Result = BulkEditService.Apply(_games, options);
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
