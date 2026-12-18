using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

/// <summary>Disk cleanup advisor: sizes, last played, stale games and moving a game folder to another drive.</summary>
public partial class DiskCleanupWindow : Window
{
    private readonly List<GameEntry> _games;
    private bool _scanning;

    /// <summary>True when a folder moved or a size was measured.</summary>
    public bool Changed { get; private set; }

    public DiskCleanupWindow(IEnumerable<GameEntry> games)
    {
        InitializeComponent();
        _games = games.Where(g => g is not null).ToList();
        Loaded += (_, _) => Rebuild();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        if (RowsPanel is null) return;
        RowsPanel.Children.Clear();

        var now = DateTime.Now;
        var staleOnly = StaleOnlyBox?.IsChecked == true;
        var list = _games
            .Where(g => Directory.Exists(g.Folder))
            .Select(g => new { Game = g, Reason = DiskCleanupService.StaleReason(g, now) })
            .Where(x => !staleOnly || x.Reason.Length > 0)
            .OrderByDescending(x => x.Game.InstallSizeBytes)
            .ThenBy(x => x.Game.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var total = list.Sum(x => x.Game.InstallSizeBytes);
        TotalText.Text = list.Count + (list.Count == 1 ? " game" : " games") +
                         (total > 0 ? "  ·  " + DisplayText.Size(total) + " measured" : "");

        if (list.Count == 0)
        {
            StatusText.Text = staleOnly
                ? "No games are older than six months. Uncheck the filter to see every game."
                : "No game folders were found on disk.";
            return;
        }

        foreach (var item in list) RowsPanel.Children.Add(BuildRow(item.Game, item.Reason));
    }

    private Border BuildRow(GameEntry game, string reason)
    {
        var primary = (Brush)FindResource("Text.Primary");
        var muted = (Brush)FindResource("Text.Muted");
        var secondary = (Brush)FindResource("Text.Secondary");

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        left.Children.Add(new TextBlock
        {
            Text = (game.IsRunning ? "▶  " : "") + game.Name,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = primary,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var info = (game.InstallSizeBytes > 0 ? DisplayText.Size(game.InstallSizeBytes) : "Size not scanned") +
                   "  ·  " + (game.LastPlayed is null ? "Never played" : "Last played " + DisplayText.When(game.LastPlayed.Value)) +
                   "  ·  " + game.Folder;
        left.Children.Add(new TextBlock
        {
            Text = info,
            FontSize = 11,
            Foreground = muted,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0),
        });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var move = new Button
        {
            Content = "Move folder...",
            Style = (Style)FindResource("TonalButton"),
            Height = 30,
            Width = 116,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Move this game folder to another drive and update its paths.",
        };
        var current = game;
        move.Click += (_, _) => MoveGame(current);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(move);

        if (reason.Length > 0)
        {
            buttons.Children.Insert(0, new Border
            {
                Background = (Brush)FindResource("Accent.Soft"),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = reason,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = primary,
                },
            });
        }

        var open = new Button
        {
            Content = "Open",
            Style = (Style)FindResource("TonalButton"),
            Height = 30,
            Width = 62,
            FontSize = 12,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Open the game folder.",
        };
        open.Click += (_, _) => SystemTools.OpenFolder(current.Folder);
        buttons.Children.Add(open);
        Grid.SetColumn(buttons, 1);
        grid.Children.Add(buttons);

        return new Border
        {
            Background = (Brush)FindResource("Surface.Elevated"),
            BorderBrush = (Brush)FindResource("Border.Card"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 0, 0, 7),
            Child = grid,
        };
    }

    private void MoveGame(GameEntry game)
    {
        if (game.IsRunning)
        {
            StatusText.Text = "Close " + game.Name + " first, then move its folder.";
            return;
        }

        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Pick the new folder for " + game.Name,
            Multiselect = false,
            InitialDirectory = Directory.Exists(game.Folder) ? Path.GetDirectoryName(game.Folder) ?? "" : "",
        };

        if (dialog.ShowDialog(this) != true) return;
        var destination = dialog.FolderName;
        if (destination.Length == 0) return;

        var answer = MessageBox.Show(this,
            "Move " + game.Name + " to:\n" + destination + "\n\nAll paths of the game update to the new folder. The old folder is removed after a successful copy.",
            "Move game folder", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        var old = game.Folder;
        var ok = false;
        var error = "";
        var cursor = Mouse.OverrideCursor;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            ok = DiskCleanupService.MoveGameFolder(game, destination, out error);
        }
        finally
        {
            Mouse.OverrideCursor = cursor;
        }

        if (ok)
        {
            Changed = true;
            StatusText.Text = "Moved " + game.Name + " from " + old + " to " + game.Folder + ".";
            Rebuild();
        }
        else
        {
            StatusText.Text = "The folder did not move. " + error;
        }
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (_scanning) return;
        _scanning = true;
        ScanButton.IsEnabled = false;
        StatusText.Text = "Measuring folder sizes...";
        var count = 0;

        try
        {
            foreach (var game in _games.ToList())
            {
                if (string.IsNullOrWhiteSpace(game.Folder) || !Directory.Exists(game.Folder)) continue;
                var size = await FolderSizeService.MeasureAsync(game.Folder);
                if (size is null) continue;
                if (game.InstallSizeBytes != size.Value)
                {
                    game.InstallSizeBytes = size.Value;
                    Changed = true;
                    count++;
                }
            }

            StatusText.Text = count > 0 ? "Folder sizes updated for " + count + (count == 1 ? " game." : " games.") : "Folder sizes are already up to date.";
        }
        catch (Exception ex)
        {
            App.Log(ex, "disk cleanup: size scan");
            StatusText.Text = "Some folder sizes could not be measured.";
        }
        finally
        {
            _scanning = false;
            ScanButton.IsEnabled = true;
            Rebuild();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = Changed;
}
