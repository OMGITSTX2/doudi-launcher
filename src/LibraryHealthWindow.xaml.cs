using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public enum HealthAction
{
    None,
    Edit,
    PickExe,
    Show,
}

public partial class LibraryHealthWindow : Window
{
    private readonly List<GameEntry> _games;
    private readonly List<EmulatorEntry> _emulators;
    private List<HealthIssue> _issues = new();
    private bool _closing;
    private CancellationTokenSource? _scanCts;

    public GameEntry? ActionGame { get; private set; }
    public HealthAction ActionKind { get; private set; }
    public bool SizesChanged { get; private set; }
    public bool AddGameRequested { get; private set; }
    public bool BulkMetadataRequested { get; private set; }
    public bool FindMovedRequested { get; private set; }

    public LibraryHealthWindow(IEnumerable<GameEntry> games, IEnumerable<EmulatorEntry> emulators)
    {
        InitializeComponent();
        _games = games.ToList();
        _emulators = emulators.ToList();
        Loaded += (_, _) => Build();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        _scanCts?.Cancel();
        base.OnClosing(e);
    }

    private void Build()
    {
        IssuesPanel.Children.Clear();
        _issues = LibraryHealthService.Scan(_games, _emulators);

        var missing = _issues.Count(i => i.Kind == HealthKind.Missing);
        var duplicates = _issues.Count(i => i.Kind == HealthKind.Duplicate);
        var details = _issues.Count(i => i.Kind == HealthKind.Details);
        var knownSize = _games.Sum(g => g.InstallSizeBytes);

        SummaryText.Text = _games.Count + (_games.Count == 1 ? " game" : " games") +
                           "  ·  " + missing + " missing" +
                           "  ·  " + duplicates + " duplicate" +
                           "  ·  " + details + " detail" + (details == 1 ? "" : "s") +
                           (knownSize > 0 ? "  ·  known size " + DisplayText.Size(knownSize) : "");

        if (_issues.Count == 0)
        {
            if (_games.Count == 0)
            {
                var panel = new StackPanel
                {
                    MaxWidth = 640,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(8, 8, 8, 12),
                };
                panel.Children.Add(new TextBlock
                {
                    Text = "No games yet",
                    FontFamily = (FontFamily)FindResource("Font.Display"),
                    FontSize = 18,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("Text.Primary"),
                });
                panel.Children.Add(new TextBlock
                {
                    Text = "Add a game first. Library health then checks its files, duplicates and missing details.",
                    FontSize = 13,
                    Foreground = (Brush)FindResource("Text.Muted"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 8, 0, 0),
                });
                var add = new Button
                {
                    Content = "Add a game...",
                    Style = (Style)FindResource("HeroButton"),
                    Width = 150,
                    Height = 38,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 14, 0, 0),
                };
                add.Click += (_, _) => { AddGameRequested = true; Close(); };
                panel.Children.Add(add);
                IssuesPanel.Children.Add(panel);
            }
            else
            {
                var empty = new TextBlock
                {
                    Text = "No problems found. The library looks healthy.",
                    FontSize = 13,
                    Foreground = (Brush)FindResource("Text.Muted"),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 640,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(8, 8, 8, 12),
                };
                IssuesPanel.Children.Add(empty);
            }
        }
        else
        {
            foreach (var issue in _issues) IssuesPanel.Children.Add(BuildRow(issue));
        }

