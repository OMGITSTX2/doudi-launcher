using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class MovedLibraryWindow : Window
{
    private sealed class Row
    {
        public required MoveProposal Proposal { get; init; }
        public required CheckBox Check { get; init; }
    }

    private readonly List<GameEntry> _games;
    private readonly List<Row> _rows = new();
    private bool _scanning;
    private bool _repaired;

    /// <summary>True when at least one game path was repaired and the library must be saved.</summary>
    public bool Repaired => _repaired;

    public MovedLibraryWindow(IEnumerable<GameEntry> games)
    {
        InitializeComponent();
        _games = games.Where(g => g is not null).ToList();

        var missing = LibraryRepairService.NeedingRepair(_games);
        if (missing.Count == 0)
        {
            StatusText.Text = "No games need a new folder. Every game folder and exe exists.";
            ScanButton.IsEnabled = false;
            ScanButton.ToolTip = "No games need repair.";
            return;
        }

        // Start in the top of the drive of the first missing game.
        var first = DisplayText.NormalizeFolder(missing[0].Folder);
        try
        {
            var root = Path.GetPathRoot(first);
            if (!string.IsNullOrWhiteSpace(root)) RootBox.Text = root;
        }
        catch (Exception)
        {
            // The user can type a folder.
        }

        StatusText.Text = missing.Count + (missing.Count == 1 ? " game needs" : " games need") +
                          " a folder. Pick a drive or folder, then Scan.";
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the folder or drive to search" };
        if (Directory.Exists(RootBox.Text)) dialog.InitialDirectory = RootBox.Text;
        if (dialog.ShowDialog(this) == true) RootBox.Text = dialog.FolderName;
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (_scanning) return;
        var root = RootBox.Text.Trim();
        if (root.Length == 0 || !Directory.Exists(root))
        {
            StatusText.Text = "Pick a folder or drive that exists, then Scan.";
            return;
        }

        _scanning = true;
        ScanButton.IsEnabled = false;
        ApplyButton.IsEnabled = false;
        ScanProgress.Visibility = Visibility.Visible;
        ResultPanel.Children.Clear();
        _rows.Clear();
        StatusText.Text = "Scanning " + root + "...";

        try
        {
            var games = _games.ToList();
            var proposals = await Task.Run(() => LibraryRepairService.FindMatches(games, root, maxDepth: 3));
            if (!IsLoaded) return;

            if (proposals.Count == 0)
            {
                StatusText.Text = "No moved game folders found under " + root + ". Try the drive that holds your games, or pick the folder by hand in Edit game.";
                return;
            }

            foreach (var proposal in proposals) ResultPanel.Children.Add(BuildRow(proposal));
            ApplyButton.IsEnabled = true;
            ApplyButton.ToolTip = "Repair the checked games.";
            StatusText.Text = proposals.Count == 1 ? "1 moved game found. Check it, then Repair checked." : proposals.Count + " moved games found. Check the right ones, then Repair checked.";
        }
        catch (Exception ex)
        {
            App.Log(ex, "repair scan");
            StatusText.Text = "The scan failed. Details: " + ex.Message;
        }
        finally
        {
            _scanning = false;
            ScanProgress.Visibility = Visibility.Collapsed;
            ScanButton.IsEnabled = true;
        }
    }

    private Border BuildRow(MoveProposal proposal)
    {
        var game = proposal.Game;
        var border = new Border
        {
            Background = (Brush)FindResource("Surface.Card"),
            BorderBrush = (Brush)FindResource("Border.Card"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 9, 10, 9),
            Margin = new Thickness(4, 3, 4, 3),
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var check = new CheckBox { IsChecked = true, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 10, 0) };
        Grid.SetColumn(check, 0);
        grid.Children.Add(check);

        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = game.Name + "  —  " + proposal.MatchedBy,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Primary"),
            TextWrapping = TextWrapping.Wrap,
        });
        text.Children.Add(new TextBlock
        {
            Text = "Old:  " + game.Folder,
            FontSize = 11,
            Foreground = (Brush)FindResource("Text.Muted"),
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });
        text.Children.Add(new TextBlock
        {
            Text = "New:  " + proposal.NewFolder,
            FontSize = 11,
            Foreground = (Brush)FindResource("Status.Success"),
            Margin = new Thickness(0, 2, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });
        var exeText = proposal.NewExe.Length > 0
            ? "Exe:  " + proposal.NewExe
            : game.HasExe ? "Exe not found in the new folder. Pick it after the repair." : "No exe yet.";
        text.Children.Add(new TextBlock
        {
            Text = exeText,
            FontSize = 11,
            Foreground = (Brush)FindResource("Text.Muted"),
            Margin = new Thickness(0, 2, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });

        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        border.Child = grid;
        _rows.Add(new Row { Proposal = proposal, Check = check });
        return border;
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        var chosen = _rows.Where(r => r.Check.IsChecked == true).Select(r => r.Proposal).ToList();
        if (chosen.Count == 0)
        {
            StatusText.Text = "Check at least one game first.";
            return;
        }

        var repaired = 0;
        foreach (var proposal in chosen)
        {
            try
            {
                LibraryRepairService.Apply(proposal.Game, proposal);
                repaired++;
            }
            catch (Exception ex)
            {
                App.Log(ex, "repair apply: " + proposal.Game.Name);
            }
        }

        if (repaired > 0)
        {
            _repaired = true;
            ApplyButton.IsEnabled = false;
            ScanButton.IsEnabled = false;
            StatusText.Text = "Repaired " + repaired + (repaired == 1 ? " game" : " games") + ". Press Close to return to the library.";
            ResultPanel.Children.Clear();
            _rows.Clear();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = _repaired;
}
