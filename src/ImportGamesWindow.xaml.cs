using System.Windows;
using System.Windows.Controls;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

public partial class ImportGamesWindow : Window
{
    private readonly List<GameEntry> _existing;
    private readonly List<StoreGameCandidate> _shown = new();
    private readonly List<CheckBox> _boxes = new();
    private bool _busy;
    private bool _closing;

    /// <summary>The games the user chose to import.</summary>
    public List<GameEntry> Added { get; } = new();

    public ImportGamesWindow(IEnumerable<GameEntry> existing)
    {
        InitializeComponent();
        _existing = existing.ToList();
        Loaded += async (_, _) => await ScanAsync();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
    }

    private async Task ScanAsync()
    {
        if (_busy) return;
        _busy = true;
        RescanButton.IsEnabled = false;
        AddButton.IsEnabled = false;
        SelectAllButton.IsEnabled = false;
        SelectNoneButton.IsEnabled = false;
        StatusText.Text = "Scanning installed stores...";
        RowsPanel.Children.Clear();
        _shown.Clear();
        _boxes.Clear();

        List<StoreGameCandidate> found;
        try
        {
            found = await Task.Run(StoreScanner.ScanAll);
        }
        catch (Exception ex)
        {
            found = new List<StoreGameCandidate>();
            App.Log(ex, "import: scan failed");
        }

        if (_closing) return;

        var existingFolders = new HashSet<string>(
            _existing.Where(g => !string.IsNullOrWhiteSpace(g.Folder))
                .Select(g => g.Folder.TrimEnd('\\', '/')),
            StringComparer.OrdinalIgnoreCase);

        var existingIds = new HashSet<string>(
            _existing.Where(g => !string.IsNullOrWhiteSpace(g.Source) && !string.IsNullOrWhiteSpace(g.StoreId))
                .Select(g => g.Source + "|" + g.StoreId),
            StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in found)
        {
            var folderKey = candidate.Folder.TrimEnd('\\', '/');
            if (existingFolders.Contains(folderKey)) continue;
            if (candidate.StoreId.Length > 0 && existingIds.Contains(candidate.Source + "|" + candidate.StoreId)) continue;

            _shown.Add(candidate);
            AddRow(candidate);
        }

        StatusText.Text = _shown.Count == 0
            ? "No installed store games were found."
            : _shown.Count + " game(s) found.";

        _busy = false;
        RescanButton.IsEnabled = true;
        SelectAllButton.IsEnabled = _shown.Count > 0;
        SelectNoneButton.IsEnabled = _shown.Count > 0;
        UpdateCount();
    }

    private void AddRow(StoreGameCandidate candidate)
    {
        var check = new CheckBox
        {
            Content = candidate.Name,
            FontWeight = FontWeights.SemiBold,
            IsChecked = false,
            Tag = candidate,
        };
        check.Checked += (_, _) => { candidate.IsSelected = true; UpdateCount(); };
        check.Unchecked += (_, _) => { candidate.IsSelected = false; UpdateCount(); };
        _boxes.Add(check);

        var info = new TextBlock
        {
            Text = candidate.Info,
            FontSize = 12,
            Foreground = (System.Windows.Media.Brush)FindResource("Text.Muted"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(26, 2, 0, 0),
        };

        var panel = new StackPanel();
        panel.Children.Add(check);
        panel.Children.Add(info);

        var card = new Border
        {
            Background = (System.Windows.Media.Brush)FindResource("Surface.Card"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("Border.Card"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = panel,
        };

        RowsPanel.Children.Add(card);
    }

    private void UpdateCount()
    {
        var count = _boxes.Count(b => b.IsChecked == true);
        CountText.Text = count == 0 ? "" : count + " selected";
        AddButton.IsEnabled = count > 0 && !_busy;
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var box in _boxes) box.IsChecked = true;
    }

    private void SelectNone_Click(object sender, RoutedEventArgs e)
    {
        foreach (var box in _boxes) box.IsChecked = false;
    }

    private async void Rescan_Click(object sender, RoutedEventArgs e)
    {
        await ScanAsync();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var selected = _boxes.Where(b => b.IsChecked == true)
            .Select(b => b.Tag as StoreGameCandidate)
            .Where(c => c is not null)
            .Select(c => c!)
            .ToList();
        if (selected.Count == 0) return;

        var usedIds = new HashSet<string>(_existing.Select(g => g.Id ?? ""), StringComparer.OrdinalIgnoreCase);
        var usedFolders = new HashSet<string>(
            _existing.Where(g => !string.IsNullOrWhiteSpace(g.Folder)).Select(g => g.Folder.TrimEnd('\\', '/')),
            StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in selected)
        {
            var folder = candidate.Folder.TrimEnd('\\', '/');
            if (!usedFolders.Add(folder)) continue;

            var baseId = PortScanner.MakeId(candidate.Name);
            var id = baseId;
            var number = 2;
            while (!usedIds.Add(id)) id = baseId + "-" + number++;

            Added.Add(new GameEntry
            {
                Id = id,
                Name = candidate.Name,
                Folder = candidate.Folder,
                Exe = candidate.Exe,
                LaunchUri = candidate.LaunchUri,
                Source = candidate.Source,
                StoreId = candidate.StoreId,
                Version = candidate.Version,
                InstallSizeBytes = candidate.InstallSizeBytes,
                Description = candidate.Description,
                Added = DateTime.Now,
                CompletionStatus = "Not Played",
                Ports = PortScanner.SeedFromRoot(candidate.Folder),
            });
        }

        if (Added.Count == 0)
        {
            StatusText.Text = "Those games are already in the list.";
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