        if (!string.IsNullOrWhiteSpace(StatusText.Text) && StatusText.Text.StartsWith("Scanning", StringComparison.Ordinal))
            StatusText.Text = "";
        ScanSizesButton.IsEnabled = _games.Count > 0;
    }

    private Border BuildRow(HealthIssue issue)
    {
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
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var badgeColor = issue.Kind switch
        {
            HealthKind.Missing => "Status.Danger",
            HealthKind.Duplicate => "Status.Warning",
            _ => "Text.Muted",
        };
        var badgeText = issue.Kind switch
        {
            HealthKind.Missing => "MISSING",
            HealthKind.Duplicate => "DUPLICATE",
            _ => "DETAIL",
        };
        var badge = new Border
        {
            Background = (Brush)FindResource("Surface.Elevated"),
            CornerRadius = new CornerRadius(5),
            Height = 22,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(7, 0, 7, 0),
            Child = new TextBlock
            {
                Text = badgeText,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource(badgeColor),
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        grid.Children.Add(badge);

        var textPanel = new StackPanel { Margin = new Thickness(4, 0, 10, 0) };
        textPanel.Children.Add(new TextBlock
        {
            Text = issue.Game.Name + "  —  " + issue.Title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Primary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var detail = issue.Detail;
        var size = issue.Game.InstallSizeBytes;
        if (size > 0 && !detail.Contains("size", StringComparison.OrdinalIgnoreCase))
            detail += (detail.Length > 0 ? "  ·  " : "") + "Size " + DisplayText.Size(size);
        var detailText = new TextBlock
        {
            Text = detail,
            FontSize = 11,
            Foreground = (Brush)FindResource("Text.Muted"),
            Margin = new Thickness(0, 3, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        };
        textPanel.Children.Add(detailText);
        Grid.SetColumn(textPanel, 1);
        grid.Children.Add(textPanel);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 0),
        };
        var buttonStyle = (Style)FindResource("TonalButton");
        var game = issue.Game;

        if (Directory.Exists(game.Folder))
        {
            var open = new Button
            {
                Content = "Open folder",
                Style = buttonStyle,
                Height = 30,
                FontSize = 11,
                Padding = new Thickness(9, 0, 9, 0),
                Margin = new Thickness(4, 0, 0, 0),
                ToolTip = game.Folder,
            };
            open.Click += (_, _) => SystemTools.OpenFolder(game.Folder);
            actions.Children.Add(open);
        }

        if (issue.Title is "Missing game exe" or "No exe picked yet")
        {
            actions.Children.Add(RowButton("Choose exe...", 100, () => Request(game, HealthAction.PickExe), buttonStyle));
        }

        actions.Children.Add(RowButton("Edit", 66, () => Request(game, HealthAction.Edit), buttonStyle));
        actions.Children.Add(RowButton("Show", 66, () => Request(game, HealthAction.Show), buttonStyle));

        Grid.SetColumn(actions, 2);
        grid.Children.Add(actions);
        border.Child = grid;
        return border;
    }

    private static Button RowButton(string text, double width, Action action, Style style)
    {
        var button = new Button
        {
            Content = text,
            Style = style,
            Height = 30,
            Width = width,
            FontSize = 11,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(4, 0, 0, 0),
            ToolTip = text,
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void Request(GameEntry game, HealthAction action)
    {
        ActionGame = game;
        ActionKind = action;
        DialogResult = true;
    }

    private async void ScanSizes_Click(object sender, RoutedEventArgs e)
    {
        if (_games.Count == 0 || _scanCts is not null) return;
        ScanSizesButton.IsEnabled = false;
        ScanSizesButton.ToolTip = "Scanning folder sizes...";
        ScanProgress.Maximum = _games.Count;
        ScanProgress.Value = 0;
        ScanProgress.Visibility = Visibility.Visible;
        var cts = new CancellationTokenSource();
        _scanCts = cts;
        var done = 0;
        var skipped = 0;
        long total = 0;

        try
        {
            for (var i = 0; i < _games.Count; i++)
            {
                if (_closing) return;
                StatusText.Text = "Scanning folder sizes... " + (i + 1) + " / " + _games.Count;
                ScanProgress.Value = i + 1;
                var game = _games[i];
                var size = await FolderSizeService.MeasureAsync(game.Folder, cts.Token);
                if (_closing) return;
                if (size.HasValue)
                {
                    game.InstallSizeBytes = size.Value;
                    total += size.Value;
                    done++;
                }
                else
                {
                    skipped++;
                }
            }

            SizesChanged = true;
            StatusText.Text = "";
            Build();
            StatusText.Text = "Folder sizes updated for " + done + " game(s), total " + DisplayText.Size(total) +
                              (skipped > 0 ? ". " + skipped + " folder(s) were missing or could not be read." : ".");
        }
        catch (OperationCanceledException)
        {
            // The window closed while the scan was running.
        }
        finally
        {
            if (!_closing)
            {
                ScanProgress.Visibility = Visibility.Collapsed;
                ScanSizesButton.ToolTip = "Measure game folder sizes. Add a game first if the library is empty.";
            }
            if (ReferenceEquals(_scanCts, cts)) _scanCts = null;
            cts.Dispose();
        }
    }

    private void CopyReport_Click(object sender, RoutedEventArgs e)
    {
        var lines = new List<string>
        {
            "Doudi Launcher library health report",
            "Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            "Games: " + _games.Count,
            "",
        };

        if (_issues.Count == 0) lines.Add("No problems found.");
        foreach (var issue in _issues)
            lines.Add("[" + issue.Kind + "] " + issue.Game.Name + " - " + issue.Title + ": " + issue.Detail);

        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, lines));
            StatusText.Text = "Report copied to the clipboard.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Could not copy the report. Try again, or select the text and copy it by hand. Details: " + ex.Message;
        }
    }

    private void FillMetadata_Click(object sender, RoutedEventArgs e)
    {
        BulkMetadataRequested = true;
        DialogResult = false;
    }

    private void FindMoved_Click(object sender, RoutedEventArgs e)
    {
        FindMovedRequested = true;
        DialogResult = false;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
