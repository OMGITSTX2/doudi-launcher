using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

/// <summary>Imports Steam play time, last played, achievements and library artwork from local files.</summary>
public partial class SteamImportWindow : Window
{
    private sealed class Row
    {
        public GameEntry Game { get; }
        public SteamLocalData Data { get; }
        public Row(GameEntry game, SteamLocalData data) { Game = game; Data = data; }
    }

    private readonly List<GameEntry> _games;
    private readonly List<Row> _rows = new();
    private readonly List<GameEntry> _updated = new();
    private bool _busy;

    public IReadOnlyList<GameEntry> Updated => _updated;

    public SteamImportWindow(IEnumerable<GameEntry> games)
    {
        InitializeComponent();
        _games = games.Where(g => g is not null &&
                                  g.Source.Equals("Steam", StringComparison.OrdinalIgnoreCase) &&
                                  !string.IsNullOrWhiteSpace(g.StoreId))
            .ToList();
        Loaded += async (_, _) => await ScanAsync();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private async Task ScanAsync()
    {
        if (_busy) return;
        _busy = true;
        ScanButton.IsEnabled = false;
        ImportButton.IsEnabled = false;
        RowsPanel.Children.Clear();
        _rows.Clear();
        StatusText.Text = "Reading Steam files...";

        try
        {
            if (_games.Count == 0)
            {
                StatusText.Text = "No Steam games in your library yet. Import them with Import installed games first.";
                return;
            }

            var root = SteamLocalDataService.FindSteamRoot();
            if (root.Length == 0)
            {
                StatusText.Text = "Steam was not found on this PC. Install Steam or open it once, then scan again.";
                return;
            }

            var found = await Task.Run(() => _games.Select(g => (Game: g, Data: SteamLocalDataService.Read(root, g.StoreId))).ToList());
            foreach (var (game, data) in found)
            {
                _rows.Add(new Row(game, data));
                RowsPanel.Children.Add(BuildRow(game, data));
            }

            var withData = _rows.Count(r => r.Data.HasAnything);
            StatusText.Text = _games.Count + " Steam game(s) checked  ·  " + withData + " with local data  ·  Steam folder: " + root;
        }
        catch (Exception ex)
        {
            App.Log(ex, "steam import: scan");
            StatusText.Text = "The Steam files could not be read. Details are in app.log.";
        }
        finally
        {
            _busy = false;
            ScanButton.IsEnabled = true;
            ImportButton.IsEnabled = _rows.Count > 0;
            ImportButton.ToolTip = _rows.Count > 0 ? "Copy the ticked Steam data into your library." : "Scan the Steam files first.";
        }
    }

    private UIElement BuildRow(GameEntry game, SteamLocalData data)
    {
        var primary = (Brush)FindResource("Text.Primary");
        var muted = (Brush)FindResource("Text.Muted");
        var panel = new StackPanel();

        var check = new CheckBox
        {
            Content = game.Name + "  (app " + game.StoreId + ")",
            FontWeight = FontWeights.SemiBold,
            IsChecked = data.HasAnything,
            IsEnabled = data.HasAnything,
            Tag = game,
            ToolTip = "Tick to import this game's Steam data.",
        };
        panel.Children.Add(check);

        var library = "Library: " + (game.PlaytimeSeconds > 0 ? DisplayText.Playtime(game.PlaytimeSeconds) : "no play time") +
                      (game.AchievementsTotal > 0 ? "  ·  " + game.AchievementsUnlocked + "/" + game.AchievementsTotal + " achievements" : "") +
                      (game.LastPlayed is null ? "" : "  ·  last played " + game.LastPlayed.Value.ToString("d MMM yyyy"));
        panel.Children.Add(new TextBlock
        {
            Text = library,
            FontSize = 11,
            Foreground = muted,
            Margin = new Thickness(24, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });

        panel.Children.Add(new TextBlock
        {
            Text = data.HasAnything ? Describe(data) : "No local Steam data found for this app.",
            FontSize = 11,
            Foreground = data.HasAnything ? primary : muted,
            Margin = new Thickness(24, 2, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });

        return new Border
        {
            Background = (Brush)FindResource("Surface.Elevated"),
            BorderBrush = (Brush)FindResource("Border.Card"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = panel,
        };
    }

    /// <summary>One line that says what Steam has for the game.</summary>
    public static string Describe(SteamLocalData data)
    {
        var parts = new List<string>();
        if (data.PlaytimeSeconds is > 0) parts.Add("Steam play time " + DisplayText.Playtime(data.PlaytimeSeconds.Value));
        if (data.LastPlayed is not null) parts.Add("last played " + data.LastPlayed.Value.ToString("d MMM yyyy"));
        if (data.AchievementsTotal > 0) parts.Add(data.AchievementsUnlocked + "/" + data.AchievementsTotal + " achievements");
        var art = new List<string>();
        if (data.CoverPath.Length > 0) art.Add("cover");
        if (data.BannerPath.Length > 0) art.Add("banner");
        if (data.IconPath.Length > 0) art.Add("logo");
        if (art.Count > 0) parts.Add("artwork: " + string.Join(", ", art));
        return parts.Count > 0 ? string.Join("  ·  ", parts) : "No local Steam data found for this app.";
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var picked = new List<Row>();

        foreach (var child in RowsPanel.Children.OfType<Border>())
        {
            var check = (child.Child as StackPanel)?.Children.OfType<CheckBox>().FirstOrDefault();
            if (check?.IsChecked != true || check.Tag is not GameEntry game) continue;
            var row = _rows.FirstOrDefault(r => ReferenceEquals(r.Game, game));
            if (row is not null) picked.Add(row);
        }

        if (picked.Count == 0)
        {
            StatusText.Text = "Tick at least one game first.";
            return;
        }

        var changed = 0;
        var unchanged = 0;
        foreach (var row in picked)
        {
            if (SteamLocalDataService.Import(row.Game, row.Data))
            {
                changed++;
                if (!_updated.Contains(row.Game)) _updated.Add(row.Game);
            }
            else
            {
                unchanged++;
            }
        }

        StatusText.Text = changed + " game(s) updated from Steam files" +
                          (unchanged > 0 ? "  ·  " + unchanged + " already up to date" : "") + ".";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = _updated.Count > 0;
}
