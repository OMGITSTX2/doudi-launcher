using System.Windows;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly bool _gamesRunning;
    private bool _restored;

    public bool SettingsSaved { get; private set; }
    public bool EmulatorsChanged { get; private set; }
    public bool LibraryRestored => _restored;

    public SettingsWindow(AppSettings settings, bool gamesRunning = false)
    {
        InitializeComponent();
        _settings = settings;
        _gamesRunning = gamesRunning;

        var themes = ThemeService.AvailableThemes();
        if (!themes.Contains(settings.Theme, StringComparer.OrdinalIgnoreCase)) themes.Add(settings.Theme);
        ThemeBox.ItemsSource = themes;
        ThemeBox.SelectedItem = themes.FirstOrDefault(t => t.Equals(settings.Theme, StringComparison.OrdinalIgnoreCase)) ?? "Dark";

        ViewBox.ItemsSource = new[] { "Details", "Grid", "List" };
        ViewBox.SelectedItem = new[] { "Details", "Grid", "List" }
            .FirstOrDefault(v => v.Equals(settings.ViewMode, StringComparison.OrdinalIgnoreCase)) ?? "Details";

        GroupBox.ItemsSource = GameFiltering.GroupKeys;
        GroupBox.SelectedItem = GameFiltering.GroupKeys
            .FirstOrDefault(g => g.Equals(settings.GroupBy, StringComparison.OrdinalIgnoreCase)) ?? "None";

        ShowHiddenBox.IsChecked = settings.ShowHidden;
        MinimizeTrayBox.IsChecked = settings.MinimizeToTray;
        CloseTrayBox.IsChecked = settings.CloseToTray;
        HideOnLaunchBox.IsChecked = settings.HideOnLaunch;
        PerformanceModeBox.IsChecked = settings.GamePerformanceMode;
        StartFullscreenBox.IsChecked = settings.StartFullscreen;
        StartMinimizedBox.IsChecked = settings.StartMinimized;
        NotifyBox.IsChecked = settings.NotifyOnExit;
        ConfirmExitBox.IsChecked = settings.ConfirmOnExit;
        FullscreenControllerBox.IsChecked = settings.FullscreenController;
        AutoBackupBox.IsChecked = settings.AutoBackup;
        AutoSyncBox.IsChecked = settings.AutoSync;
        SyncBox.Text = settings.SyncFolder;
        IgdbIdBox.Text = settings.IgdbClientId;
        IgdbSecretBox.Text = settings.IgdbClientSecret;
        StartWithWindowsBox.IsChecked = SystemTools.StartsWithWindows();

        AboutText.Text = "Doudi Launcher " + BackupService.BuildVersion() +
                         "  ·  one file, no installer, data stays local.\nData folder: " + AppPaths.DataDir +
                         "\nThe code is under the MIT license (see LICENSE).";
        LibraryStatusText.Text = "";
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void BrowseSync_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the sync folder" };
        if (Directory.Exists(SyncBox.Text)) dialog.InitialDirectory = SyncBox.Text;
        if (dialog.ShowDialog(this) == true) SyncBox.Text = dialog.FolderName;
    }

    private void Backup_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppPaths.BackupsDir);

        var dialog = new SaveFileDialog
        {
            Title = "Back up the library",
            Filter = "Backup (*.zip)|*.zip",
            InitialDirectory = Path.GetFullPath(AppPaths.BackupsDir),
            FileName = "DoudiBackup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip",
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var count = BackupService.CreateBackup(dialog.FileName);
            LibraryStatusText.Text = "Backup saved: " + count + " file(s) in " + Path.GetFileName(dialog.FileName);
        }
        catch (Exception ex)
        {
            LibraryStatusText.Text = "Backup failed. " + ex.Message;
        }
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (_gamesRunning)
        {
            LibraryStatusText.Text = "Close running games and ports before restoring a backup.";
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Restore a backup",
            Filter = "Backup (*.zip)|*.zip|All files (*.*)|*.*",
        };

        if (dialog.ShowDialog(this) != true) return;

        var answer = MessageBox.Show(this,
            "Restore this backup?\n\nThe current library, settings and artwork are replaced. A safety copy of the current library is saved first.",
            "Restore backup", MessageBoxButton.YesNo, MessageBoxImage.Warning);

        if (answer != MessageBoxResult.Yes) return;

        try
        {
            var message = BackupService.RestoreBackup(dialog.FileName);
            _restored = true;
            SettingsSaved = true;
            EmulatorsChanged = true;
            MessageBox.Show(this, message + "\n\nThe window will now reload the library.", "Restore backup",
                MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            LibraryStatusText.Text = "Restore failed. " + ex.Message;
        }
    }

    private void Emulators_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new EmulatorsWindow { Owner = this };
        if (dialog.ShowDialog() == true) EmulatorsChanged = true;
    }

    private void OpenData_Click(object sender, RoutedEventArgs e) => SystemTools.OpenFolder(AppPaths.DataDir);
    private void OpenThemes_Click(object sender, RoutedEventArgs e) => SystemTools.OpenFolder(AppPaths.ThemesDir);

    private void OpenBackups_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppPaths.BackupsDir);
        SystemTools.OpenFolder(AppPaths.BackupsDir);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_restored)
        {
            DialogResult = true;
            return;
        }

        _settings.Theme = ThemeBox.SelectedItem as string ?? "Dark";
        _settings.ViewMode = ViewBox.SelectedItem as string ?? "Details";
        _settings.GroupBy = GroupBox.SelectedItem as string ?? "None";
        _settings.ShowHidden = ShowHiddenBox.IsChecked == true;
        _settings.MinimizeToTray = MinimizeTrayBox.IsChecked == true;
        _settings.CloseToTray = CloseTrayBox.IsChecked == true;
        _settings.HideOnLaunch = HideOnLaunchBox.IsChecked == true;
        _settings.GamePerformanceMode = PerformanceModeBox.IsChecked == true;
        _settings.StartFullscreen = StartFullscreenBox.IsChecked == true;
        _settings.StartMinimized = StartMinimizedBox.IsChecked == true;
        _settings.NotifyOnExit = NotifyBox.IsChecked == true;
        _settings.ConfirmOnExit = ConfirmExitBox.IsChecked == true;
        _settings.FullscreenController = FullscreenControllerBox.IsChecked == true;
        _settings.AutoBackup = AutoBackupBox.IsChecked == true;
        _settings.AutoSync = AutoSyncBox.IsChecked == true;
        _settings.SyncFolder = SyncBox.Text.Trim();
        _settings.IgdbClientId = IgdbIdBox.Text.Trim();
        _settings.IgdbClientSecret = IgdbSecretBox.Text.Trim();

        try
        {
            var startWithWindows = StartWithWindowsBox.IsChecked == true;
            if (startWithWindows != SystemTools.StartsWithWindows()) SystemTools.SetStartWithWindows(startWithWindows);

            Store.SaveSettings(_settings);
            ThemeService.Apply(_settings.Theme);
        }
        catch (Exception ex)
        {
            LibraryStatusText.Text = "Settings could not be saved. " + ex.Message;
            return;
        }

        SettingsSaved = true;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
