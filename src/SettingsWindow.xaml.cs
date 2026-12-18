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
    private bool _libraryBusy;

    public bool SettingsSaved { get; private set; }
    public bool EmulatorsChanged { get; private set; }
    public bool LibraryRestored => _restored;

    public SettingsWindow(AppSettings settings, bool gamesRunning = false)
    {
        InitializeComponent();
        _settings = settings;
        _gamesRunning = gamesRunning;
        UpdateRestoreState();

        var themes = ThemeService.AvailableThemes();
        if (!themes.Contains(settings.Theme, StringComparer.OrdinalIgnoreCase)) themes.Add(settings.Theme);
        ThemeBox.ItemsSource = themes;
        ThemeBox.SelectedItem = themes.FirstOrDefault(t => t.Equals(settings.Theme, StringComparison.OrdinalIgnoreCase)) ?? "Dark";

        ViewBox.ItemsSource = new[] { "Details", "Grid", "List", "Board" };
        ViewBox.SelectedItem = new[] { "Details", "Grid", "List", "Board" }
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
        SaveBackupBox.IsChecked = settings.BackupSavesOnExit;
        AutoSyncBox.IsChecked = settings.AutoSync;
        UpdatesBox.IsChecked = settings.CheckUpdatesOnStart;
        SyncBox.Text = settings.SyncFolder;
        SyncBox.TextChanged += (_, _) => UpdateSyncState();
        UpdateSyncState();
        IgdbIdBox.Text = settings.IgdbClientId;
        IgdbSecretBox.Text = settings.IgdbClientSecret;
        StartWithWindowsBox.IsChecked = SystemTools.StartsWithWindows();

        AboutText.Text = "Doudi Launcher " + BackupService.BuildVersion() +
                         "  ·  one file, no installer, data stays local.\nData folder: " + AppPaths.DataDir +
                         "\nThe code is under the MIT license (see LICENSE).";
        LibraryStatusText.Text = "";
    }

    private bool SyncFolderReady => SyncBox.Text.Trim().Length > 0 && Directory.Exists(SyncBox.Text.Trim());

    /// <summary>The two-way sync button needs a folder that exists, and its tooltip says what is missing.</summary>
    private void UpdateSyncState()
    {
        if (SyncNowButton is null || SyncBox is null) return;
        var ready = SyncFolderReady;
        SyncNowButton.IsEnabled = !_libraryBusy && ready;
        SyncNowButton.ToolTip = _libraryBusy
            ? "Wait for the current library task to finish."
            : ready ? "Merge games and files with this folder in both directions."
            : SyncBox.Text.Trim().Length == 0 ? "Type the sync folder first, then sync." : "This sync folder does not exist. Pick an existing folder first.";
    }

    private async void SyncNow_Click(object sender, RoutedEventArgs e)
    {
        if (_libraryBusy) return;
        if (!SyncFolderReady)
        {
            UpdateSyncState();
            return;
        }

        SetLibraryBusy(true);
        LibraryStatusText.Text = "Syncing with the folder in both directions...";
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);

        try
        {
            var folder = SyncBox.Text.Trim();
            var outcome = await System.Threading.Tasks.Task.Run(() => SyncService.SyncWithFolder(folder));
            LibraryStatusText.Text = outcome.Summary + (outcome.ChangedLocal ? " Press Close, then reload the library (F5) to see the changes from the folder." : "");
            SyncFolderMerged = SyncFolderMerged || outcome.ChangedLocal;
        }
        catch (Exception ex)
        {
            LibraryStatusText.Text = "Sync failed. Check that the folder exists and is writable, then try again. Details: " + ex.Message;
        }
        finally
        {
            SetLibraryBusy(false);
        }
    }

    /// <summary>True when a two-way sync changed the local library.</summary>
    public bool SyncFolderMerged { get; private set; }

    private void Updates_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new UpdateWindow { Owner = this };
        dialog.ShowDialog();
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

    private void UpdateRestoreState()
    {
        if (RestoreButton is null || RestoreHintText is null) return;

        RestoreButton.IsEnabled = !_gamesRunning && !_libraryBusy;
        RestoreHintText.Text = _gamesRunning
            ? "Close running games and ports to restore a backup, then open Settings again."
            : "This replaces games, settings, emulators and artwork with the backup. A safety copy is saved first.";
        RestoreButton.ToolTip = _gamesRunning
            ? "Close running games and ports first."
            : "Restore the library from a backup file.";
    }

    private void SetLibraryBusy(bool busy)
    {
        _libraryBusy = busy;
        if (BackupButton is not null) BackupButton.IsEnabled = !busy;
        if (LibraryProgress is not null) LibraryProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        UpdateRestoreState();
        UpdateSyncState();
    }

    private async void Backup_Click(object sender, RoutedEventArgs e)
    {
        if (_libraryBusy) return;
        Directory.CreateDirectory(AppPaths.BackupsDir);

        var dialog = new SaveFileDialog
        {
            Title = "Back up the library",
            Filter = "Backup (*.zip)|*.zip",
            InitialDirectory = Path.GetFullPath(AppPaths.BackupsDir),
            FileName = "DoudiBackup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip",
        };

        if (dialog.ShowDialog(this) != true) return;

        SetLibraryBusy(true);
        LibraryStatusText.Text = "Creating the backup...";
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);

        try
        {
            var fileName = dialog.FileName;
            var count = await System.Threading.Tasks.Task.Run(() => BackupService.CreateBackup(fileName));
            LibraryStatusText.Text = "Backup saved: " + count + " file(s) in " + Path.GetFileName(fileName);
        }
        catch (Exception ex)
        {
            LibraryStatusText.Text = "Backup failed. Check that the folder is writable and has free space, then try again. Details: " + ex.Message;
        }
        finally
        {
            SetLibraryBusy(false);
        }
    }

    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (_libraryBusy) return;
        if (_gamesRunning)
        {
            UpdateRestoreState();
            LibraryStatusText.Text = "Close running games and ports to restore a backup.";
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

        SetLibraryBusy(true);
        LibraryStatusText.Text = "Restoring the backup...";
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);

        try
        {
            var fileName = dialog.FileName;
            var message = await System.Threading.Tasks.Task.Run(() => BackupService.RestoreBackup(fileName));
            _restored = true;
            SettingsSaved = true;
            EmulatorsChanged = true;
            MessageBox.Show(this, message + "\n\nThe window will now reload the library.", "Restore backup",
                MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            LibraryStatusText.Text = "Restore failed. Close programs that use the library files, then try again. Details: " + ex.Message;
        }
        finally
        {
            if (!_restored) SetLibraryBusy(false);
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

    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        var log = Path.Combine(AppPaths.DataDir, "app.log");
        if (!File.Exists(log))
        {
            MessageBox.Show(this, "No app.log yet. It is created after the first start or error.", "App log",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(log) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Could not open app.log. Open the data folder and open app.log by hand.\n\n" + ex.Message,
                "App log", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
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
        _settings.BackupSavesOnExit = SaveBackupBox.IsChecked == true;
        _settings.AutoSync = AutoSyncBox.IsChecked == true;
        _settings.CheckUpdatesOnStart = UpdatesBox.IsChecked == true;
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
            LibraryStatusText.Text = "Settings could not be saved. Close programs that read settings.json, then press Save settings again. Details: " + ex.Message;
            return;
        }

        SettingsSaved = true;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
