using System.Windows;
using System.Windows.Controls;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

/// <summary>The first-run setup guide: theme, update and save choices, then optional import of installed store games.</summary>
public partial class FirstRunWindow : Window
{
    private readonly AppSettings _settings;
    private readonly List<GameEntry> _existing;
    private readonly List<(StoreGameCandidate Candidate, CheckBox Box)> _candidates = new();
    private int _step = 1;
    private bool _scanning;

    /// <summary>The games chosen in step 2, ready to add to the library.</summary>
    public List<GameEntry> Added { get; private set; } = new();

    public FirstRunWindow(AppSettings settings, IEnumerable<GameEntry> existing)
    {
        InitializeComponent();
        _settings = settings;
        _existing = existing.Where(g => g is not null).ToList();

        var themes = ThemeService.AvailableThemes();
        if (!themes.Contains(settings.Theme, StringComparer.OrdinalIgnoreCase)) themes.Add(settings.Theme);
        ThemeBox.ItemsSource = themes;
        ThemeBox.SelectedItem = themes.FirstOrDefault(t => t.Equals(settings.Theme, StringComparison.OrdinalIgnoreCase)) ?? themes.FirstOrDefault();
        UpdatesBox.IsChecked = settings.CheckUpdatesOnStart;
        BackupBox.IsChecked = settings.BackupSavesOnExit;

        ShowStep();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void ShowStep()
    {
        StepOnePanel.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        StepTwoPanel.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        StepThreePanel.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;

        StepLabel.Text = "STEP " + _step + " OF 3";
        HeadingText.Text = _step switch
        {
            1 => "Welcome to Doudi Launcher",
            2 => "Bring in your games",
            _ => "All set",
        };
        BackButton.Visibility = _step > 1 ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Content = _step < 3 ? "Next" : "Finish";
        SkipButton.Visibility = _step < 3 ? Visibility.Visible : Visibility.Collapsed;

        if (_step == 3)
        {
            var theme = ThemeBox.SelectedItem as string ?? _settings.Theme;
            var picked = _candidates.Count(c => c.Box.IsChecked == true);
            var gamesText = picked > 0
                ? picked + (picked == 1 ? " installed game will be added." : " installed games will be added.")
                : "No installed games will be added now. Use + Add game or Import installed games later.";
            ReadyText.Text = "Theme: " + theme + "\nUpdates: " + (UpdatesBox.IsChecked == true ? "checked on start" : "off") +
                             "\nSave backups: " + (BackupBox.IsChecked == true ? "on" : "off") +
                             "\n" + gamesText;
        }
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step < 3)
        {
            _step++;
            ShowStep();
            return;
        }

        // Finish: apply the settings to the shared object and build the chosen games.
        _settings.Theme = ThemeBox.SelectedItem as string ?? _settings.Theme;
        _settings.CheckUpdatesOnStart = UpdatesBox.IsChecked == true;
        _settings.BackupSavesOnExit = BackupBox.IsChecked == true;
        _settings.FirstRunDone = true;

        var picked = _candidates.Where(c => c.Box.IsChecked == true).Select(c => c.Candidate).ToList();
        Added = StoreImportService.CreateEntries(_existing, picked);
        DialogResult = true;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 1)
        {
            _step--;
            ShowStep();
        }
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        // Skipping still applies the theme choice, so the window matches what the user picked.
        _settings.Theme = ThemeBox.SelectedItem as string ?? _settings.Theme;
        DialogResult = false;
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (_scanning) return;
        _scanning = true;
        ScanButton.IsEnabled = false;
        ScanStatus.Text = "Scanning installed stores...";
        CandidatesPanel.Children.Clear();
        _candidates.Clear();

        try
        {
            var found = await Task.Run(StoreScanner.ScanAll);
            var existingFolders = new HashSet<string>(
                _existing.Where(g => !string.IsNullOrWhiteSpace(g.Folder)).Select(g => g.Folder.TrimEnd('\\', '/')),
                StringComparer.OrdinalIgnoreCase);
            var existingKeys = new HashSet<string>(
                _existing.Where(g => !string.IsNullOrWhiteSpace(g.Source) && !string.IsNullOrWhiteSpace(g.StoreId))
                    .Select(g => g.Source + "|" + g.StoreId),
                StringComparer.OrdinalIgnoreCase);

            foreach (var candidate in found)
            {
                var folderKey = (candidate.Folder ?? "").TrimEnd('\\', '/');
                if (folderKey.Length == 0 || existingFolders.Contains(folderKey)) continue;
                if (candidate.StoreId.Length > 0 && existingKeys.Contains(candidate.Source + "|" + candidate.StoreId)) continue;

                var box = new CheckBox
                {
                    Content = candidate.Name,
                    FontWeight = FontWeights.SemiBold,
                    IsChecked = false,
                    Tag = candidate,
                    ToolTip = "Tick to add " + candidate.Name + " to your library.",
                };
                var info = new TextBlock
                {
                    Text = candidate.Info,
                    FontSize = 11,
                    Foreground = (System.Windows.Media.Brush)FindResource("Text.Muted"),
                    Margin = new Thickness(24, 2, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                var panel = new StackPanel();
                panel.Children.Add(box);
                panel.Children.Add(info);
                CandidatesPanel.Children.Add(new Border
                {
                    Background = (System.Windows.Media.Brush)FindResource("Surface.Elevated"),
                    BorderBrush = (System.Windows.Media.Brush)FindResource("Border.Card"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 6),
                    Child = panel,
                });
                _candidates.Add((candidate, box));
            }

            ScanStatus.Text = _candidates.Count > 0
                ? _candidates.Count + " game(s) found. Tick the ones to add."
                : found.Count > 0
                    ? "All installed store games are already in your library."
                    : "No installed store games were found. You can add games later.";
        }
        catch (Exception ex)
        {
            App.Log(ex, "first run: scan");
            ScanStatus.Text = "The scan failed. You can try again later in Import installed games.";
        }
        finally
        {
            _scanning = false;
            ScanButton.IsEnabled = true;
        }
    }
}
