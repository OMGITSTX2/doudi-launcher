using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class BulkMetadataWindow : Window
{
    private sealed class Row : INotifyPropertyChanged
    {
        private string _status = "";
        private bool _isChecked = true;

        public GameEntry Game { get; }
        public string Name => Game.Name;
        public string State { get; private set; } = "Waiting";

        public bool IsChecked
        {
            get => _isChecked;
            set { if (_isChecked == value) return; _isChecked = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked))); }
        }

        public string Status
        {
            get => _status;
            set { _status = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status))); }
        }

        public Row(GameEntry game)
        {
            Game = game;
            _status = Services.GameArt.Count(game) == 0 && string.IsNullOrWhiteSpace(game.ArtPath) && string.IsNullOrWhiteSpace(game.CoverPath)
                ? "No artwork"
                : string.IsNullOrWhiteSpace(game.Description) ? "No description" : "Has details";
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private readonly List<GameEntry> _games;
    private readonly AppSettings _settings;
    private readonly List<Row> _rows = new();
    private readonly List<GameEntry> _updated = new();
    private bool _running;
    private bool _closing;
    private bool _built;
    private CancellationTokenSource? _cts;

    /// <summary>The games whose data changed.</summary>
    public IReadOnlyList<GameEntry> Updated => _updated;

    public BulkMetadataWindow(IEnumerable<GameEntry> games, AppSettings settings)
    {
        InitializeComponent();
        _games = games.Where(g => g is not null).ToList();
        _settings = settings;

        ProviderBox.ItemsSource = new[] { "Steam Store", "IGDB" };
        ProviderBox.SelectedIndex = 0;
        MissingOnlyBox.Checked += (_, _) => Rebuild();
        MissingOnlyBox.Unchecked += (_, _) => Rebuild();

        Build();
        Loaded += (_, _) => { _built = true; };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing = true;
        _cts?.Cancel();
        base.OnClosing(e);
    }

    private void Rebuild()
    {
        if (!_built) return;
        Build();
    }

    private void Build()
    {
        GamePanel.Children.Clear();
        _rows.Clear();

        var list = _games.ToList();
        if (MissingOnlyBox.IsChecked == true)
            list = list.Where(NeedsFill).ToList();

        if (list.Count == 0)
        {
            StatusText.Text = _games.Count == 0
                ? "No games in the library."
                : "Every game already has a description and artwork. Uncheck the filter to refresh all games.";
            return;
        }

        foreach (var game in list.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase))
        {
            var row = new Row(game);
            _rows.Add(row);

            var line = new Grid { Margin = new Thickness(6, 4, 6, 4) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });

            var check = new CheckBox { IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            check.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,
                new System.Windows.Data.Binding(nameof(Row.IsChecked)) { Source = row, Mode = System.Windows.Data.BindingMode.TwoWay });
            check.IsEnabled = !_running;
            Grid.SetColumn(check, 0);
            line.Children.Add(check);

            var name = new TextBlock
            {
                Text = game.Name,
                FontSize = 13,
                Foreground = (System.Windows.Media.Brush)FindResource("Text.Primary"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Grid.SetColumn(name, 1);
            line.Children.Add(name);

            var status = new TextBlock
            {
                FontSize = 11,
                Foreground = (System.Windows.Media.Brush)FindResource("Text.Muted"),
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Right,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            status.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Row.Status)) { Source = row });
            Grid.SetColumn(status, 2);
            line.Children.Add(status);

            GamePanel.Children.Add(line);
        }
    }

    private static bool NeedsFill(GameEntry game)
    {
        var hasArt = GameArt.Count(game) > 0 || !string.IsNullOrWhiteSpace(game.ArtPath) || !string.IsNullOrWhiteSpace(game.CoverPath);
        return string.IsNullOrWhiteSpace(game.Description) || !hasArt || game.Genres.Count == 0;
    }

    private async void Start_Click(object sender, RoutedEventArgs e)
    {
        if (_running) return;

        var selected = _rows.Where(r => r.IsChecked).Select(r => r.Game).ToList();
        if (selected.Count == 0)
        {
            StatusText.Text = "Check at least one game first.";
            return;
        }

        _running = true;
        StartButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        ProviderBox.IsEnabled = false;
        MissingOnlyBox.IsEnabled = false;
        OnlyEmptyBox.IsEnabled = false;
        Progress.Maximum = selected.Count;
        Progress.Value = 0;
        Progress.Visibility = Visibility.Visible;

        var cts = new CancellationTokenSource();
        _cts = cts;
        var provider = ProviderBox.SelectedItem as string ?? "Steam Store";
        var onlyEmpty = OnlyEmptyBox.IsChecked == true;
        var done = 0;
        var notFound = 0;
        var failed = 0;

        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                if (cts.IsCancellationRequested || _closing) break;
                var game = selected[i];
                var row = _rows.FirstOrDefault(r => ReferenceEquals(r.Game, game));
                if (row is not null) row.Status = "Searching...";
                StatusText.Text = "Looking up " + game.Name + " (" + (i + 1) + " of " + selected.Count + ")...";

                try
                {
                    var results = await MetadataService.SearchAsync(provider, CleanQuery(game.Name), _settings, cts.Token);
                    if (cts.IsCancellationRequested || _closing) break;

                    var pick = PickMatch(game.Name, results);
                    if (pick is null)
                    {
                        notFound++;
                        if (row is not null) row.Status = "No match found";
                        continue;
                    }

                    if (row is not null) row.Status = "Getting details...";
                    var details = await MetadataService.GetDetailsAsync(provider, pick, _settings, cts.Token);
                    if (details is null)
                    {
                        notFound++;
                        if (row is not null) row.Status = "No details";
                        continue;
                    }

                    if (row is not null) row.Status = "Saving...";
                    var wantArt = !onlyEmpty || (GameArt.Count(game) == 0 && string.IsNullOrWhiteSpace(game.ArtPath) && string.IsNullOrWhiteSpace(game.CoverPath));
                    await MetadataService.ApplyAsync(game, details, downloadArt: wantArt, cts.Token, onlyEmpty: onlyEmpty);
                    _updated.Add(game);
                    done++;
                    if (row is not null) row.Status = "Updated";
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    failed++;
                    if (row is not null) row.Status = "Failed";
                    App.Log(ex, "bulk metadata: " + game.Name);
                }
                finally
                {
                    if (!_closing)
                    {
                        Progress.Value = i + 1;
                        foreach (var r in _rows) r.Status = r.Status;
                    }
                }

                // Small pause keeps the free store service happy.
                try { await Task.Delay(350, cts.Token); } catch (OperationCanceledException) { break; }
            }

            if (!_closing)
            {
                StatusText.Text = "Updated " + done + " game(s)" +
                                  (notFound > 0 ? " · " + notFound + " with no match" : "") +
                                  (failed > 0 ? " · " + failed + " failed" : "") +
                                  (cts.IsCancellationRequested ? " · stopped" : "") + ".";
            }
        }
        finally
        {
            _running = false;
            if (!_closing)
            {
                StartButton.IsEnabled = true;
                StopButton.IsEnabled = false;
                ProviderBox.IsEnabled = true;
                MissingOnlyBox.IsEnabled = true;
                OnlyEmptyBox.IsEnabled = true;
                Progress.Visibility = Visibility.Collapsed;
            }

            if (ReferenceEquals(_cts, cts)) _cts = null;
            cts.Dispose();
        }
    }

    /// <summary>A cleaner search name: drop "Demo", "v1.0", "(2013)" and file-like endings.</summary>
    public static string CleanQuery(string name)
    {
        var text = (name ?? "").Trim();
        var cut = System.Text.RegularExpressions.Regex.Replace(text, @"\s*[\(\[\{].*?[\)\]\}]", " ");
        cut = System.Text.RegularExpressions.Regex.Replace(cut, @"\s+v?\d+(\.\d+)+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        cut = cut.Trim();
        return cut.Length >= 3 ? cut : text;
    }

    /// <summary>Picks the best search result: an exact or close name match, else the first result.</summary>
    public static MetadataResult? PickMatch(string gameName, List<MetadataResult> results)
    {
        if (results.Count == 0) return null;
        var wanted = SaveGameService.Normalize(CleanQuery(gameName));
        if (wanted.Length == 0) return results[0];

        foreach (var result in results)
        {
            var name = SaveGameService.Normalize(result.Name);
            if (name == wanted) return result;
        }

        foreach (var result in results)
        {
            var name = SaveGameService.Normalize(result.Name);
            if (name.Length > 0 && wanted.Length >= 4 && (name.Contains(wanted) || wanted.Contains(name))) return result;
        }

        return results[0];
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        _cts?.Cancel();
        StatusText.Text = "Stopping after the current game...";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = _updated.Count > 0;
}
