using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace DoudiLauncher;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private GameEntry? _game;
    private PortEntry? _port;

    private AppSettings _settings = new();
    private List<EmulatorEntry> _emulators = new();
    private LibraryFilter _filter = new();
    private string _viewMode = "Details";
    private List<GameEntry> _visibleGames = new();

    private readonly Dictionary<GameEntry, RunState> _gameRuns = new();
    private readonly Dictionary<PortEntry, RunState> _portRuns = new();

    private TrayService? _tray;
    private string _trayStatus = "";
    private DispatcherTimer? _tickTimer;
    private DispatcherTimer? _snackTimer;
    private DispatcherTimer? _warmUpTimer;
    private DispatcherTimer? _backupTimer;
    private DispatcherTimer? _cloudTimer;
    private DispatcherTimer? _cloudDebounce;
    private bool _cloudSyncing;
    private bool _performanceModeActive;
    private bool _warmUpPending;
    private bool _autoBackupPending;
    private DateTime _lastQuietSave = DateTime.UtcNow;
    private bool _loadingFilters = true;
    private bool _exiting;
    private bool _fullscreenOpen;
    private bool _paletteOpen;
    private bool _healthOpen;
    private GameEntry? _returnToFullscreen;
    private GameEntry? _noticeGame;
    private bool _loadingProfile;
    private UpdateInfo? _availableUpdate;
    private DispatcherTimer? _updateTimer;
    private bool _updateDialogOpen;
    private readonly HashSet<GameEntry> _launchingGames = new();
    private bool _trayHintShown;
    private string _pillMode = "";
    private TranslateTransform? _playShift;
    private TranslateTransform? _playLabelShift;
    private string? _favoriteKey;
    private bool? _favoriteShown;
    private string _lastListSignature = "";
    private string _lastContentSignature = "";
    private readonly HashSet<GameEntry> _bulkSelected = new();
    private string _activePresetName = "";
    private string _trayQuickSignature = "";
    private bool _firstRunShown;
    private HwndSource? _hwndSource;
    private const int HotkeyScreenshot = 0xD0D1;
    private const int WmHotkey = 0x0312;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private sealed class RunState
    {
        public Process? Process;
        public int ProcessId;
        public long ProcessStartUtcTicks;
        public DateTime StartLocal;
        public DateTime LastTickUtc;
        public long SessionSeconds;
        public bool ExternalUri;
        public bool StoppedByUser;
    }

    public ObservableCollection<GameEntry> Games { get; } = new();

    /// <summary>The ports of the selected game, shown as cards.</summary>
    public ObservableCollection<PortEntry> Ports { get; } = new();

    public bool HasGames => Games.Count > 0;

    public bool HasVisibleGames => _visibleGames.Count > 0;

    /// <summary>The picture of the banner: the port's picture, or the game's.</summary>
    public ImageSource? HeroImage => _game is null ? null : GameArt.Artwork(_game, _port?.ArtIndex ?? -1);

    public string HeroLabel => _port is null ? "GAME" : "SELECTED PORT";

    public string HeroTitle => _port?.Name ?? _game?.Name ?? "";

    public string HeroStatus => _port?.Status ?? _game?.Status ?? "";

    public string HeroDescription => _port is not null
        ? _port.Description
        : _game is null
            ? ""
            : !string.IsNullOrWhiteSpace(_game.Description)
                ? _game.Description
                : _game.Summary;

    public string HeroRunningInfo
    {
        get
        {
            if (_port is not null) return "";
            if (_game is null) return "";

            if (_gameRuns.TryGetValue(_game, out var state))
                return "Playing for " + DisplayText.Running(DateTime.Now - state.StartLocal) +
                       "  ·  " + _game.PlaytimeDisplay;

            return _game.RunningInfo;
        }
    }

    public bool CanPlay => _game?.CanPlay == true;

    public bool IsGameRunning => _game is not null && _gameRuns.ContainsKey(_game);

    /// <summary>False for a game that a port starts. Then the banner has no Play button over the artwork.</summary>
    public bool ShowPlayButton => _game is not null && !_game.HidePlay;

    public string PlayLabel => IsGameRunning ? "■   Stop" : "▶   Play";

    /// <summary>Explains what the Play button does, and what is missing when it cannot start yet.</summary>
    public string PlayToolTip
    {
        get
        {
            if (_game is null) return "Pick a game first.";
            if (IsGameRunning) return "Stop " + _game.Name + ".";
            if (_game.HasEmulator && !_game.HasImage) return "Pick the game image first. Click Play to choose it.";
            if (!_game.CanPlay) return "This game has no exe yet. Click Play to pick it, or use Edit.";
            return "Start " + _game.Name + ".";
        }
    }

    /// <summary>The version of this build, for example v3.4.0. It comes from the project file.</summary>
    public string AppVersion => FormatVersion();

    public static string FormatVersion()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;

        return version is null
            ? ""
            : "v" + version.Major + "." + version.Minor + "." + Math.Max(0, version.Build);
    }

    /// <summary>The icon in the sidebar: the private picture when the build has one, else the doodle.</summary>
    public ImageSource? AppIcon => _appIcon ??= LoadAppIcon();

    private static ImageSource? _appIcon;

    private static ImageSource? LoadAppIcon()
    {
        foreach (var path in new[] { "Assets/DoudiIcon.private.png", "Assets/DoudiIcon.png" })
        {
            try
            {
                var image = new BitmapImage(new Uri("pack://application:,,,/" + path, UriKind.Absolute));
                image.Freeze();
                return image;
            }
            catch (Exception)
            {
                // The build has no such picture. Try the next one.
            }
        }

        return null;
    }

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        PlayButton.RenderTransform = _playShift = new TranslateTransform();
        PlayButtonLabel.RenderTransform = _playLabelShift = new TranslateTransform();
        Loaded += OnLoaded;
        Activated += (_, _) => EnsureTickTimer();
        Deactivated += (_, _) => EnsureTickTimer();
        UpdateFiltersButtonState();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);

        // F12 captures a screenshot even when the launcher is hidden during a game.
        try
        {
            _hwndSource = PresentationSource.FromVisual(this) as HwndSource;
            if (_hwndSource is not null)
            {
                _hwndSource.AddHook(WndProc);
                RegisterHotKey(_hwndSource.Handle, HotkeyScreenshot, 0x4000, 0x7B);
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "hotkey: could not register F12");
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyScreenshot)
        {
            handled = true;
            if (!Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(new Action(CaptureScreenshotForActive));
        }

        return IntPtr.Zero;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.Log("window: loaded");

        _settings = Store.LoadSettings();
        _viewMode = _settings.ViewMode;
        _emulators = Store.LoadEmulators();
        ApplyWindowBounds();

        // No game is made for the user: the list starts empty until a game folder is added.
        var games = Store.LoadGames() ?? new List<GameEntry>();
        foreach (var game in games) Games.Add(game);

        _loadingFilters = true;
        BuildFilterOptions();
        BuildSortAndGroup();
        LoadPresetList();
        ApplySettingsControls();
        _loadingFilters = false;

        var selected = Games.FirstOrDefault(g =>
                           string.Equals(g.Id, _settings.LastGameId, StringComparison.OrdinalIgnoreCase))
                       ?? Games.FirstOrDefault();

        SetSelectedGame(selected);
        ReadFilterFromControls();
        _visibleGames = GameFiltering.Apply(Games, _settings, _filter);

        if (_game is not null && !_visibleGames.Contains(_game)) SetSelectedGame(_visibleGames.FirstOrDefault());
        if (_game is null && _visibleGames.Count > 0) SetSelectedGame(_visibleGames[0]);

        RefreshUi();
        SetupTray();
        SyncService.ConflictResolver = ResolveSyncConflicts;

        // Artwork warm-up and the daily backup wait a little, so they never compete with a game that starts with the app.
        _warmUpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _warmUpTimer.Tick += (_, _) => { _warmUpTimer?.Stop(); QueueWarmUp(); };
        _warmUpTimer.Start();
        _backupTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _backupTimer.Tick += (_, _) => { _backupTimer?.Stop(); QueueAutoBackup(); };
        _backupTimer.Start();

        // Cloud sync: one check soon after start, every 5 minutes, and a few seconds after every local save.
        CloudSyncService.SyncRequested += OnCloudSyncRequested;
        var cloudStart = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        cloudStart.Tick += (_, _) => { cloudStart.Stop(); _ = RunCloudSyncAsync(false); };
        cloudStart.Start();
        _cloudTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
        _cloudTimer.Tick += (_, _) => _ = RunCloudSyncAsync(false);
        _cloudTimer.Start();
        _cloudDebounce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _cloudDebounce.Tick += (_, _) => { _cloudDebounce?.Stop(); _ = RunCloudSyncAsync(false); };

        // Update check waits a few seconds, so it never slows the first paint.
        _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _updateTimer.Tick += (_, _) =>
        {
            _updateTimer?.Stop();
            if (_settings.CheckUpdatesOnStart) _ = CheckForUpdatesAsync(silent: true);
        };
        _updateTimer.Start();

        // The tick timer only runs while a game or port is running.
        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tickTimer.Tick += Tick_Timer;

        // Continue the play time of games that were running when the launcher last closed or stopped.
        RecoverRunningSessions();

        // The welcome guide runs once on a fresh install, after the window is ready.
        Dispatcher.BeginInvoke(new Action(ShowFirstRunGuide), DispatcherPriority.ApplicationIdle);

        App.Log("window: ready with " + Games.Count + " game(s)");
    }

    private bool AnyRunActive => _gameRuns.Count > 0 || _portRuns.Count > 0;

    private void EnsureTickTimer()
    {
        if (_tickTimer is null) return;

        if (!AnyRunActive)
        {
            _tickTimer.Stop();
            return;
        }

        var activeWindow = IsVisible && WindowState != WindowState.Minimized && IsActive;
        var interval = PerformanceService.TickInterval(activeWindow, true);
        if (_tickTimer.Interval != interval) _tickTimer.Interval = interval;
        if (!_tickTimer.IsEnabled) _tickTimer.Start();
    }

    private void UpdatePerformanceMode()
    {
        var active = PerformanceService.ShouldUseGameMode(_settings.GamePerformanceMode, _gameRuns.Count, _portRuns.Count);
        if (active == _performanceModeActive) return;

        _performanceModeActive = active;
        PerformanceService.SetGameMode(active);
    }

    private void QueueWarmUp()
    {
        if (AnyRunActive)
        {
            _warmUpPending = true;
            return;
        }

        _warmUpPending = false;
        _ = GameArt.WarmUpAsync(Games);
    }

    private void QueueAutoBackup()
    {
        if (AnyRunActive)
        {
            _autoBackupPending = true;
            return;
        }

        _autoBackupPending = false;
        _ = Task.Run(() => BackupService.AutoBackupIfDue());
    }

    private void ResumeDeferredStartupWork()
    {
        if (AnyRunActive) return;
        if (_warmUpPending) QueueWarmUp();
        if (_autoBackupPending) QueueAutoBackup();
    }

    /// <summary>Handles --fullscreen, --minimized, --game &lt;id or name&gt;, --play, --view and --search, plus the matching settings.</summary>
    public void ApplyStartupArgs(string[] args)
    {
        var wantFullscreen = false;
        var wantMinimized = false;
        var wantPlay = false;
        var wantedGame = "";
        var wantedView = "";
        var wantedSearch = "";

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i].Trim();
            if (arg.Equals("--fullscreen", StringComparison.OrdinalIgnoreCase)) wantFullscreen = true;
            else if (arg.Equals("--minimized", StringComparison.OrdinalIgnoreCase)) wantMinimized = true;
            else if (arg.Equals("--play", StringComparison.OrdinalIgnoreCase)) wantPlay = true;
            else if (arg.Equals("--game", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) wantedGame = args[++i];
            else if (arg.StartsWith("--game=", StringComparison.OrdinalIgnoreCase)) wantedGame = arg[7..];
            else if (arg.Equals("--view", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) wantedView = args[++i];
            else if (arg.StartsWith("--view=", StringComparison.OrdinalIgnoreCase)) wantedView = arg[7..];
            else if (arg.Equals("--search", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) wantedSearch = args[++i];
            else if (arg.StartsWith("--search=", StringComparison.OrdinalIgnoreCase)) wantedSearch = arg[9..];
        }

        if (wantedView.Length > 0)
        {
            var view = wantedView.Equals("grid", StringComparison.OrdinalIgnoreCase) ? "Grid"
                : wantedView.Equals("list", StringComparison.OrdinalIgnoreCase) ? "List"
                : wantedView.Equals("details", StringComparison.OrdinalIgnoreCase) ? "Details"
                : "";
            if (view.Length > 0) SetViewMode(view, remember: false);
        }

        if (wantedSearch.Length > 0)
        {
            FilterPanel.Visibility = Visibility.Visible;
            SearchBox.Text = wantedSearch;
            SearchBox.CaretIndex = SearchBox.Text.Length;
            ApplyFilters();
        }

        GameEntry? target = null;
        if (wantedGame.Length > 0)
        {
            target = Games.FirstOrDefault(g =>
                         g.Id.Equals(wantedGame, StringComparison.OrdinalIgnoreCase) ||
                         g.Name.Equals(wantedGame, StringComparison.OrdinalIgnoreCase))
                     ?? Games.FirstOrDefault(g => g.Name.Contains(wantedGame, StringComparison.OrdinalIgnoreCase));

            if (target is not null)
            {
                if (!_visibleGames.Contains(target))
                {
                    ClearFilterControls();
                    _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
                }

                SelectGame(target);
            }
            else
            {
                ShowSnackbar("No game found with the name or id \"" + wantedGame + "\".");
            }
        }

        if (wantPlay && (wantedGame.Length == 0 || target is not null))
        {
            var play = target ?? _game;
            if (play is not null)
            {
                if (play.CanPlay && !_gameRuns.ContainsKey(play))
                    _ = PlayGameAsync(play);
                else if (!play.CanPlay)
                    ShowSnackbar(play.Name + " needs an exe or a game image before it can start.");
            }
        }

        if (wantMinimized || _settings.StartMinimized)
        {
            if (_tray is not null)
            {
                HideToTray();
            }
            else
            {
                WindowState = WindowState.Minimized;
            }
        }

        if (wantFullscreen || _settings.StartFullscreen)
        {
            Dispatcher.BeginInvoke(new Action(() => OpenFullscreen()), DispatcherPriority.ApplicationIdle);
        }
    }

    // ---------------------------------------------------------------- tray and window state

    private void SetupTray()
    {
        if (_tray is not null) return;

        try
        {
            _tray = new TrayService(
                ShowFromTray,
                ExitFromTray,
                () => { ShowFromTray(); _ = PickRandomAsync(); },
                () => { ShowFromTray(); OpenFullscreen(); },
                () => { ShowFromTray(); OpenSettings(); });
        }
        catch (Exception ex)
        {
            App.Log(ex, "tray: could not create the notification icon");
        }

        UpdateTrayStatus();
        UpdateTrayQuickMenu();
    }

    /// <summary>Tray menu: recent games start without opening the window; Play next opens the chooser.</summary>
    private void UpdateTrayQuickMenu()
    {
        if (_tray is null) return;
        var recent = TrayService.RecentGames(Games, 5);
        var signature = string.Join("|", recent.Select(g => g.Id + ":" + g.Name)) + "|" + Games.Count;
        if (signature == _trayQuickSignature) return;
        _trayQuickSignature = signature;

        var items = new List<(string Label, Action Play)>();
        foreach (var game in recent)
        {
            var picked = game;
            items.Add((picked.Name, () => Dispatcher.BeginInvoke(new Action(() => _ = PlayGameFromTrayAsync(picked)))));
        }

        _tray.SetQuickGames(items, () => Dispatcher.BeginInvoke(new Action(() => { ShowFromTray(); OpenPlayNext(); })));
    }

    private async Task PlayGameFromTrayAsync(GameEntry game)
    {
        if (_gameRuns.ContainsKey(game)) return;
        if (!game.CanPlay)
        {
            ShowFromTray();
            SelectGame(game);
            await PlayGameAsync(game);
            return;
        }

        await StartGameAsync(game, forceAdmin: false);
    }

    private void HideToTray()
    {
        Hide();
        EnsureTickTimer();
        if (_settings.GamePerformanceMode) PerformanceService.TrimWorkingSet();

        if (!_trayHintShown && (_settings.CloseToTray || _settings.HideOnLaunch))
        {
            _trayHintShown = true;
            _tray?.ShowMessage("Doudi Launcher is still running", "Click the icon in the notification area to open the window again.");
        }
    }

    private void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Focus();
    }

    private void ExitFromTray()
    {
        _exiting = true;
        Close();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _settings.MinimizeToTray && _tray is not null)
            Dispatcher.BeginInvoke(new Action(HideToTray));
        EnsureTickTimer();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_exiting)
        {
            if (_settings.CloseToTray && _tray is not null)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            if (_settings.ConfirmOnExit && _gameRuns.Count + _portRuns.Count > 0)
            {
                var what = _gameRuns.Count > 0 && _portRuns.Count > 0 ? "A game or port is still running."
                    : _gameRuns.Count > 0 ? "A game is still running."
                    : "A port is still running.";
                var answer = MessageBox.Show(this,
                    what + " Exit Doudi Launcher anyway?\n\nThe running game or port keeps running.",
                    "Exit", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }
        }

        _exiting = true;
        FlushRunningTimes();
        _settings.LastGameId = _game?.Id ?? "";
        SaveWindowBounds();
        try
        {
            // Write the games first: SaveSettings also copies both files to the sync folder.
            Store.SaveGamesQuiet(Games);
            SaveRunningSessions();
            Store.SaveSettings(_settings);
        }
        catch (Exception ex)
        {
            App.Log(ex, "close: could not save the library");
        }

        _tray?.Dispose();
        _tray = null;
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        try
        {
            if (_hwndSource is not null)
            {
                UnregisterHotKey(_hwndSource.Handle, HotkeyScreenshot);
                _hwndSource.RemoveHook(WndProc);
                _hwndSource = null;
            }
        }
        catch (Exception) { }
        SyncService.ConflictResolver = null;
        _tickTimer?.Stop();
        _snackTimer?.Stop();
        _warmUpTimer?.Stop();
        _backupTimer?.Stop();
        _tray?.Dispose();
        _tray = null;
        Application.Current.Shutdown();
    }

    private void ApplyWindowBounds()
    {
        // On high-DPI displays WPF reports screen metrics in raw pixels. Convert them
        // to DIPs so Left/Top and Width/Height use the same units and the window fits.
        var dpi = VisualTreeHelper.GetDpi(this);
        var scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1;
        var scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1;
        var rawWork = SystemParameters.WorkArea;
        var work = new Rect(rawWork.Left / scaleX, rawWork.Top / scaleY,
            rawWork.Width / scaleX, rawWork.Height / scaleY);

        var width = Math.Min(_settings.WindowWidth, Math.Max(MinWidth, work.Width));
        var height = Math.Min(_settings.WindowHeight, Math.Max(MinHeight, work.Height));
        if (width < MinWidth) width = MinWidth;
        if (height < MinHeight) height = MinHeight;

        double? savedLeft = null;
        double? savedTop = null;
        if (_settings.HasWindowBounds)
        {
            var left = _settings.WindowLeft;
            var top = _settings.WindowTop;

            // Keep the title bar reachable when a monitor was removed.
            var virtualLeft = SystemParameters.VirtualScreenLeft / scaleX;
            var virtualTop = SystemParameters.VirtualScreenTop / scaleY;
            var virtualWidth = SystemParameters.VirtualScreenWidth / scaleX;
            var virtualHeight = SystemParameters.VirtualScreenHeight / scaleY;
            var visible = left + width > virtualLeft + 80 &&
                          left < virtualLeft + virtualWidth - 80 &&
                          top + 60 > virtualTop &&
                          top < virtualTop + virtualHeight - 60;

            if (visible)
            {
                // An older version could save a window partly off-screen on a high-DPI
                // display. If it overlaps the primary work area, fit it fully inside.
                var overlapsWork = left < work.Right && left + width > work.Left &&
                                   top < work.Bottom && top + height > work.Top;
                if (overlapsWork)
                {
                    var maxLeft = work.Left + Math.Max(0, work.Width - width);
                    var maxTop = work.Top + Math.Max(0, work.Height - height);
                    left = Math.Clamp(left, work.Left, maxLeft);
                    top = Math.Clamp(top, work.Top, maxTop);
                }

                savedLeft = left;
                savedTop = top;
            }
        }

        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = width;
        Height = height;
        Left = savedLeft ?? work.Left + Math.Max(0, (work.Width - width) / 2);
        Top = savedTop ?? work.Top + Math.Max(0, (work.Height - height) / 2);
        if (_settings.WindowMaximized) WindowState = WindowState.Maximized;
    }

    private void SaveWindowBounds()
    {
        // RestoreBounds holds the normal size and position also when the window is maximized.
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;

        if (bounds.IsEmpty || double.IsNaN(bounds.Left) || double.IsNaN(bounds.Top) ||
            double.IsInfinity(bounds.Left) || double.IsInfinity(bounds.Top) ||
            bounds.Width < MinWidth || bounds.Height < MinHeight)
        {
            return;
        }

        _settings.HasWindowBounds = true;
        _settings.WindowLeft = bounds.Left;
        _settings.WindowTop = bounds.Top;
        _settings.WindowWidth = bounds.Width;
        _settings.WindowHeight = bounds.Height;
        if (WindowState != WindowState.Minimized)
            _settings.WindowMaximized = WindowState == WindowState.Maximized;
    }

    private void FlushRunningTimes()
    {
        foreach (var pair in _gameRuns)
        {
            var added = CreditSeconds(pair.Value);
            pair.Key.PlaytimeSeconds += added;
        }

        foreach (var pair in _portRuns)
        {
            var added = CreditSeconds(pair.Value);
            pair.Key.PlaytimeSeconds += added;
        }
    }

    /// <summary>Saves the running games, so play time does not stop if the launcher closes or crashes.</summary>
    private void SaveRunningSessions()
    {
        var list = _gameRuns.Select(pair => new RunningSession
        {
            GameId = pair.Key.Id,
            ProcessId = pair.Value.ProcessId,
            ProcessStartUtcTicks = pair.Value.ProcessStartUtcTicks,
            StartUtc = pair.Value.StartLocal.ToUniversalTime(),
            LastSeenUtc = pair.Value.LastTickUtc,
            SessionSeconds = pair.Value.SessionSeconds,
            External = pair.Value.ExternalUri,
        }).ToList();

        RunningSessionService.Save(list);
    }

    /// <summary>
    /// Continues the sessions of games that were running when the launcher last closed or
    /// stopped. A game that still runs is watched again. A game that ended while the
    /// launcher was away gets its session closed at the last time the launcher saw it.
    /// </summary>
    private void RecoverRunningSessions()
    {
        var saved = RunningSessionService.Load();
        if (saved.Count == 0) return;

        var changed = false;
        var touched = false;
        var recoveries = RunningSessionService.PlanRecovery(saved, Games, RunningSessionService.IsStillRunning);

        foreach (var recovery in recoveries)
        {
            if (recovery.Game is null || recovery.Kind == RecoveryKind.Drop) continue;
            touched = true;

            if (recovery.Kind == RecoveryKind.Resume && TryResumeSession(recovery)) continue;

            FinishSavedSession(recovery);
            changed = true;
        }

        SaveRunningSessions();

        if (changed) Store.SaveGamesQuiet(Games);
        if (touched)
        {
            RefreshUi();
            NotifyHero();
        }
    }

    private bool TryResumeSession(RunningRecovery recovery)
    {
        var game = recovery.Game!;
        var session = recovery.Session;

        try
        {
            var process = Process.GetProcessById(session.ProcessId);
            if (process.HasExited)
            {
                process.Dispose();
                return false;
            }

            var state = new RunState
            {
                StartLocal = session.StartUtc.ToLocalTime(),
                LastTickUtc = session.LastSeenUtc,
                SessionSeconds = session.SessionSeconds,
                ProcessId = session.ProcessId,
                ProcessStartUtcTicks = session.ProcessStartUtcTicks,
            };

            _gameRuns[game] = state;
            AttachProcess(game, state, process);

            if (_gameRuns.ContainsKey(game))
            {
                game.IsRunning = true;
                game.Status = "Running...";
                game.LastPlayed = DateTime.Now;
                game.NotifyLibraryChanged();
                UpdatePerformanceMode();
                EnsureTickTimer();
                App.Log("session resumed for " + game.Name + " (" + session.SessionSeconds + "s before)");
            }

            return true;
        }
        catch (Exception ex)
        {
            App.Log(ex, "session resume failed for " + game.Name);
            return false;
        }
    }

    private static void FinishSavedSession(RunningRecovery recovery)
    {
        var game = recovery.Game!;
        var session = recovery.Session;

        game.IsRunning = false;
        if (game.Status.StartsWith("Running", StringComparison.OrdinalIgnoreCase)) game.Status = "Stopped.";

        if (session.SessionSeconds > 0)
        {
            game.Sessions.Add(new PlaySession
            {
                Start = session.StartUtc.ToLocalTime(),
                End = session.LastSeenUtc.ToLocalTime(),
                Seconds = session.SessionSeconds,
            });
            if (game.Sessions.Count > 100) game.Sessions.RemoveRange(0, game.Sessions.Count - 100);
        }

        game.PlayCount++;
        game.NotifyLibraryChanged();
    }

    /// <summary>Watches a game process. The session ends when the process closes, in any way.</summary>
    private void AttachProcess(GameEntry game, RunState state, Process process)
    {
        state.Process = process;
        state.ExternalUri = false;
        state.ProcessId = process.Id;
        state.ProcessStartUtcTicks = RunningSessionService.StartTicks(process);

        process.EnableRaisingEvents = true;
        process.Exited += (_, _) =>
        {
            if (Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke(new Action(() => OnGameExited(game, state)));
        };

        if (process.HasExited) OnGameExited(game, state);
    }

    /// <summary>
    /// A store link starts the game through another program, so there is no process at
    /// first. Look for the game process in the game folder for a short time, then watch
    /// it. When none is found, the session runs until the user presses Stop.
    /// </summary>
    private async Task WatchUriGameAsync(GameEntry game, RunState state)
    {
        if (string.IsNullOrWhiteSpace(game.Folder)) return;
        var launchedUtc = state.StartLocal.ToUniversalTime().AddSeconds(-2);

        for (var attempt = 0; attempt < 20; attempt++)
        {
            await Task.Delay(1500);
            if (Dispatcher.HasShutdownStarted) return;
            if (!_gameRuns.TryGetValue(game, out var current) || !ReferenceEquals(current, state)) return;

            var process = RunningSessionService.FindProcessInFolder(game.Folder, launchedUtc, Environment.ProcessId);
            if (process is null) continue;

            AttachProcess(game, state, process);
            if (_gameRuns.ContainsKey(game))
            {
                game.IsRunning = true;
                game.Status = "Running...";
                game.NotifyLibraryChanged();
                RefreshUi();
                SaveRunningSessions();
                App.Log("store link game process found: " + game.Name);
            }

            return;
        }
    }

    private static long CreditSeconds(RunState state)
    {
        var delta = (DateTime.UtcNow - state.LastTickUtc).TotalSeconds;
        if (delta < 1) return 0;

        var whole = (long)Math.Floor(delta);
        state.LastTickUtc = state.LastTickUtc.AddSeconds(whole);
        state.SessionSeconds += whole;
        return whole;
    }

    private void Tick_Timer(object? sender, EventArgs e)
    {
        if (!AnyRunActive)
        {
            _tickTimer?.Stop();
            return;
        }

        var showUi = IsVisible && WindowState != WindowState.Minimized && IsActive;
        var dirty = false;

        foreach (var pair in _gameRuns.ToList())
        {
            var added = CreditSeconds(pair.Value);
            if (added > 0)
            {
                pair.Key.PlaytimeSeconds += added;
                dirty = true;
            }
        }

        foreach (var pair in _portRuns.ToList())
        {
            var added = CreditSeconds(pair.Value);
            if (added > 0)
            {
                pair.Key.PlaytimeSeconds += added;
                dirty = true;
            }

            if (showUi)
                pair.Key.Status = "Running... " + DisplayText.Running(DateTime.Now - pair.Value.StartLocal);
        }

        // While hidden, minimized or behind the game, skip all drawing work.
        if (showUi && _game is not null && _gameRuns.ContainsKey(_game))
            OnPropertyChanged(nameof(HeroRunningInfo));

        if (_tickTimer is not null)
        {
            var target = PerformanceService.TickInterval(showUi, true);
            if (_tickTimer.Interval != target) _tickTimer.Interval = target;
        }

        if (dirty && DateTime.UtcNow - _lastQuietSave > TimeSpan.FromSeconds(25))
        {
            _lastQuietSave = DateTime.UtcNow;
            try
            {
                Store.SaveGamesQuiet(Games);
                SaveRunningSessions();
            }
            catch (Exception ex)
            {
                App.Log(ex, "autosave failed");
            }
        }

        UpdateTrayStatus();
    }

    /// <summary>Shows how many games and ports run, in the tooltip of the tray icon.</summary>
    private void UpdateTrayStatus()
    {
        if (_tray is null) return;

        var text = "Doudi Launcher";
        if (_gameRuns.Count > 0 || _portRuns.Count > 0)
        {
            var parts = new List<string>();
            if (_gameRuns.Count > 0) parts.Add(_gameRuns.Count == 1 ? "1 game" : _gameRuns.Count + " games");
            if (_portRuns.Count > 0) parts.Add(_portRuns.Count == 1 ? "1 port" : _portRuns.Count + " ports");
            text += " - " + string.Join(", ", parts) + " running";
        }

        if (text == _trayStatus) return;
        _trayStatus = text;
        _tray.SetStatus(text);
    }

    private void ShowSnackbar(string text)
    {
        if (Snackbar is null) return;

        SnackbarText.Text = text;
        Snackbar.Visibility = Visibility.Visible;

        if (_snackTimer is null)
        {
            _snackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
            _snackTimer.Tick += (_, _) =>
            {
                _snackTimer?.Stop();
                Snackbar.Visibility = Visibility.Collapsed;
            };
        }

        _snackTimer.Stop();
        _snackTimer.Start();
    }

    // ---------------------------------------------------------------- hero bindings

    private void SetSelectedGame(GameEntry? game)
    {
        if (_game is not null) _game.IsSelected = false;

        _game = game;
        if (_game is not null) _game.IsSelected = true;

        if (_port is not null)
        {
            _port.IsSelected = false;
            _port = null;
        }

        Ports.Clear();
        if (_game is not null)
            foreach (var port in _game.Ports) Ports.Add(port);
    }

    private void SelectGame(GameEntry? game, bool refresh = true)
    {
        var changed = !ReferenceEquals(game, _game);
        if (_bulkSelected.Count > 0) _bulkSelected.Clear();
        SetSelectedGame(game);
        if (!refresh) return;

        NotifyHero();
        RefreshUi();

        // A new game in Details view starts at its banner. Grid and List keep their scroll position.
        if (changed && _viewMode == "Details" && IsLoaded) ContentScroll.ScrollToTop();
    }

    private void SelectPort(PortEntry? port)
    {
        if (_port is not null) _port.IsSelected = false;
        _port = port;
        if (_port is not null) _port.IsSelected = true;
        NotifyHero();
    }

    private void NotifyHero()
    {
        OnPropertyChanged(nameof(HasGames));
        OnPropertyChanged(nameof(HasVisibleGames));
        OnPropertyChanged(nameof(HeroImage));
        OnPropertyChanged(nameof(HeroLabel));
        OnPropertyChanged(nameof(HeroTitle));
        OnPropertyChanged(nameof(HeroStatus));
        OnPropertyChanged(nameof(HeroDescription));
        OnPropertyChanged(nameof(HeroRunningInfo));
        OnPropertyChanged(nameof(CanPlay));
        OnPropertyChanged(nameof(IsGameRunning));
        OnPropertyChanged(nameof(ShowPlayButton));
        OnPropertyChanged(nameof(PlayLabel));
        OnPropertyChanged(nameof(PlayToolTip));
        UpdatePlayButton();
        UpdateProfilePanel();

        if (HeroFavoriteButton is not null)
        {
            HeroFavoriteButton.Visibility = _port is null && _game is not null ? Visibility.Visible : Visibility.Collapsed;
            UpdateFavoriteVisual();
        }
    }

    /// <summary>The favorite star fills like a small glass when it turns on, and drains when it turns off.</summary>
    private void UpdateFavoriteVisual()
    {
        if (FavoriteGlyph is null || FavoriteLiquid is null) return;

        var favorite = _game?.Favorite == true;
        FavoriteGlyph.Text = favorite ? "★" : "☆";

        var key = _game?.Id ?? "";
        if (_favoriteKey != key)
        {
            _favoriteKey = key;
            _favoriteShown = favorite;
            FavoriteLiquid.BeginAnimation(FrameworkElement.HeightProperty, null);
            FavoriteLiquid.Height = favorite ? 30 : 0;
            return;
        }

        if (_favoriteShown == favorite) return;
        _favoriteShown = favorite;
        AnimateFavoriteLiquid(favorite ? 30 : 0);
    }

    private void AnimateFavoriteLiquid(double target)
    {
        var from = FavoriteLiquid.ActualHeight > 0 ? FavoriteLiquid.ActualHeight : FavoriteLiquid.Height;
        if (double.IsNaN(from) || from < 0) from = 0;

        FavoriteLiquid.BeginAnimation(FrameworkElement.HeightProperty, null);
        FavoriteLiquid.Height = target;

        var animation = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(target > 0 ? 420 : 220),
            FillBehavior = FillBehavior.Stop,
        };
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));

        if (target > 0)
        {
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(34, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150)))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(25, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut } });
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(28, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(330)))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut } });
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(30, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420)))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        }
        else
        {
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220)))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        FavoriteLiquid.BeginAnimation(FrameworkElement.HeightProperty, animation);
    }

    /// <summary>Red Stop button while the selected game runs, blue Play button when it is closed.</summary>
    private void UpdatePlayButton()
    {
        if (PlayButton is null) return;

        PlayButton.Style = (Style)FindResource(IsGameRunning ? "StopButton" : "HeroButton");
    }

    // ---------------------------------------------------------------- main refresh

    private void RefreshUi()
    {
        if (_game is null && _visibleGames.Count > 0) SetSelectedGame(_visibleGames[0]);

        // Keep the scroll position when the same list is redrawn for a small change (favorite, edit, play state).
        var listOffset = SidebarScroll?.VerticalOffset ?? 0;
        var contentOffset = ContentScroll?.VerticalOffset ?? 0;
        var listSignature = string.Join("\u001f", _visibleGames.Select(g => g.Id));
        var contentSignature = (_game?.Id ?? "") + "|" + _viewMode + "|" + listSignature + "|" + (_port?.Id ?? "");
        var keepList = listSignature == _lastListSignature && listOffset > 0;
        var keepContent = contentSignature == _lastContentSignature && contentOffset > 0;
        _lastListSignature = listSignature;
        _lastContentSignature = contentSignature;

        _bulkSelected.RemoveWhere(g => !Games.Contains(g));
        BuildGameList();
        BuildCollections();
        BuildGrid();
        BuildList();
        BuildBoard();
        UpdateViewVisibility();
        BuildDetails();
        UpdateSelectionBar();
        BuildContinue();
        BuildCards();
        UpdateTrayQuickMenu();
        UpdatePortsSection();
        UpdateSummary();
        UpdateViewButtons();
        NotifyHero();

        if (keepList || keepContent)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (keepList && SidebarScroll is not null) SidebarScroll.ScrollToVerticalOffset(listOffset);
                if (keepContent && ContentScroll is not null) ContentScroll.ScrollToVerticalOffset(contentOffset);
            }));
        }
    }

    private void UpdateViewVisibility()
    {
        var mode = _viewMode;
        var hasSelection = _game is not null;

        Hero.Visibility = mode == "Details" && hasSelection ? Visibility.Visible : Visibility.Collapsed;
        DetailsPanel.Visibility = mode == "Details" && hasSelection ? Visibility.Visible : Visibility.Collapsed;
        GridHost.Visibility = mode == "Grid" && _visibleGames.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ListHost.Visibility = mode == "List" && _visibleGames.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BoardHost.Visibility = mode == "Board" && _visibleGames.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        PortsSection.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;

        NoGamesPanel.Visibility = Games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoResultsPanel.Visibility = Games.Count > 0 && _visibleGames.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateViewButtons()
    {
        var tabs = new (Button? Button, string Mode, double Left, double Width)[]
        {
            (DetailsViewButton, "Details", 0, 72),
            (GridViewButton, "Grid", 76, 54),
            (ListViewButton, "List", 134, 52),
            (BoardViewButton, "Board", 190, 58),
        };

        var activeMode = "Details";
        var activeLeft = 0.0;
        var activeWidth = 72.0;

        foreach (var tab in tabs)
        {
            var active = _viewMode.Equals(tab.Mode, StringComparison.OrdinalIgnoreCase);
            if (active)
            {
                activeMode = tab.Mode;
                activeLeft = tab.Left;
                activeWidth = tab.Width;
            }

            if (tab.Button is not null)
            {
                tab.Button.Foreground = (Brush)FindResource(active ? "Text.OnAccent" : "Text.Secondary");
                System.Windows.Automation.AutomationProperties.SetItemStatus(tab.Button, active ? "Selected" : "");
            }
        }

        MoveViewPill(activeMode, activeLeft, activeWidth);
    }

    /// <summary>Slides the blue pill between the view tabs: the front edge moves first, the back edge catches up.</summary>
    private void MoveViewPill(string mode, double left, double width)
    {
        if (ViewPill is null) return;

        var transform = ViewPill.RenderTransform as TranslateTransform;
        if (transform is null)
        {
            transform = new TranslateTransform();
            ViewPill.RenderTransform = transform;
        }

        if (_pillMode.Length == 0)
        {
            ViewPill.BeginAnimation(FrameworkElement.WidthProperty, null);
            transform.BeginAnimation(TranslateTransform.XProperty, null);
            ViewPill.Width = width;
            transform.X = left;
            _pillMode = mode;
            return;
        }

        if (_pillMode.Equals(mode, StringComparison.OrdinalIgnoreCase)) return;
        _pillMode = mode;

        var oldLeft = transform.X;
        var oldWidth = ViewPill.Width;
        ViewPill.BeginAnimation(FrameworkElement.WidthProperty, null);
        transform.BeginAnimation(TranslateTransform.XProperty, null);

        ViewPill.Width = width;
        transform.X = left;

        var duration = TimeSpan.FromMilliseconds(280);
        var lead = TimeSpan.FromMilliseconds(120);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var widthAnimation = new DoubleAnimationUsingKeyFrames { Duration = new Duration(duration), FillBehavior = FillBehavior.Stop };
        var xAnimation = new DoubleAnimationUsingKeyFrames { Duration = new Duration(duration), FillBehavior = FillBehavior.Stop };

        widthAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(oldWidth, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        xAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(oldLeft, KeyTime.FromTimeSpan(TimeSpan.Zero)));

        if (left >= oldLeft)
        {
            var expanded = Math.Max(oldWidth, left + width - oldLeft);
            widthAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(expanded, KeyTime.FromTimeSpan(lead)) { EasingFunction = ease });
            widthAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(width, KeyTime.FromTimeSpan(duration)) { EasingFunction = ease });
            xAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(oldLeft, KeyTime.FromTimeSpan(lead)));
            xAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(left, KeyTime.FromTimeSpan(duration)) { EasingFunction = ease });
        }
        else
        {
            xAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(left, KeyTime.FromTimeSpan(lead)) { EasingFunction = ease });
            xAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(left, KeyTime.FromTimeSpan(duration)));
            widthAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(oldWidth, KeyTime.FromTimeSpan(lead)));
            widthAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(width, KeyTime.FromTimeSpan(duration)) { EasingFunction = ease });
        }

        ViewPill.BeginAnimation(FrameworkElement.WidthProperty, widthAnimation);
        transform.BeginAnimation(TranslateTransform.XProperty, xAnimation);
    }

    private void UpdateSummary()
    {
        var filtered = !_filter.IsDefault;
        var baseGames = _settings.ShowHidden ? Games.ToList() : Games.Where(g => !g.Hidden).ToList();
        GameCountText.Text = filtered ? _visibleGames.Count + " / " + Games.Count : baseGames.Count.ToString();

        if (baseGames.Count == 0)
        {
            FilterSummaryText.Text = Games.Count == 0
                ? "The library is empty. Add a game folder or import installed store games."
                : "No visible games. Turn on Show hidden in Settings or pick the Hidden filter.";
            return;
        }

        if (!filtered)
        {
            var favorites = baseGames.Count(g => g.Favorite);
            var seconds = baseGames.Sum(g => g.PlaytimeSeconds) + baseGames.SelectMany(g => g.Ports).Sum(p => p.PlaytimeSeconds);
            FilterSummaryText.Text = baseGames.Count + (baseGames.Count == 1 ? " game" : " games") +
                                     "  ·  " + favorites + (favorites == 1 ? " favorite" : " favorites") +
                                     "  ·  " + (seconds > 0 ? "Played " + DisplayText.Playtime(seconds) : "No play time yet");
            return;
        }

        var parts = new List<string> { "Showing " + _visibleGames.Count + " of " + Games.Count + " games" };
        if (_filter.FilterKey != "All") parts.Add(_filter.FilterKey);
        if (_filter.Search.Length > 0) parts.Add("search \"" + _filter.Search + "\"");
        if (_filter.Genre.Length > 0) parts.Add(_filter.Genre);
        if (_filter.Platform.Length > 0) parts.Add(_filter.Platform);
        if (_filter.Source.Length > 0) parts.Add(_filter.Source);
        if (_filter.Completion.Length > 0) parts.Add(_filter.Completion);
        if (_filter.Tag.Length > 0) parts.Add("tag " + _filter.Tag);
        if (_filter.Category.Length > 0) parts.Add(_filter.Category);
        if (_filter.Collection.Length > 0) parts.Add("collection " + _filter.Collection);
        FilterSummaryText.Text = string.Join("  ·  ", parts);
    }

    // ---------------------------------------------------------------- sidebar

    /// <summary>One row per visible game, with a small bar on the selected one.</summary>
    private void BuildGameList()
    {
        GameList.Children.Clear();

        var rowStyle = (Style)FindResource("GameRow");
        var accent = (Brush)FindResource("Accent.Hero");
        var textBrush = (Brush)FindResource("Text.Primary");

        foreach (var game in _visibleGames)
        {
            var bar = new Rectangle
            {
                Width = 3,
                Height = 14,
                RadiusX = 1.5,
                RadiusY = 1.5,
                Fill = accent,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = ReferenceEquals(game, _game) ? Visibility.Visible : Visibility.Hidden,
            };

            var prefix = (game.IsRunning ? "▶  " : "") + (game.Favorite ? "★  " : "") + game.Name;

            var name = new TextBlock
            {
                Text = prefix,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = textBrush,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };

            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(bar);
            panel.Children.Add(name);

            var selectedRow = ReferenceEquals(game, _game);
            var row = new Border
            {
                Style = rowStyle,
                Child = panel,
                Tag = game,
                Margin = new Thickness(0, 0, 0, 6),
                ContextMenu = BuildGameMenu(game),
                Opacity = game.Hidden ? 0.65 : 1.0,
                ToolTip = game.Name + "  ·  " + game.SourceDisplay,
            };

            // Only the selected row gets a local background, so the row style hover still works on the others.
            if (selectedRow) row.Background = (Brush)FindResource("Surface.CardHover");
            row.MouseLeftButtonUp += (_, _) => HandleGameSelection(game);
            System.Windows.Automation.AutomationProperties.SetName(row, prefix);
            System.Windows.Automation.AutomationProperties.SetItemStatus(row, selectedRow ? "Selected" : "");
            GameList.Children.Add(row);
        }
    }

    private ContextMenu BuildGameMenu(GameEntry game)
    {
        var menu = new ContextMenu();
        menu.Opened += (_, _) => Motion.OpenMenuFromPointer(menu);

        var emulator = EmulatorCatalog.Find(_emulators, game.EmulatorId);
        var playLabel = gameRunsContains(game) ? "Stop" : emulator is not null ? "Play with " + emulator.Name : "Play";
        menu.Items.Add(Menu(playLabel, async () => await TogglePlayAsync(game)));

        var admin = Menu("Run as administrator", async () => await RunAsAdminAsync(game));
        admin.IsEnabled = !gameRunsContains(game);
        menu.Items.Add(admin);

        if (game.LaunchProfiles.Count > 0)
        {
            var profilesMenu = new MenuItem { Header = "Play with profile" };
            var activeId = game.ActiveProfileId;
            profilesMenu.Items.Add(Menu((activeId.Length == 0 ? "✓  " : "    ") + "Default (game arguments)", () => _ = PlayWithProfileAsync(game, "")));
            foreach (var profile in game.LaunchProfiles.Where(p => !string.IsNullOrWhiteSpace(p.Name)))
            {
                var profileId = profile.Id;
                var mark = profileId.Equals(activeId, StringComparison.OrdinalIgnoreCase) ? "✓  " : "    ";
                var item = Menu(mark + profile.Name, () => _ = PlayWithProfileAsync(game, profileId));
                item.ToolTip = profile.Summary;
                profilesMenu.Items.Add(item);
            }
            profilesMenu.IsEnabled = !gameRunsContains(game);
            menu.Items.Add(profilesMenu);
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(Menu("Edit details...", () => OpenEditGame(game)));
        menu.Items.Add(Menu("Download metadata...", () => OpenMetadata(game)));
        menu.Items.Add(Menu("Journal...", () => OpenJournal(game)));
        menu.Items.Add(Menu("Choose exe...", () => PickExe(game)));
        menu.Items.Add(Menu("Choose artwork...", () => ChooseArtwork(game)));

        var saveFolder = SaveGameService.Resolve(game);
        menu.Items.Add(Menu("Back up saves now", () => BackUpSavesNow(game)));
        var backups = SaveGameService.ListBackups(game.Id);
        if (backups.Count > 0)
        {
            var restoreMenu = new MenuItem { Header = "Restore saves" };
            foreach (var backup in backups.Take(8))
            {
                var info = backup;
                restoreMenu.Items.Add(Menu(info.When.ToString("d MMM yyyy HH:mm") + "  ·  " + DisplayText.Size(info.Bytes),
                    () => RestoreSaves(game, info)));
            }
            menu.Items.Add(restoreMenu);
        }
        menu.Items.Add(Menu("Choose save folder...", () => ChooseSaveFolder(game)));
        if (saveFolder.Length > 0)
            menu.Items.Add(Menu("Open save folder", () => SystemTools.OpenFolder(saveFolder)));

        menu.Items.Add(Menu("Capture screenshot (F12)", () => CaptureScreenshot(game)));
        var shotCount = ScreenshotService.List(game.Id).Count;
        if (shotCount > 0)
            menu.Items.Add(Menu("Open screenshots folder (" + shotCount + ")", () => SystemTools.OpenFolder(ScreenshotService.DirFor(game.Id))));

        var statusMenu = new MenuItem { Header = "Set status" };
        foreach (var status in GameFiltering.CompletionStatuses)
        {
            var value = status;
            var mark = game.CompletionStatus.Equals(value, StringComparison.OrdinalIgnoreCase) ? "✓  " : "    ";
            statusMenu.Items.Add(Menu(mark + value, () => SetCompletionStatus(game, value)));
        }
        menu.Items.Add(statusMenu);

        var boardMenu = new MenuItem { Header = "Board column" };
        foreach (var column in BacklogBoardService.Columns)
        {
            var wanted = column;
            var mark = BacklogBoardService.ColumnFor(game).Equals(wanted, StringComparison.OrdinalIgnoreCase) ? "✓  " : "    ";
            boardMenu.Items.Add(Menu(mark + wanted, () => SetBoardColumn(game, wanted)));
        }
        menu.Items.Add(boardMenu);
        menu.Items.Add(Menu(_bulkSelected.Contains(game) ? "Remove from bulk selection" : "Select for bulk edit", () => ToggleBulkSelection(game)));
        menu.Items.Add(Menu("Calculate folder size", () => _ = CalculateFolderSizeAsync(game)));

        if (game.Actions.Count > 0)
        {
            menu.Items.Add(new Separator());
            foreach (var action in game.Actions)
            {
                var item = Menu(string.IsNullOrWhiteSpace(action.Name) ? "Action" : action.Name, () => RunGameAction(action, game));
                item.ToolTip = action.Summary;
                menu.Items.Add(item);
            }
        }

        if (!string.IsNullOrWhiteSpace(game.InstallerPath) && File.Exists(game.InstallerPath))
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(Menu("Install", () => RunInstaller(game, uninstall: false)));
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(Menu(game.Favorite ? "Remove from favorites" : "Add to favorites", () => ToggleFavorite(game)));
        menu.Items.Add(Menu(game.Hidden ? "Unhide game" : "Hide game", () => ToggleHidden(game)));
        menu.Items.Add(Menu("Open folder", () => SystemTools.OpenFolder(game.Folder)));

        if (game.HasExe)
        {
            var exeDir = Path.GetDirectoryName(game.Exe) ?? "";
            if (exeDir.Length > 0 && !exeDir.Equals(game.Folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                menu.Items.Add(Menu("Open exe folder", () => SystemTools.OpenFolder(exeDir)));
        }

        menu.Items.Add(Menu("Create desktop shortcut", () => CreateDesktopShortcut(game)));

        var copyMenu = new MenuItem { Header = "Copy" };
        copyMenu.Items.Add(Menu("Folder path", () => CopyText(game.Folder, "Folder path")));
        if (game.HasExe) copyMenu.Items.Add(Menu("Exe path", () => CopyText(game.Exe, "Exe path")));
        menu.Items.Add(copyMenu);

        // Destructive actions sit alone at the bottom and use the danger colour.
        if (!string.IsNullOrWhiteSpace(game.UninstallerPath) && File.Exists(game.UninstallerPath))
        {
            menu.Items.Add(new Separator());
            var uninstall = DangerMenu("Uninstall", () => RunInstaller(game, uninstall: true));
            if (gameRunsContains(game))
            {
                uninstall.IsEnabled = false;
                uninstall.ToolTip = "Close the game first.";
                uninstall.SetValue(ToolTipService.ShowOnDisabledProperty, true);
            }
            menu.Items.Add(uninstall);
        }

        menu.Items.Add(new Separator());
        var remove = DangerMenu("Remove game", () => RemoveGame(game));
        if (gameRunsContains(game))
        {
            remove.IsEnabled = false;
            remove.ToolTip = "Close the game first, then remove it.";
            remove.SetValue(ToolTipService.ShowOnDisabledProperty, true);
        }
        menu.Items.Add(remove);

        return menu;
    }

    private bool gameRunsContains(GameEntry game) => _gameRuns.ContainsKey(game);

    private static MenuItem Menu(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    private static MenuItem DangerMenu(string header, Action action)
    {
        var item = Menu(header, action);
        item.SetResourceReference(Control.ForegroundProperty, "Status.Danger");
        return item;
    }

    private void SetCompletionStatus(GameEntry game, string status)
    {
        game.CompletionStatus = status;
        game.Modified = DateTime.Now;
        game.NotifyLibraryChanged();
        Store.SaveGames(Games);
        ApplyFilters();
        NotifyHero();
        ShowSnackbar(game.Name + " is now " + status + ".");
    }

    private void CopyText(string text, string label)
    {
        try
        {
            Clipboard.SetText(text ?? "");
            ShowSnackbar(label + " copied.");
        }
        catch (Exception ex)
        {
            ShowSnackbar("Could not copy the " + label.ToLowerInvariant() + ". " + ex.Message);
        }
    }

    private void CreateDesktopShortcut(GameEntry game)
    {
        if (!File.Exists(game.Exe))
        {
            ShowSnackbar("Pick the game exe first to make a desktop shortcut.");
            return;
        }

        try
        {
            var target = ShortcutService.DesktopShortcutPath(game);
            if (File.Exists(target))
            {
                var answer = MessageBox.Show(this,
                    "A shortcut named \"" + Path.GetFileName(target) + "\" already exists on the desktop. Replace it?",
                    "Create desktop shortcut", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
            }

            ShortcutService.CreateDesktopShortcut(game);
            ShowSnackbar("Desktop shortcut created: " + Path.GetFileName(target));
        }
        catch (Exception ex)
        {
            ShowSnackbar("Could not create the shortcut. " + ex.Message);
        }
    }

    private async Task CalculateFolderSizeAsync(GameEntry game)
    {
        if (!Directory.Exists(game.Folder))
        {
            ShowSnackbar("The game folder does not exist.");
            return;
        }

        ShowSnackbar("Calculating folder size for " + game.Name + "...");
        try
        {
            var size = await FolderSizeService.MeasureAsync(game.Folder);
            if (!size.HasValue) return;
            game.InstallSizeBytes = size.Value;
            Store.SaveGames(Games);
            NotifyHero();
            RefreshUi();
            ShowSnackbar(game.Name + " uses " + DisplayText.Size(size.Value) + " on disk.");
        }
        catch (Exception ex)
        {
            App.Log(ex, "folder size: " + game.Name);
            ShowSnackbar("Could not measure the game folder.");
        }
    }

    private void RunGameAction(GameActionEntry action, GameEntry game)
    {
        var ok = ScriptRunner.RunAction(action, game);
        ShowSnackbar(ok ? "Action started: " + action.Name : "The action could not start: " + action.Name);
    }

    private void RunInstaller(GameEntry game, bool uninstall)
    {
        try
        {
            GameLauncher.RunInstaller(game, uninstall);
        }
        catch (Exception ex)
        {
            if (!GameLauncher.IsUacCanceled(ex))
                MessageBox.Show(this, ex.Message, game.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ---------------------------------------------------------------- grid and list views

    private void BuildGrid()
    {
        GridHost.Children.Clear();
        if (_viewMode != "Grid" || _visibleGames.Count == 0) return;

        foreach (var group in GroupGames())
        {
            if (!string.IsNullOrWhiteSpace(group.Key))
            {
                var header = new DockPanel { Margin = new Thickness(0, 10, 0, 10) };
                var title = new TextBlock
                {
                    Text = group.Key,
                    FontFamily = (FontFamily)FindResource("Font.Display"),
                    FontSize = 17,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("Text.Primary"),
                };
                var count = new TextBlock
                {
                    Text = group.Value.Count.ToString(),
                    FontSize = 12,
                    Foreground = (Brush)FindResource("Text.Muted"),
                    Margin = new Thickness(8, 3, 0, 0),
                    VerticalAlignment = VerticalAlignment.Bottom,
                };
                header.Children.Add(title);
                header.Children.Add(count);
                GridHost.Children.Add(header);
            }

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            foreach (var game in group.Value) wrap.Children.Add(BuildGridCard(game));
            GridHost.Children.Add(wrap);
        }
    }

    private IEnumerable<KeyValuePair<string, List<GameEntry>>> GroupGames()
    {
        if (string.IsNullOrWhiteSpace(_settings.GroupBy) || _settings.GroupBy == "None")
            return new[] { new KeyValuePair<string, List<GameEntry>>("", _visibleGames) };

        return _visibleGames
            .GroupBy(g => GameFiltering.GroupKey(g, _settings.GroupBy))
            .OrderBy(g => g.Key.Equals("Favorites", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new KeyValuePair<string, List<GameEntry>>(g.Key, g.ToList()))
            .ToList();
    }

    private Border BuildGridCard(GameEntry game)
    {
        var bulkPicked = _bulkSelected.Contains(game);
        var selected = ReferenceEquals(game, _game) || bulkPicked;
        var cardBrush = (Brush)FindResource("Surface.Card");
        var hoverBrush = (Brush)FindResource("Surface.CardHover");
        var borderBrush = (Brush)FindResource("Border.Card");
        var selectedBrush = (Brush)FindResource("Accent.Hero");
        var muted = (Brush)FindResource("Text.Muted");
        var secondary = (Brush)FindResource("Text.Secondary");

        var image = new Image
        {
            Source = GameArt.Cover(game),
            Stretch = Stretch.UniformToFill,
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        var coverGrid = new Grid();
        coverGrid.Children.Add(image);

        var cover = new Border
        {
            Width = 164,
            Height = 236,
            Margin = new Thickness(5, 5, 5, 0),
            CornerRadius = new CornerRadius(10),
            Background = (Brush)FindResource("Surface.Elevated"),
            ClipToBounds = true,
            Child = coverGrid,
        };
        cover.Clip = new RectangleGeometry(new Rect(0, 0, 164, 236), 10, 10);

        var name = new TextBlock
        {
            Text = game.Name,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Primary"),
            Margin = new Thickness(10, 8, 10, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var metaText = !string.IsNullOrWhiteSpace(game.PrimaryMeta) ? game.PrimaryMeta : game.SourceDisplay;
        var meta = new TextBlock
        {
            Text = metaText,
            FontSize = 11,
            Foreground = muted,
            Margin = new Thickness(10, 3, 10, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var bottomLeft = new TextBlock
        {
            Text = game.PlaytimeSeconds > 0 ? DisplayText.Playtime(game.PlaytimeSeconds) : "Not played",
            FontSize = 11,
            Foreground = muted,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var bottomRight = new TextBlock
        {
            Text = game.CompletionStatus,
            FontSize = 10,
            Foreground = secondary,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 92,
        };

        var bottom = new Grid { Margin = new Thickness(10, 5, 10, 9) };
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(bottomLeft, 0);
        Grid.SetColumn(bottomRight, 1);
        bottom.Children.Add(bottomLeft);
        bottom.Children.Add(bottomRight);

        var stack = new StackPanel();
        stack.Children.Add(cover);

        // The running badge and the favorite star sit under the cover, not on the artwork.
        if (game.IsRunning || game.Favorite)
        {
            var badgeRow = new Grid { Margin = new Thickness(10, 8, 10, 0) };
            badgeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            badgeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (game.IsRunning)
            {
                var badge = new Border
                {
                    Background = (Brush)FindResource("Accent.Stop"),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 3, 7, 3),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = "RUNNING",
                        FontSize = 9,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = (Brush)FindResource("Text.OnAccent"),
                    },
                };
                Grid.SetColumn(badge, 0);
                badgeRow.Children.Add(badge);
            }

            if (game.Favorite)
            {
                var star = new TextBlock
                {
                    Text = "★",
                    FontFamily = new FontFamily("Segoe UI Symbol"),
                    FontSize = 16,
                    Foreground = (Brush)FindResource("Status.Warning"),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = "Favorite",
                };
                Grid.SetColumn(star, 1);
                badgeRow.Children.Add(star);
            }

            stack.Children.Add(badgeRow);
        }

        stack.Children.Add(name);
        stack.Children.Add(meta);
        stack.Children.Add(bottom);

        var card = new Border
        {
            Width = 178,
            Margin = new Thickness(0, 0, 14, 16),
            Background = cardBrush,
            BorderBrush = selected ? selectedBrush : borderBrush,
            BorderThickness = new Thickness(selected ? 2 : 1),
            CornerRadius = new CornerRadius(12),
            Cursor = Cursors.Hand,
            Tag = game,
            ContextMenu = BuildGameMenu(game),
            Child = stack,
            ToolTip = game.Name + "  ·  " + game.RunningInfo,
        };

        card.MouseEnter += (_, _) =>
        {
            if (!ReferenceEquals(game, _game)) card.BorderBrush = (Brush)FindResource("Border.CardHover");
            card.Background = hoverBrush;
        };
        card.MouseLeave += (_, _) =>
        {
            if (!ReferenceEquals(game, _game)) card.BorderBrush = borderBrush;
            card.Background = cardBrush;
        };
        card.MouseLeftButtonUp += (_, _) => HandleGameSelection(game);
        card.MouseLeftButtonDown += async (_, e) =>
        {
            if (e.ClickCount != 2) return;
            SelectGame(game);
            await PlayGameAsync(game);
        };

        return card;
    }

    private void BuildList()
    {
        ListHost.Children.Clear();
        if (_viewMode != "List" || _visibleGames.Count == 0) return;

        foreach (var group in GroupGames())
        {
            if (!string.IsNullOrWhiteSpace(group.Key))
            {
                ListHost.Children.Add(new TextBlock
                {
                    Text = group.Key + "  (" + group.Value.Count + ")",
                    FontFamily = (FontFamily)FindResource("Font.Display"),
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("Text.Primary"),
                    Margin = new Thickness(0, 10, 0, 10),
                });
            }

            foreach (var game in group.Value) ListHost.Children.Add(BuildListRow(game));
        }
    }

    private Border BuildListRow(GameEntry game)
    {
        var bulkPicked = _bulkSelected.Contains(game);
        var selected = ReferenceEquals(game, _game) || bulkPicked;
        var muted = (Brush)FindResource("Text.Muted");
        var secondary = (Brush)FindResource("Text.Secondary");

        var coverBorder = new Border
        {
            Width = 42,
            Height = 56,
            CornerRadius = new CornerRadius(7),
            Background = (Brush)FindResource("Surface.Elevated"),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Image
            {
                Source = GameArt.SmallImage(game),
                Stretch = Stretch.UniformToFill,
            },
        };
        RenderOptions.SetBitmapScalingMode((Image)coverBorder.Child, BitmapScalingMode.HighQuality);
        coverBorder.Clip = new RectangleGeometry(new Rect(0, 0, 42, 56), 7, 7);

        var nameStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 10, 0) };
        nameStack.Children.Add(new TextBlock
        {
            Text = (game.IsRunning ? "▶  " : "") + (game.Favorite ? "★  " : "") + game.Name,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Primary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        nameStack.Children.Add(new TextBlock
        {
            Text = !string.IsNullOrWhiteSpace(game.PrimaryMeta) ? game.PrimaryMeta : game.Folder,
            FontSize = 11,
            Foreground = muted,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0),
        });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(138) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });

        Grid.SetColumn(coverBorder, 0);
        Grid.SetColumn(nameStack, 1);
        grid.Children.Add(coverBorder);
        grid.Children.Add(nameStack);

        AddListCell(grid, 2, game.CompletionStatus, secondary);
        AddListCell(grid, 3, game.PlaytimeSeconds > 0 ? DisplayText.Playtime(game.PlaytimeSeconds) : "—", muted);
        AddListCell(grid, 4, game.LastPlayed is null ? "Never" : DisplayText.When(game.LastPlayed.Value), muted);
        AddListCell(grid, 5, game.SourceDisplay, muted);

        var row = new Border
        {
            Background = (Brush)FindResource(selected ? "Surface.CardHover" : "Surface.Card"),
            BorderBrush = (Brush)FindResource(selected ? "Accent.Hero" : "Border.Card"),
            BorderThickness = new Thickness(selected ? 2 : 1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(10, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 6),
            Cursor = Cursors.Hand,
            Tag = game,
            ContextMenu = BuildGameMenu(game),
            Child = grid,
            ToolTip = game.Name + "  ·  " + game.RunningInfo,
        };

        row.MouseLeftButtonUp += (_, _) => HandleGameSelection(game);
        row.MouseLeftButtonDown += async (_, e) =>
        {
            if (e.ClickCount != 2) return;
            SelectGame(game);
            await PlayGameAsync(game);
        };

        return row;
    }

    private static void AddListCell(Grid grid, int column, string text, Brush brush)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = 12,
            Foreground = brush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            Margin = new Thickness(6, 0, 0, 0),
        };
        Grid.SetColumn(block, column);
        grid.Children.Add(block);
    }

    // ---------------------------------------------------------------- details card

    private void BuildDetails()
    {
        DetailsMetaPanel.Children.Clear();
        DetailsLinksPanel.Children.Clear();
        DetailsNotesText.Text = "";
        DetailsNotesText.Visibility = Visibility.Collapsed;
        DetailsSessionsText.Text = "";
        DetailsSessionsText.Visibility = Visibility.Collapsed;
        DetailsLinksPanel.Visibility = Visibility.Collapsed;

        if (_game is null || _viewMode != "Details") return;

        var g = _game;
        BuildScreenshotGallery(g);
        var any = false;

        any |= AddDetail("Genres", DisplayText.CommaList(g.Genres));
        any |= AddDetail("Developers", DisplayText.CommaList(g.Developers));
        any |= AddDetail("Publishers", DisplayText.CommaList(g.Publishers));
        any |= AddDetail("Platforms", DisplayText.CommaList(g.Platforms));
        any |= AddDetail("Series", DisplayText.CommaList(g.Series));
        any |= AddDetail("Tags", DisplayText.CommaList(g.Tags));
        any |= AddDetail("Categories", DisplayText.CommaList(g.Categories));
        any |= AddDetail("Collections", DisplayText.CommaList(g.Collections));
        any |= AddDetail("Features", DisplayText.CommaList(g.Features));
        any |= AddDetail("Regions", DisplayText.CommaList(g.Regions));
        any |= AddDetail("Age ratings", DisplayText.CommaList(g.AgeRatings));
        any |= AddDetail("Release date", g.ReleaseDate);
        any |= AddDetail("Version", g.Version);
        any |= AddDetail("Source", g.SourceDisplay);
        any |= AddDetail("Completion", g.CompletionStatus);
        if (g.UserScore is not null) any |= AddDetail("Your score", g.UserScore + " / 100");
        if (g.CriticScore is not null) any |= AddDetail("Critic score", g.CriticScore + " / 100");
        if (g.CommunityScore is not null) any |= AddDetail("Community score", g.CommunityScore + " / 100");
        if (g.InstallSizeBytes > 0) any |= AddDetail("Size on disk", DisplayText.Size(g.InstallSizeBytes));
        if (g.Added is not null) any |= AddDetail("Added", DisplayText.When(g.Added.Value));
        if (g.LastPlayed is not null) any |= AddDetail("Last played", DisplayText.When(g.LastPlayed.Value));
        if (g.PlayCount > 0) any |= AddDetail("Launches", g.PlayCount.ToString());
        if (g.HasExe) any |= AddDetail("Exe", g.ExeName);
        if (g.LaunchProfiles.Count > 0)
        {
            var activeProfile = ActiveProfile(g);
            any |= AddDetail("Profile", activeProfile?.Name ?? "Default");
        }
        if (g.CrashCount > 0)
            any |= AddDetail("Crashes", g.CrashCount + (g.LastExitCode is not null ? " (last exit code " + g.LastExitCode + ")" : ""));
        var goalLine = PlayNextService.GoalProgress(g, DateTime.Today);
        if (goalLine.Length > 0) any |= AddDetail("Goal", goalLine);
        var saveDir = SaveGameService.Resolve(g);
        any |= AddDetail("Saves", saveDir.Length > 0 ? saveDir : "Not found. Set it in Edit.");
        if (g.Journal.Count > 0) any |= AddDetail("Journal", g.Journal.Count + (g.Journal.Count == 1 ? " note" : " notes"));
        if (g.AchievementsTotal > 0) any |= AddDetail("Achievements", g.AchievementsUnlocked + " / " + g.AchievementsTotal);
        if (!string.IsNullOrWhiteSpace(g.BacklogColumn)) any |= AddDetail("Board", BacklogBoardService.ColumnFor(g));
        if (ScreenshotService.List(g.Id).Count > 0) any |= AddDetail("Screenshots", ScreenshotService.List(g.Id).Count.ToString());

        if (!string.IsNullOrWhiteSpace(g.Notes))
        {
            DetailsNotesText.Text = "Notes\n" + g.Notes;
            DetailsNotesText.Visibility = Visibility.Visible;
            any = true;
        }

        var recentSessions = g.Sessions
            .Where(s => s.Start > DateTime.MinValue)
            .OrderByDescending(s => s.Start)
            .Take(5)
            .ToList();
        if (recentSessions.Count > 0)
        {
            DetailsSessionsText.Text = "Recent sessions: " + string.Join("  ·  ",
                recentSessions.Select(s => DisplayText.When(s.Start) + " (" + DisplayText.Playtime(Math.Max(0, s.Seconds)) + ")"));
            DetailsSessionsText.Visibility = Visibility.Visible;
            any = true;
        }

        if (g.Links.Count > 0)
        {
            foreach (var link in g.Links.Where(l => !string.IsNullOrWhiteSpace(l.Url)))
            {
                var button = new Button
                {
                    Content = string.IsNullOrWhiteSpace(link.Name) ? link.Url : link.Name,
                    Style = (Style)FindResource("TonalButton"),
                    Height = 30,
                    FontSize = 12,
                    Padding = new Thickness(12, 0, 12, 0),
                    Margin = new Thickness(0, 0, 8, 8),
                    ToolTip = link.Url,
                };
                button.Click += (_, _) => SystemTools.OpenUrl(link.Url);
                DetailsLinksPanel.Children.Add(button);
            }

            if (DetailsLinksPanel.Children.Count > 0)
            {
                DetailsLinksPanel.Visibility = Visibility.Visible;
                any = true;
            }
        }

        if (!any)
        {
            DetailsMetaPanel.Children.Add(new TextBlock
            {
                Text = "No extra details yet. Right-click the game and choose Edit details... or Download metadata... to add genres, notes, scores and links.",
                FontSize = 12,
                Foreground = (Brush)FindResource("Text.Muted"),
                TextWrapping = TextWrapping.Wrap,
            });
        }
    }

    private bool AddDetail(string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;

        var block = new TextBlock { FontSize = 12, Foreground = (Brush)FindResource("Text.Primary") };
        block.Inlines.Add(new Run(label + "  ")
        {
            Foreground = (Brush)FindResource("Text.Muted"),
            FontSize = 11,
        });
        block.Inlines.Add(new Run(value.Trim()));

        DetailsMetaPanel.Children.Add(new Border
        {
            Background = (Brush)FindResource("Surface.Elevated"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 0, 8, 8),
            Child = block,
        });

        return true;
    }

    // ---------------------------------------------------------------- ports cards

    private void UpdatePortsSection()
    {
        PortsCount.Text = Ports.Count == 1 ? "1 port" : Ports.Count + " ports";
        EmptyText.Visibility = Ports.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PortsSection.Visibility = _game is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>One card per port, then the Add port tile, all in the same grid.</summary>
    private void BuildCards()
    {
        CardPanel.Children.Clear();

        if (Resources["PortCardTemplate"] is DataTemplate template)
        {
            foreach (var port in Ports)
            {
                CardPanel.Children.Add(new ContentControl
                {
                    Content = port,
                    ContentTemplate = template,
                    Focusable = false,
                });
            }
        }

        if (_game is not null) CardPanel.Children.Add(BuildAddCard());
    }

    private Border BuildAddCard()
    {
        var title = new TextBlock
        {
            Text = "+  Add port",
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Secondary"),
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        var hint = new TextBlock
        {
            Text = "GitHub link or zip file",
            FontSize = 12,
            Foreground = (Brush)FindResource("Text.Muted"),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var content = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        content.Children.Add(title);
        content.Children.Add(hint);

        var card = new Border
        {
            Style = (Style)FindResource("AddPortCard"),
            Child = content,
        };

        card.MouseLeftButtonUp += AddPort_Click;
        return card;
    }

    private void PortCard_Click(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is PortEntry port) SelectPort(port);
    }

    // ---------------------------------------------------------------- filters, sort and presets

    private void BuildFilterOptions()
    {
        ReadFilterFromControls();
        var current = _filter;

        _loadingFilters = true;

        if (FilterKeyBox is not null)
        {
            FilterKeyBox.ItemsSource = GameFiltering.FilterKeys;
            FilterKeyBox.SelectedItem = GameFiltering.FilterKeys
                .FirstOrDefault(k => k.Equals(current.FilterKey, StringComparison.OrdinalIgnoreCase)) ?? "All";
        }

        FillFilterCombo(GenreFilter, "Any genre", GameFiltering.AllValues(Games, g => g.Genres), current.Genre);
        FillFilterCombo(PlatformFilter, "Any platform", GameFiltering.AllValues(Games, g => g.Platforms), current.Platform);
        FillFilterCombo(SourceFilter, "Any source", Games.Select(g => g.SourceDisplay).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase), current.Source);
        FillFilterCombo(CompletionFilter, "Any status", GameFiltering.CompletionStatuses, current.Completion);
        FillFilterCombo(TagFilter, "Any tag", GameFiltering.AllValues(Games, g => g.Tags), current.Tag);
        FillFilterCombo(CategoryFilter, "Any category", GameFiltering.AllValues(Games, g => g.Categories), current.Category);
        FillFilterCombo(CollectionFilter, "Any collection", GameFiltering.AllValues(Games, g => g.Collections), current.Collection);

        _loadingFilters = false;
    }

    private static void FillFilterCombo(ComboBox combo, string anyLabel, IEnumerable<string> values, string selected)
    {
        var items = new List<string> { anyLabel };
        items.AddRange(values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase));
        combo.ItemsSource = items;
        combo.SelectedItem = items.FirstOrDefault(v => v.Equals(selected, StringComparison.OrdinalIgnoreCase)) ?? anyLabel;
    }

    private void BuildSortAndGroup()
    {
        _loadingFilters = true;

        SortBox.ItemsSource = GameFiltering.SortKeys;
        SortBox.SelectedItem = GameFiltering.SortKeys
            .FirstOrDefault(k => k.Equals(_settings.SortBy, StringComparison.OrdinalIgnoreCase)) ?? "Name";

        GroupFilter.ItemsSource = GameFiltering.GroupKeys;
        GroupFilter.SelectedItem = GameFiltering.GroupKeys
            .FirstOrDefault(k => k.Equals(_settings.GroupBy, StringComparison.OrdinalIgnoreCase)) ?? "None";

        UpdateSortDirState();

        _loadingFilters = false;
    }

    private void ApplySettingsControls()
    {
        var wasLoading = _loadingFilters;
        _loadingFilters = true;

        if (SortBox.Items.Contains(_settings.SortBy)) SortBox.SelectedItem = _settings.SortBy;
        if (GroupFilter.Items.Contains(_settings.GroupBy)) GroupFilter.SelectedItem = _settings.GroupBy;
        UpdateSortDirState();

        _loadingFilters = wasLoading;
    }

    private void ReadFilterFromControls()
    {
        _filter = new LibraryFilter
        {
            Search = SearchBox is null ? "" : SearchBox.Text.Trim(),
            FilterKey = FilterKeyBox?.SelectedItem as string ?? "All",
            Genre = ComboValue(GenreFilter),
            Platform = ComboValue(PlatformFilter),
            Source = ComboValue(SourceFilter),
            Completion = ComboValue(CompletionFilter),
            Tag = ComboValue(TagFilter),
            Category = ComboValue(CategoryFilter),
            Collection = ComboValue(CollectionFilter),
        };
    }

    private static string ComboValue(ComboBox? combo) =>
        combo is null || combo.SelectedIndex <= 0 ? "" : combo.SelectedItem as string ?? "";

    private void ApplyFilters()
    {
        ReadFilterFromControls();
        _visibleGames = GameFiltering.Apply(Games, _settings, _filter);

        if (_game is not null && !_visibleGames.Contains(_game)) SetSelectedGame(_visibleGames.FirstOrDefault());
        if (_game is null && _visibleGames.Count > 0) SetSelectedGame(_visibleGames[0]);

        // A new result list starts at the top instead of keeping an old offset.
        _lastListSignature = "";
        _lastContentSignature = "";
        RefreshUi();
        if (!IsLoaded) return;
        ContentScroll.ScrollToTop();
        SidebarScroll.ScrollToTop();
    }

    private void ClearFilterControls()
    {
        _activePresetName = "";
        _loadingFilters = true;

        SearchBox.Text = "";
        SearchHint.Visibility = Visibility.Visible;
        if (SearchClearButton is not null) SearchClearButton.Visibility = Visibility.Collapsed;

        if (FilterKeyBox is not null && FilterKeyBox.Items.Count > 0) FilterKeyBox.SelectedIndex = 0;
        if (GenreFilter is not null && GenreFilter.Items.Count > 0) GenreFilter.SelectedIndex = 0;
        if (PlatformFilter is not null && PlatformFilter.Items.Count > 0) PlatformFilter.SelectedIndex = 0;
        if (SourceFilter is not null && SourceFilter.Items.Count > 0) SourceFilter.SelectedIndex = 0;
        if (CompletionFilter is not null && CompletionFilter.Items.Count > 0) CompletionFilter.SelectedIndex = 0;
        if (TagFilter is not null && TagFilter.Items.Count > 0) TagFilter.SelectedIndex = 0;
        if (CategoryFilter is not null && CategoryFilter.Items.Count > 0) CategoryFilter.SelectedIndex = 0;
        if (CollectionFilter is not null && CollectionFilter.Items.Count > 0) CollectionFilter.SelectedIndex = 0;

        _loadingFilters = false;
        ReadFilterFromControls();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchHint is not null)
            SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (SearchClearButton is not null)
            SearchClearButton.Visibility = SearchBox.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        if (!IsLoaded || _loadingFilters) return;
        _activePresetName = "";
        ApplyFilters();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        if (SearchBox.Text.Length == 0) return;
        SearchBox.Text = "";
        SearchBox.Focus();
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _loadingFilters) return;
        ApplyFilters();
    }

    private void Sort_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _loadingFilters) return;
        var sort = SortBox.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(sort)) return;
        _settings.SortBy = sort;
        ApplyFilters();
    }

    private void SortDir_Click(object sender, RoutedEventArgs e)
    {
        _settings.SortDescending = !_settings.SortDescending;
        UpdateSortDirState();
        ApplyFilters();
    }

    /// <summary>Shows the current sort direction in the arrow, tooltip and screen reader name.</summary>
    private void UpdateSortDirState()
    {
        if (SortDirButton is null) return;
        SortDirButton.Content = _settings.SortDescending ? "↓" : "↑";
        var current = _settings.SortDescending ? "descending" : "ascending";
        var next = _settings.SortDescending ? "ascending" : "descending";
        SortDirButton.ToolTip = "Sort direction: " + current + ". Click to sort " + next + ".";
        System.Windows.Automation.AutomationProperties.SetName(SortDirButton, "Sort direction: " + current);
    }

    private void Group_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _loadingFilters) return;
        _settings.GroupBy = GroupFilter.SelectedItem as string ?? "None";
        ApplyFilters();
    }

    private void FiltersButton_Click(object sender, RoutedEventArgs e)
    {
        FilterPanel.Visibility = FilterPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        UpdateFiltersButtonState();
    }

    /// <summary>The Filters button shows when the filter panel is open.</summary>
    private void UpdateFiltersButtonState()
    {
        if (FiltersButton is null) return;
        var open = FilterPanel.Visibility == Visibility.Visible;
        FiltersButton.Background = (Brush)FindResource(open ? "Accent.Soft" : "Surface.Elevated");
        FiltersButton.Foreground = (Brush)FindResource(open ? "Accent.Hero" : "Text.Primary");
        System.Windows.Automation.AutomationProperties.SetName(FiltersButton, open ? "Filters, open" : "Filters");
        System.Windows.Automation.AutomationProperties.SetItemStatus(FiltersButton, open ? "Expanded" : "Collapsed");
    }

    private void ClearFilters_Click(object sender, RoutedEventArgs e)
    {
        ClearFilterControls();
        ApplyFilters();
    }

    // ---------------------------------------------------------------- presets

    private void LoadPresetList(string? selectName = null)
    {
        var names = _settings.Presets.Select(p => p.Name).ToList();
        if (PresetBox is null) return;

        PresetBox.ItemsSource = names;
        if (names.Count > 0)
        {
            PresetBox.SelectedItem = selectName is not null
                ? names.FirstOrDefault(n => n.Equals(selectName, StringComparison.OrdinalIgnoreCase)) ?? names[0]
                : names[0];
        }
        UpdatePresetButtons();
    }

    private void PresetBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePresetButtons();

    /// <summary>Load and Delete need a picked preset, and their tooltips say so while disabled.</summary>
    private void UpdatePresetButtons()
    {
        if (LoadPresetButton is null || DeletePresetButton is null || PresetBox is null) return;
        var has = PresetBox.SelectedItem is string name && !string.IsNullOrWhiteSpace(name);
        LoadPresetButton.IsEnabled = has;
        LoadPresetButton.ToolTip = has ? "Show this preset on the library." : "Pick a saved preset first, then Load.";
        DeletePresetButton.IsEnabled = has;
        DeletePresetButton.ToolTip = has ? "Delete the selected preset." : "Pick a saved preset first, then Delete.";
    }

    private void SavePreset_Click(object sender, RoutedEventArgs e)
    {
        ReadFilterFromControls();

        var name = PresetNameBox.Text.Trim();
        if (name.Length == 0) name = "Preset " + (_settings.Presets.Count + 1);

        var preset = new FilterPresetEntry
        {
            Name = name,
            Search = _filter.Search,
            FilterKey = _filter.FilterKey,
            Genre = _filter.Genre,
            Platform = _filter.Platform,
            Source = _filter.Source,
            Completion = _filter.Completion,
            Tag = _filter.Tag,
            Category = _filter.Category,
            Collection = _filter.Collection,
            SortBy = _settings.SortBy,
            SortDescending = _settings.SortDescending,
            GroupBy = _settings.GroupBy,
        };

        var existing = _settings.Presets.FindIndex(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0) _settings.Presets[existing] = preset;
        else _settings.Presets.Add(preset);
        _activePresetName = name;

        Store.SaveSettings(_settings);
        LoadPresetList(name);
        PresetNameBox.Text = "";
        ShowSnackbar("Preset saved: " + name);
    }

    private void LoadPreset_Click(object sender, RoutedEventArgs e)
    {
        var name = PresetBox.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(name)) return;

        var preset = _settings.Presets.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (preset is null) return;

        ApplyPreset(preset);
        ShowSnackbar("Preset loaded: " + preset.Name);
    }

    private void ApplyPreset(FilterPresetEntry preset)
    {
        _loadingFilters = true;

        SearchBox.Text = preset.Search ?? "";
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (SearchClearButton is not null)
            SearchClearButton.Visibility = SearchBox.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        SelectByText(FilterKeyBox, preset.FilterKey, "All");
        SelectByText(GenreFilter, preset.Genre, "Any genre");
        SelectByText(PlatformFilter, preset.Platform, "Any platform");
        SelectByText(SourceFilter, preset.Source, "Any source");
        SelectByText(CompletionFilter, preset.Completion, "Any status");
        SelectByText(TagFilter, preset.Tag, "Any tag");
        SelectByText(CategoryFilter, preset.Category, "Any category");
        SelectByText(CollectionFilter, preset.Collection, "Any collection");

        _settings.SortBy = preset.SortBy;
        _settings.SortDescending = preset.SortDescending;
        UpdateSortDirState();
        _settings.GroupBy = preset.GroupBy;
        ApplySettingsControls();

        _activePresetName = preset.Name;
        _loadingFilters = false;
        ApplyFilters();
    }

    private static void SelectByText(ComboBox combo, string? value, string fallback)
    {
        if (combo is null) return;
        combo.SelectedItem = combo.Items.OfType<string>()
                                 .FirstOrDefault(v => v.Equals(value ?? "", StringComparison.OrdinalIgnoreCase))
                             ?? combo.Items.OfType<string>().FirstOrDefault(v => v.Equals(fallback, StringComparison.OrdinalIgnoreCase))
                             ?? combo.Items.OfType<string>().FirstOrDefault();
    }

    private void DeletePreset_Click(object sender, RoutedEventArgs e)
    {
        var name = PresetBox.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(name)) return;

        var answer = MessageBox.Show(this,
            "Delete the preset \"" + name + "\"?\n\nIts saved search and filters are removed. Your games stay in the library.",
            "Delete preset", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        _settings.Presets.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (_activePresetName.Equals(name, StringComparison.OrdinalIgnoreCase)) _activePresetName = "";
        Store.SaveSettings(_settings);
        LoadPresetList();
        ShowSnackbar("Preset removed: " + name);
    }

    // ---------------------------------------------------------------- view and tools

    private void ViewMode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string mode) SetViewMode(mode);
    }

    private void SetViewMode(string mode, bool remember = true)
    {
        _viewMode = mode;
        if (remember) _settings.ViewMode = mode;
        ContentScroll.ScrollToTop();
        RefreshUi();
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_game is null) return;
        _ = TogglePlayAsync(_game);
    }

    private void PlayButton_MouseMove(object sender, MouseEventArgs e)
    {
        if (_playShift is null || _playLabelShift is null) return;

        var point = e.GetPosition(PlayButton);
        var width = Math.Max(1, PlayButton.ActualWidth);
        var height = Math.Max(1, PlayButton.ActualHeight);
        var nx = Math.Clamp((point.X / width - 0.5) * 2, -1, 1);
        var ny = Math.Clamp((point.Y / height - 0.5) * 2, -1, 1);

        MoveTransform(_playShift, nx * 3.5, ny * 2.2, 90);
        MoveTransform(_playLabelShift, nx * 5.5, ny * 3.5, 90);
    }

    private void PlayButton_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_playShift is null || _playLabelShift is null) return;
        MoveTransform(_playShift, 0, 0, 240);
        MoveTransform(_playLabelShift, 0, 0, 240);
    }

    private static void MoveTransform(TranslateTransform transform, double x, double y, int milliseconds)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(milliseconds);
        transform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, duration) { EasingFunction = ease });
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, duration) { EasingFunction = ease });
    }

    private async Task TogglePlayAsync(GameEntry game)
    {
        if (_gameRuns.ContainsKey(game))
        {
            StopGame(game);
            return;
        }

        SelectGame(game);
        await PlayGameAsync(game);
    }

    private async Task RunAsAdminAsync(GameEntry game)
    {
        if (_gameRuns.ContainsKey(game))
        {
            ShowSnackbar("Close the game first to start it again.");
            return;
        }

        SelectGame(game);
        await StartGameAsync(game, forceAdmin: true);
    }

    private async Task PlayGameAsync(GameEntry game)
    {
        if (_gameRuns.ContainsKey(game)) return;

        if (!game.CanPlay)
        {
            if (game.HasEmulator && !game.HasImage)
            {
                var imageDialog = new OpenFileDialog
                {
                    Title = "Pick the game image for " + game.Name,
                    Filter = "Game images (*.iso;*.img;*.bin;*.cue;*.rom;*.zip;*.7z;*.rvz;*.wbfs;*.nsp;*.xci)|*.iso;*.img;*.bin;*.cue;*.rom;*.zip;*.7z;*.rvz;*.wbfs;*.nsp;*.xci|All files (*.*)|*.*",
                    InitialDirectory = Directory.Exists(game.Folder) ? Path.GetFullPath(game.Folder) : "",
                };

                if (imageDialog.ShowDialog(this) != true) return;
                game.ImagePath = imageDialog.FileName;
                game.Modified = DateTime.Now;
                Store.SaveGames(Games);
            }
            else if (!game.HasLaunchUri || game.HasExe && !File.Exists(game.Exe))
            {
                var file = PickExeFile(game);
                if (file is null) return;
                game.ApplyPickedExe(file);
                Store.SaveGames(Games);
            }
        }

        await StartGameAsync(game, forceAdmin: false);
    }

    private async Task StartGameAsync(GameEntry game, bool forceAdmin)
    {
        if (_gameRuns.ContainsKey(game) || !_launchingGames.Add(game)) return;

        try
        {
        var preScript = game.PreScript;
        if (!string.IsNullOrWhiteSpace(preScript))
        {
            await Task.Run(() => ScriptRunner.RunGameScript(preScript, game, wait: true));
        }

        if (_gameRuns.ContainsKey(game)) return;

        LaunchOutcome outcome;
        var profile = ActiveProfile(game);

        try
        {
            outcome = GameLauncher.Start(game, _emulators, forceAdmin, profile);
        }
        catch (Exception ex)
        {
            game.Status = "Did not start.";
            game.NotifyLibraryChanged();
            if (!GameLauncher.IsUacCanceled(ex))
            {
                MessageBox.Show(this,
                    "The game did not start.\n\n" + ex.Message + "\n\nCheck that the game exe and its folder still exist, then try again. Use Edit to pick another exe.",
                    game.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            }

            NotifyHero();
            RefreshUi();
            return;
        }

        var state = new RunState
        {
            Process = outcome.Process,
            ProcessId = outcome.Process?.Id ?? 0,
            ProcessStartUtcTicks = RunningSessionService.StartTicks(outcome.Process),
            StartLocal = DateTime.Now,
            LastTickUtc = DateTime.UtcNow,
            ExternalUri = outcome.Process is null,
        };

        _gameRuns[game] = state;
        EnsureTickTimer();
        game.IsRunning = true;
        game.LastPlayed = DateTime.Now;
        game.Status = "Running..." + (profile is not null ? " (" + profile.Name + ")" : "");
        HideNotice();

        if (game.CompletionStatus is "Not Played" or "Plan to Play" or "")
            game.CompletionStatus = "Playing";

        if (outcome.Process is { } process)
        {
            AttachProcess(game, state, process);
        }
        else
        {
            game.Status = "Launched through " + outcome.Target + ".";
            _ = WatchUriGameAsync(game, state);
        }

        if (_gameRuns.ContainsKey(game))
        {
            game.NotifyLibraryChanged();
            SaveRunningSessions();
            Store.SaveGames(Games);
        }

        if (_settings.HideOnLaunch)
        {
            if (_tray is not null)
            {
                if (IsVisible) _ = Dispatcher.BeginInvoke(new Action(HideToTray), DispatcherPriority.Background);
            }
            else
            {
                WindowState = WindowState.Minimized;
            }
        }

        NotifyHero();
        RefreshUi();
        UpdatePerformanceMode();
        }
        finally
        {
            _launchingGames.Remove(game);
        }
    }

    private void StopGame(GameEntry game)
    {
        if (!_gameRuns.TryGetValue(game, out var state)) return;

        if (state.ExternalUri || state.Process is null)
        {
            state.StoppedByUser = true;
            OnGameExited(game, state);
            return;
        }

        var process = state.Process;
        state.StoppedByUser = true;

        // Close the process off the window thread, so the window never freezes.
        Task.Run(() =>
        {
            var exited = false;
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
                exited = process.HasExited;
            }
            catch (Exception ex)
            {
                App.Log(ex, "game stop: " + game.Name);
                try { exited = process.HasExited; } catch (Exception) { exited = false; }
            }

            if (Dispatcher.HasShutdownStarted) return;
            if (exited)
            {
                Dispatcher.BeginInvoke(new Action(() => OnGameExited(game, state)));
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_gameRuns.ContainsKey(game)) ShowSnackbar("Could not close " + game.Name + ". Close it from Task Manager, then try again.");
                }));
            }
        });
    }

    private void OnGameExited(GameEntry game, RunState state)
    {
        if (!_gameRuns.TryGetValue(game, out var current) || !ReferenceEquals(current, state))
            return;

        var added = CreditSeconds(state);
        game.PlaytimeSeconds += added;

        int? exitCode = null;
        if (!state.ExternalUri && state.Process is not null)
        {
            try { exitCode = state.Process.ExitCode; }
            catch (Exception) { exitCode = null; }
        }

        _gameRuns.Remove(game);
        SaveRunningSessions();
        UpdatePerformanceMode();
        EnsureTickTimer();

        try
        {
            state.Process?.Dispose();
        }
        catch (Exception)
        {
            // The process handle is already gone.
        }

        var session = Math.Max(0, state.SessionSeconds);
        var crashed = exitCode.HasValue && exitCode.Value != 0 && !state.StoppedByUser;
        game.IsRunning = false;
        game.Status = crashed ? "Closed with an error (exit code " + exitCode + ")." : "Stopped.";
        game.PlayCount++;
        if (crashed)
        {
            game.CrashCount++;
            game.LastExitCode = exitCode;
            App.Log("game exited with error: " + game.Name + " exit code " + exitCode + " after " + session + "s");
        }
        game.Sessions.Add(new PlaySession { Start = state.StartLocal, End = DateTime.Now, Seconds = session });
        if (game.Sessions.Count > 100) game.Sessions.RemoveRange(0, game.Sessions.Count - 100);
        game.NotifyLibraryChanged();

        if (!string.IsNullOrWhiteSpace(game.PostScript))
        {
            var script = game.PostScript;
            _ = Task.Run(() => ScriptRunner.RunGameScript(script, game, wait: false));
        }

        try
        {
            Store.SaveGames(Games);
        }
        catch (Exception ex)
        {
            App.Log(ex, "exit: could not save the game list");
        }

        // Back up the save files after the game closes, off the window thread.
        if (_settings.BackupSavesOnExit)
            _ = Task.Run(() => SaveGameService.BackupIfEnabled(game));

        if (_settings.NotifyOnExit)
        {
            _tray?.ShowMessage(game.Name + (crashed ? " closed with an error" : " closed"),
                crashed
                    ? "Exit code " + exitCode + "." + (session > 0 ? " Played for " + DisplayText.Playtime(session) + "." : "")
                    : session > 0 ? "Played for " + DisplayText.Playtime(session) + "." : "The game closed.");
        }

        if (crashed) ShowCrashNotice(game, exitCode ?? 0);

        NotifyHero();
        RefreshUi();
        ResumeDeferredStartupWork();

        // A game started from fullscreen brings fullscreen back when it closes.
        if (_returnToFullscreen is not null && ReferenceEquals(_returnToFullscreen, game))
        {
            _returnToFullscreen = null;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_gameRuns.ContainsKey(game)) return;
                if (!IsVisible) ShowFromTray();
                OpenFullscreen(game);
            }), DispatcherPriority.Background);
        }
    }

    private void PickExe(GameEntry game)
    {
        if (_gameRuns.ContainsKey(game))
        {
            ShowSnackbar("Close the game first to change its exe.");
            return;
        }

        var file = PickExeFile(game);
        if (file is null) return;

        game.ApplyPickedExe(file);

        Store.SaveGames(Games);
        NotifyHero();
        RefreshUi();
        ShowSnackbar("Exe saved for " + game.Name + ".");
    }

    /// <summary>The file browser for the game exe. It opens in the game folder.</summary>
    private string? PickExeFile(GameEntry game)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick the exe of " + game.Name,
            Filter = "Programs (*.exe;*.bat;*.cmd;*.lnk)|*.exe;*.bat;*.cmd;*.lnk|All files (*.*)|*.*",
            // GetFullPath turns C:/Games into C:\Games, which the file browser needs.
            InitialDirectory = Directory.Exists(game.Folder) ? Path.GetFullPath(game.Folder) : "",
        };

        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private void ChooseArtwork(GameEntry game)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick a picture for " + game.Name,
            Filter = "Pictures (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp|All files (*.*)|*.*",
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            Directory.CreateDirectory(AppPaths.ArtDir);

            var extension = Path.GetExtension(dialog.FileName);
            var target = Path.Combine(AppPaths.ArtDir, game.Id + "-chosen" + extension);

            File.Copy(dialog.FileName, target, overwrite: true);
            game.ArtPath = target;
            game.Modified = DateTime.Now;

            Store.SaveGames(Games);
            WarmUpArt(game);
            RefreshUi();
            ShowSnackbar("Banner saved for " + game.Name + ".");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "The picture could not be saved.\n\n" + ex.Message,
                game.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void WarmUpArt(GameEntry game)
    {
        var one = new List<GameEntry> { game };
        _ = GameArt.WarmUpAsync(one);
    }

    private void ToggleFavorite(GameEntry game)
    {
        game.Favorite = !game.Favorite;
        game.Modified = DateTime.Now;
        game.NotifyLibraryChanged();
        Store.SaveGames(Games);
        RefreshUi();
        ShowSnackbar(game.Favorite ? "Added to favorites: " + game.Name : "Removed from favorites: " + game.Name);
    }

    private void Favorite_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not null) ToggleFavorite(_game);
    }

    private void ToggleHidden(GameEntry game)
    {
        if (_gameRuns.ContainsKey(game))
        {
            ShowSnackbar("Close the game first to hide it.");
            return;
        }

        game.Hidden = !game.Hidden;
        game.Modified = DateTime.Now;
        Store.SaveGames(Games);
        ApplyFilters();
        ShowSnackbar(game.Hidden ? game.Name + " is now hidden. Turn on Show hidden in Settings or pick the Hidden filter." : game.Name + " is visible again.");
    }

    private void RemoveGame(GameEntry game)
    {
        if (_gameRuns.ContainsKey(game))
        {
            ShowSnackbar("Close the game first to remove it from the list.");
            return;
        }

        var dialog = new HoldConfirmWindow(
            "Remove game",
            "Remove " + game.Name + " from the list?\n\nIts files stay on disk. Its ports and details are removed with it.",
            "Hold to remove") { Owner = this };

        if (dialog.ShowDialog() != true) return;

        Games.Remove(game);
        Store.SaveGames(Games);

        if (ReferenceEquals(game, _game)) SetSelectedGame(null);

        _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
        if (_visibleGames.Count > 0) SetSelectedGame(_visibleGames[0]);
        BuildFilterOptions();
        RefreshUi();
        ShowSnackbar("Removed from the list: " + game.Name);
    }

    private void EditGame_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not null) OpenEditGame(_game);
    }

    private void Metadata_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not null) OpenMetadata(_game);
    }

    private void OpenEditGame(GameEntry game)
    {
        SelectGame(game);

        var dialog = new GameEditWindow(game, _emulators) { Owner = this };
        if (dialog.ShowDialog() != true || !dialog.Saved) return;

        Store.SaveGames(Games);
        WarmUpArt(game);
        ReadFilterFromControls();
        BuildFilterOptions();
        _loadingFilters = true;
        ApplySettingsControls();
        _loadingFilters = false;
        ApplyFilters();
        ShowSnackbar("Saved changes to " + game.Name + ".");
    }

    private void OpenMetadata(GameEntry game)
    {
        SelectGame(game);

        var dialog = new MetadataWindow(game, _settings) { Owner = this };
        if (dialog.ShowDialog() != true || !dialog.Applied) return;

        Store.SaveGames(Games);
        WarmUpArt(game);
        ReadFilterFromControls();
        BuildFilterOptions();
        ApplyFilters();
        ShowSnackbar("Metadata saved for " + game.Name + ".");
    }

    // ---------------------------------------------------------------- add and import games

    private void AddGame_Click(object sender, MouseButtonEventArgs e) => OpenAddGameDialog();

    private void AddFirstGame_Click(object sender, RoutedEventArgs e) => OpenAddGameDialog();

    private void AddCatalog_Click(object sender, MouseButtonEventArgs e) => OpenCatalogDialog();

    private void AddCatalogButton_Click(object sender, RoutedEventArgs e) => OpenCatalogDialog();

    /// <summary>Adds a game from the online catalog as a tracker entry. The game has no folder or exe.</summary>
    private void OpenCatalogDialog()
    {
        var dialog = new CatalogWindow(Games, _settings) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Added is null) return;

        var game = dialog.Added;
        Games.Add(game);

        Store.SaveGames(Games);
        ReadFilterFromControls();
        BuildFilterOptions();
        ClearFilterControls();
        SetSelectedGame(game);
        _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
        RefreshUi();
        _ = GameArt.WarmUpAsync(new[] { game });
        ShowSnackbar("Added to your library: " + game.Name + ". Change its status when you start playing.");
    }

    private void OpenAddGameDialog()
    {
        var dialog = new AddGameWindow(Games) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Added.Count == 0) return;

        foreach (var game in dialog.Added) Games.Add(game);

        Store.SaveGames(Games);
        ReadFilterFromControls();
        BuildFilterOptions();
        ClearFilterControls();
        SetSelectedGame(dialog.Added[0]);
        _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
        RefreshUi();
        _ = GameArt.WarmUpAsync(dialog.Added);
        ShowSnackbar(dialog.Added.Count == 1 ? "Game added: " + dialog.Added[0].Name : dialog.Added.Count + " games added.");
    }

    private void ImportGames_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ImportGamesWindow(Games) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Added.Count == 0) return;

        foreach (var game in dialog.Added) Games.Add(game);

        Store.SaveGames(Games);
        ReadFilterFromControls();
        BuildFilterOptions();
        ClearFilterControls();
        SetSelectedGame(dialog.Added[0]);
        _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
        RefreshUi();
        _ = GameArt.WarmUpAsync(dialog.Added);
        ShowSnackbar("Imported " + dialog.Added.Count + " game(s). You can edit each one or download its metadata.");
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;

        var result = DropImporter.Apply(paths, Games, NewGameId, g => _gameRuns.ContainsKey(g));
        var added = result.Added;
        var picked = result.ExeSet;

        if (added.Count == 0 && picked.Count == 0)
        {
            ShowSnackbar("No new game folder, game or exe was added.");
            return;
        }

        // DropImporter puts the new games into Games; the refresh below shows them.
        Store.SaveGames(Games);
        ReadFilterFromControls();
        BuildFilterOptions();
        ClearFilterControls();
        SetSelectedGame(added.Count > 0 ? added[0] : picked[0]);
        _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
        RefreshUi();
        if (added.Count > 0) _ = GameArt.WarmUpAsync(added);

        var parts = new List<string>();
        if (added.Count > 0)
        {
            var folders = added.Count(g => !g.HasExe);
            if (folders == added.Count)
                parts.Add("Added " + added.Count + " game folder(s). Press Play once to pick each exe.");
            else if (folders == 0)
                parts.Add("Added " + added.Count + " game(s) from the dropped file(s).");
            else
                parts.Add("Added " + added.Count + " game(s).");
        }
        if (picked.Count > 0)
            parts.Add("Set the exe for " + picked.Count + (picked.Count == 1 ? " game." : " games."));

        ShowSnackbar(string.Join(" ", parts));
    }

    private string NewGameId(string name)
    {
        var baseId = PortScanner.MakeId(name);
        var id = baseId;
        var number = 2;
        while (Games.Any(g => g.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ||
               Directory.Exists(AppPaths.ArtDirFor(id)))
        {
            id = baseId + "-" + number;
            number++;
        }

        return id;
    }

    // ---------------------------------------------------------------- random, fullscreen, settings, stats

    private async Task PickRandomAsync()
    {
        var pool = _visibleGames.ToList();

        if (pool.Count == 0)
        {
            ShowSnackbar(Games.Count == 0 ? "Add a game first to pick a random game." : "No games in the current view to pick from.");
            return;
        }

        var dialog = new RandomGameWindow(pool, _game) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Chosen is null) return;

        var chosen = dialog.Chosen;
        SelectGame(chosen);
        await PlayGameAsync(chosen);
    }

    private void Random_Click(object sender, RoutedEventArgs e)
    {
        _ = PickRandomAsync();
    }

    private async void OpenFullscreen(GameEntry? select = null)
    {
        if (_fullscreenOpen) return;

        var pool = _visibleGames.ToList();

        if (pool.Count == 0)
        {
            ShowSnackbar(Games.Count == 0 ? "Add a game first to use fullscreen." : "No games in the current view to show in fullscreen.");
            return;
        }

        var dialog = new FullscreenWindow(pool, select ?? _game, _settings.FullscreenController) { Owner = this };

        bool launch;
        _fullscreenOpen = true;
        try
        {
            launch = dialog.ShowDialog() == true;
        }
        finally
        {
            _fullscreenOpen = false;
        }

        if (dialog.LibraryChanged)
        {
            Store.SaveGames(Games);
            RefreshUi();
        }

        if (launch && dialog.SelectedGame is { } chosen)
        {
            SelectGame(chosen);
            _returnToFullscreen = chosen;
            await PlayGameAsync(chosen);
            if (_returnToFullscreen is not null && !_gameRuns.ContainsKey(chosen)) _returnToFullscreen = null;
        }
    }

    private void Fullscreen_Click(object sender, RoutedEventArgs e) => OpenFullscreen();

    private void Settings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void OpenSettings()
    {
        var gamesRunning = _gameRuns.Count > 0 || _portRuns.Count > 0;
        var dialog = new SettingsWindow(_settings, gamesRunning) { Owner = this };
        var saved = dialog.ShowDialog() == true;

        // The Emulators window saves its own file, also when the user then cancels Settings.
        if (dialog.EmulatorsChanged) _emulators = Store.LoadEmulators();
        if (!saved) return;

        if (dialog.LibraryRestored || dialog.SyncFolderMerged || dialog.CloudMerged)
        {
            ReloadLibraryFromDisk();
            return;
        }

        _emulators = Store.LoadEmulators();
        _viewMode = _settings.ViewMode;
        ApplySettingsControls();
        ApplyFilters();
        UpdatePerformanceMode();
        ShowSnackbar("Settings saved.");
    }

    private void ReloadLibraryFromDisk()
    {
        if (_gameRuns.Count > 0 || _portRuns.Count > 0)
        {
            ShowSnackbar("Close the running games first, then reload the library.");
            return;
        }

        _settings = Store.LoadSettings();
        _viewMode = _settings.ViewMode;
        ThemeService.Apply(_settings.Theme);
        _emulators = Store.LoadEmulators();

        Games.Clear();
        var games = Store.LoadGames() ?? new List<GameEntry>();
        foreach (var game in games) Games.Add(game);

        SetSelectedGame(null);
        _loadingFilters = true;
        ReadFilterFromControls();
        _filter = new LibraryFilter();
        BuildFilterOptions();
        BuildSortAndGroup();
        LoadPresetList();
        ApplySettingsControls();
        _loadingFilters = false;

        var selected = Games.FirstOrDefault(g =>
                           string.Equals(g.Id, _settings.LastGameId, StringComparison.OrdinalIgnoreCase))
                       ?? Games.FirstOrDefault();
        SetSelectedGame(selected);
        ClearFilterControls();
        _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
        if (_game is not null && !_visibleGames.Contains(_game)) SetSelectedGame(_visibleGames.FirstOrDefault());
        if (_game is null && _visibleGames.Count > 0) SetSelectedGame(_visibleGames[0]);
        RefreshUi();
        _ = GameArt.WarmUpAsync(Games);
        var attention = Games.Count(g => g.NeedsAttention);
        ShowSnackbar(attention == 0
            ? "Library reloaded."
            : "Library reloaded. " + attention + (attention == 1 ? " game needs" : " games need") + " attention.");
    }

    private void Statistics_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new StatisticsWindow(Games) { Owner = this };
        dialog.ShowDialog();
        if (dialog.AddGameRequested) OpenAddGameDialog();
    }

    // ---------------------------------------------------------------- command palette and library health

    private void CommandPalette_Click(object sender, RoutedEventArgs e) => OpenCommandPalette();
    private void LibraryHealth_Click(object sender, RoutedEventArgs e) => OpenLibraryHealth();

    private void OpenCommandPalette()
    {
        if (_paletteOpen) return;
        _paletteOpen = true;

        try
        {
            var pool = Games.Where(g => !g.Hidden || _settings.ShowHidden).ToList();
            var dialog = new CommandPaletteWindow(pool, _game is not null) { Owner = this };
            if (dialog.ShowDialog() != true) return;

            if (dialog.SelectedGame is { } picked)
            {
                if (!_visibleGames.Contains(picked))
                {
                    ClearFilterControls();
                    _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
                }

                SelectGame(picked);
                if (!dialog.SelectOnly) _ = PlayGameAsync(picked);
            }
            else if (dialog.CommandId.Length > 0)
            {
                RunPaletteCommand(dialog.CommandId);
            }
        }
        finally
        {
            _paletteOpen = false;
        }
    }

    private void RunPaletteCommand(string id)
    {
        switch (id)
        {
            case "add-game": OpenAddGameDialog(); break;
            case "import-games": ImportGames_Click(this, new RoutedEventArgs()); break;
            case "health": OpenLibraryHealth(); break;
            case "filter-all": ClearFilterControls(); ApplyFilters(); ShowSnackbar("Showing all games."); break;
            case "filter-favorites": SetQuickFilter("Favorites"); break;
            case "filter-recent": SetQuickFilter("Recently played"); break;
            case "filter-unplayed": SetQuickFilter("Unplayed"); break;
            case "filter-attention": SetQuickFilter("Needs attention"); break;
            case "filter-installed": SetQuickFilter("Installed"); break;
            case "toggle-hidden": ToggleShowHidden(); break;
            case "statistics": Statistics_Click(this, new RoutedEventArgs()); break;
            case "random": _ = PickRandomAsync(); break;
            case "fullscreen": OpenFullscreen(); break;
            case "play-next": OpenPlayNext(); break;
            case "bulk-metadata": OpenBulkMetadata(); break;
            case "repair-moved": OpenMovedLibrary(); break;
            case "disk-cleanup": OpenDiskCleanup(); break;
            case "steam-import": OpenSteamImport(); break;
            case "bulk-edit": OpenBulkEditForSelection(); break;
            case "bulk-edit-selected": OpenBulkEditForSelection(); break;
            case "first-run": _ = ShowFirstRunGuide(force: true); break;
            case "journal-selected": if (_game is not null) OpenJournal(_game); break;
            case "capture-selected": if (_game is not null) CaptureScreenshot(_game); break;
            case "sync-now": _ = SyncNowAsync(); break;
            case "cloud-sync": _ = RunCloudSyncAsync(true); break;
            case "check-updates": _ = OpenUpdatesAsync(); break;
            case "backup-saves-selected": if (_game is not null) BackUpSavesNow(_game); break;
            case "open-save-folder-selected": if (_game is not null) OpenSaveFolder(_game); break;
            case "play-next-selected": if (_game is not null) _ = PlayGameAsync(_game); break;
            case "play-selected": if (_game is not null) _ = PlayGameAsync(_game); break;
            case "edit-selected": if (_game is not null) OpenEditGame(_game); break;
            case "metadata-selected": if (_game is not null) OpenMetadata(_game); break;
            case "favorite-selected": if (_game is not null) ToggleFavorite(_game); break;
            case "shortcut-selected": if (_game is not null) CreateDesktopShortcut(_game); break;
            case "folder-selected": if (_game is not null) SystemTools.OpenFolder(_game.Folder); break;
            case "view-details": SetViewMode("Details"); break;
            case "view-grid": SetViewMode("Grid"); break;
            case "view-list": SetViewMode("List"); break;
            case "view-board": SetViewMode("Board"); break;
            case "show-filters":
                if (FilterPanel.Visibility == Visibility.Visible)
                {
                    FilterPanel.Visibility = Visibility.Collapsed;
                }
                else
                {
                    FilterPanel.Visibility = Visibility.Visible;
                    SearchBox.Focus();
                }
                break;
            case "reload": ReloadLibraryFromDisk(); break;
            case "settings": OpenSettings(); break;
        }
    }

    private void SetQuickFilter(string key)
    {
        FilterPanel.Visibility = Visibility.Visible;
        _loadingFilters = true;
        SelectByText(FilterKeyBox, key, "All");
        _loadingFilters = false;
        ApplyFilters();
        ShowSnackbar("Filter: " + key + ".");
    }

    private void ToggleShowHidden()
    {
        _settings.ShowHidden = !_settings.ShowHidden;
        Store.SaveSettings(_settings);
        ApplySettingsControls();
        ApplyFilters();
        ShowSnackbar(_settings.ShowHidden ? "Hidden games are shown." : "Hidden games are hidden.");
    }

    private void OpenLibraryHealth()
    {
        if (_healthOpen) return;
        _healthOpen = true;

        try
        {
            var dialog = new LibraryHealthWindow(Games, _emulators) { Owner = this };
            var accepted = dialog.ShowDialog() == true;

            if (dialog.AddGameRequested)
            {
                _healthOpen = false;
                OpenAddGameDialog();
                return;
            }

            if (dialog.BulkMetadataRequested)
            {
                _healthOpen = false;
                OpenBulkMetadata();
                return;
            }

            if (dialog.FindMovedRequested)
            {
                _healthOpen = false;
                OpenMovedLibrary();
                return;
            }

            if (dialog.SizesChanged)
            {
                Store.SaveGames(Games);
                NotifyHero();
                RefreshUi();
            }

            if (!accepted || dialog.ActionGame is not { } game) return;

            if (dialog.ActionKind == HealthAction.Edit)
            {
                OpenEditGame(game);
            }
            else if (dialog.ActionKind == HealthAction.PickExe)
            {
                PickExe(game);
            }
            else if (dialog.ActionKind == HealthAction.Show)
            {
                if (!_visibleGames.Contains(game))
                {
                    ClearFilterControls();
                    _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
                }

                if (_visibleGames.Contains(game)) SelectGame(game);
                else ShowSnackbar(game.Name + " is hidden. Turn on Show hidden in Settings or pick the Hidden filter.");
            }
        }
        finally
        {
            _healthOpen = false;
        }
    }

    // ---------------------------------------------------------------- continue playing, profiles, saves, goals

    private static LaunchProfileEntry? ActiveProfile(GameEntry game) =>
        game.LaunchProfiles.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Id) &&
                                                p.Id.Equals(game.ActiveProfileId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Shows the Profile list next to Play when the selected game has profiles.</summary>
    private void UpdateProfilePanel()
    {
        if (ProfilePanel is null || ProfileCombo is null) return;
        _loadingProfile = true;
        try
        {
            if (_game is null || _port is not null || _game.LaunchProfiles.Count == 0)
            {
                ProfilePanel.Visibility = Visibility.Collapsed;
                return;
            }

            var names = new List<string> { "Default" };
            names.AddRange(_game.LaunchProfiles.Where(p => !string.IsNullOrWhiteSpace(p.Name)).Select(p => p.Name));
            if (ProfileCombo.Items.Count != names.Count || !names.SequenceEqual(ProfileCombo.Items.Cast<string>()))
                ProfileCombo.ItemsSource = names;

            var active = ActiveProfile(_game);
            ProfileCombo.SelectedItem = active?.Name ?? "Default";
            ProfileCombo.IsEnabled = !IsGameRunning;
            ProfilePanel.Visibility = Visibility.Visible;
        }
        finally
        {
            _loadingProfile = false;
        }
    }

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfile || _game is null) return;
        var name = ProfileCombo.SelectedItem as string ?? "Default";
        var profile = name == "Default" ? null : _game.LaunchProfiles.FirstOrDefault(p => p.Name == name);
        var wanted = profile?.Id ?? "";
        if (wanted.Equals(_game.ActiveProfileId, StringComparison.OrdinalIgnoreCase)) return;

        _game.ActiveProfileId = wanted;
        _game.Modified = DateTime.Now;
        Store.SaveGames(Games);
        ShowSnackbar(profile is null ? "Play uses the default start settings." : "Play uses profile: " + profile.Name);
    }

    private async Task PlayWithProfileAsync(GameEntry game, string profileId)
    {
        if (_gameRuns.ContainsKey(game))
        {
            ShowSnackbar("Close the game first to start it again with another profile.");
            return;
        }

        game.ActiveProfileId = profileId;
        game.Modified = DateTime.Now;
        Store.SaveGames(Games);
        SelectGame(game);
        await PlayGameAsync(game);
    }

    /// <summary>The row of games that were played recently and are not finished yet.</summary>
    private void BuildContinue()
    {
        if (ContinuePanel is null || ContinueHost is null) return;
        ContinueHost.Children.Clear();

        if (_viewMode != "Details" || _game is null || _visibleGames.Count == 0)
        {
            ContinuePanel.Visibility = Visibility.Collapsed;
            return;
        }

        var recent = _visibleGames
            .Where(g => !g.Hidden && g.LastPlayed is not null && !PlayNextService.IsClosed(g))
            .OrderByDescending(g => g.LastPlayed)
            .Take(5)
            .ToList();

        if (recent.Count == 0 || (recent.Count == 1 && ReferenceEquals(recent[0], _game)))
        {
            ContinuePanel.Visibility = Visibility.Collapsed;
            return;
        }

        var cardStyle = (Style)FindResource("SectionCard");
        foreach (var game in recent)
        {
            var g = game;
            var image = new Border
            {
                Width = 62,
                Height = 84,
                CornerRadius = new CornerRadius(6),
                Background = (Brush)FindResource("Surface.Hero"),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Image { Source = GameArt.Cover(game), Stretch = Stretch.UniformToFill },
            };
            RenderOptions.SetBitmapScalingMode((System.Windows.UIElement)image.Child, BitmapScalingMode.HighQuality);

            var text = new StackPanel { Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Width = 150 };
            text.Children.Add(new TextBlock
            {
                Text = game.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Text.Primary"),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            text.Children.Add(new TextBlock
            {
                Text = game.LastPlayedDisplay,
                FontSize = 11,
                Foreground = (Brush)FindResource("Text.Muted"),
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });

            var play = new Button
            {
                Content = game.IsRunning ? "Stop" : "▶  Play",
                Style = (Style)FindResource(game.IsRunning ? "StopButton" : "HeroButton"),
                Height = 32,
                Width = 74,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = (game.IsRunning ? "Stop " : "Play ") + game.Name,
            };
            play.Click += (_, ev) => { ev.Handled = true; _ = TogglePlayAsync(g); };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(image);
            row.Children.Add(text);
            row.Children.Add(play);

            var card = new Border
            {
                Style = cardStyle,
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 10, 10),
                Cursor = Cursors.Hand,
                Child = row,
                ToolTip = "Show " + game.Name + " in the library.",
            };
            card.MouseLeftButtonUp += (_, _) => SelectGame(g);
            System.Windows.Automation.AutomationProperties.SetName(card, "Continue " + game.Name);
            ContinueHost.Children.Add(card);
        }

        ContinuePanel.Visibility = Visibility.Visible;
    }

    // ---------------------------------------------------------------- save game backups

    private void BackUpSavesNow(GameEntry game)
    {
        var folder = SaveGameService.Resolve(game);
        if (folder.Length == 0)
        {
            ShowSnackbar("No save folder found for " + game.Name + ". Right-click the game and choose Choose save folder...");
            return;
        }

        ShowSnackbar("Backing up saves for " + game.Name + "...");
        _ = Task.Run(() =>
        {
            var info = SaveGameService.Backup(game);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (info is null) ShowSnackbar("No save files found in " + folder + ".");
                else
                {
                    RefreshUi();
                    ShowSnackbar("Saves backed up for " + game.Name + ": " + DisplayText.Size(info.Bytes) + " (" + info.When.ToString("HH:mm") + ").");
                }
            }));
        });
    }

    private void RestoreSaves(GameEntry game, SaveBackupInfo info)
    {
        if (_gameRuns.ContainsKey(game))
        {
            ShowSnackbar("Close the game first to restore its saves.");
            return;
        }

        var folder = SaveGameService.Resolve(game);
        var answer = MessageBox.Show(this,
            "Restore the saves of " + game.Name + " from " + info.When.ToString("d MMM yyyy HH:mm") + "?\n\n" +
            "This replaces the save files in:\n" + (folder.Length > 0 ? folder : "(no save folder found)") +
            "\n\nA copy of the current saves is saved first.",
            "Restore saves", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            var message = SaveGameService.Restore(game, info.Path);
            ShowSnackbar(message);
            NotifyHero();
            RefreshUi();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "The saves could not be restored.\n\n" + ex.Message + "\n\nCheck that the game is closed and the save folder is writable, then try again.",
                game.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ChooseSaveFolder(GameEntry game)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the save folder of " + game.Name };
        var current = SaveGameService.Resolve(game);
        if (Directory.Exists(current)) dialog.InitialDirectory = current;
        else if (Directory.Exists(game.Folder)) dialog.InitialDirectory = Path.GetFullPath(game.Folder);
        if (dialog.ShowDialog(this) != true) return;

        game.SaveFolder = dialog.FolderName;
        game.Modified = DateTime.Now;
        Store.SaveGames(Games);
        NotifyHero();
        RefreshUi();
        ShowSnackbar("Save folder saved for " + game.Name + ".");
    }

    private void OpenSaveFolder(GameEntry game)
    {
        var folder = SaveGameService.Resolve(game);
        if (folder.Length == 0)
        {
            ShowSnackbar("No save folder found for " + game.Name + ". Right-click the game and choose Choose save folder...");
            return;
        }

        SystemTools.OpenFolder(folder);
    }

    // ---------------------------------------------------------------- crash notice

    private void ShowCrashNotice(GameEntry game, int exitCode)
    {
        if (NoticeBar is null || NoticeText is null) return;
        _noticeGame = game;
        NoticeText.Text = game.Name + " closed with an error (exit code " + exitCode + ")." +
                          (game.Sessions.Count > 0 ? " It ran for " + DisplayText.Playtime(game.Sessions[^1].Seconds) + "." : "");
        NoticeBar.Visibility = Visibility.Visible;
    }

    private void HideNotice()
    {
        _noticeGame = null;
        if (NoticeBar is not null) NoticeBar.Visibility = Visibility.Collapsed;
    }

    private void NoticePlay_Click(object sender, RoutedEventArgs e)
    {
        var game = _noticeGame;
        HideNotice();
        if (game is not null) _ = TogglePlayAsync(game);
    }

    private void NoticeLog_Click(object sender, RoutedEventArgs e)
    {
        var log = Path.Combine(AppPaths.DataDir, "app.log");
        if (!File.Exists(log))
        {
            ShowSnackbar("No app.log yet.");
            return;
        }

        try { System.Diagnostics.Process.Start(new ProcessStartInfo(log) { UseShellExecute = true }); }
        catch (Exception ex) { ShowSnackbar("Could not open app.log. " + ex.Message); }
    }

    private void NoticeDismiss_Click(object sender, RoutedEventArgs e) => HideNotice();

    // ---------------------------------------------------------------- saved smart lists, backlog board, bulk edit

    /// <summary>Sidebar group of saved presets (smart lists) with a live count for each.</summary>
    private void BuildCollections()
    {
        if (CollectionsSection is null || CollectionsList is null) return;
        CollectionsList.Children.Clear();

        var presets = _settings.Presets.Where(p => !string.IsNullOrWhiteSpace(p.Name)).ToList();
        CollectionsSection.Visibility = presets.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (presets.Count == 0) return;

        var rowStyle = (Style)FindResource("GameRow");
        var accent = (Brush)FindResource("Accent.Hero");
        var textBrush = (Brush)FindResource("Text.Primary");
        var muted = (Brush)FindResource("Text.Muted");

        foreach (var preset in presets)
        {
            var picked = preset;
            var count = GameFiltering.CountForPreset(Games, _settings, picked);
            var active = _activePresetName.Equals(picked.Name, StringComparison.OrdinalIgnoreCase);

            var dock = new DockPanel();
            var countText = new TextBlock
            {
                Text = count.ToString(),
                FontSize = 11,
                Foreground = muted,
                Margin = new Thickness(6, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(countText, Dock.Right);
            dock.Children.Add(countText);
            dock.Children.Add(new TextBlock
            {
                Text = picked.Name,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = textBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            });

            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(new Rectangle
            {
                Width = 3,
                Height = 14,
                RadiusX = 1.5,
                RadiusY = 1.5,
                Fill = active ? accent : System.Windows.Media.Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
            });
            panel.Children.Add(dock);

            var removeItem = Menu("Remove smart list", () =>
            {
                _settings.Presets.RemoveAll(p => p.Name.Equals(picked.Name, StringComparison.OrdinalIgnoreCase));
                if (_activePresetName.Equals(picked.Name, StringComparison.OrdinalIgnoreCase)) _activePresetName = "";
                Store.SaveSettings(_settings);
                LoadPresetList();
                RefreshUi();
                ShowSnackbar("Smart list removed: " + picked.Name);
            });
            var menu = new ContextMenu();
            menu.Items.Add(removeItem);

            var row = new Border
            {
                Style = rowStyle,
                Child = panel,
                Tag = picked,
                Margin = new Thickness(0, 0, 0, 6),
                ContextMenu = menu,
                ToolTip = "Smart list: shows " + count + (count == 1 ? " game now." : " games now.") + " Right-click to remove.",
            };
            if (active) row.Background = (Brush)FindResource("Surface.CardHover");
            row.MouseLeftButtonUp += (_, _) =>
            {
                ApplyPreset(picked);
                ShowSnackbar("Smart list: " + picked.Name + " (" + GameFiltering.CountForPreset(Games, _settings, picked) + ").");
            };
            CollectionsList.Children.Add(row);
        }
    }

    private void BuildBoard()
    {
        BoardHost.Children.Clear();
        if (_viewMode != "Board" || _visibleGames.Count == 0) return;

        var buckets = BacklogBoardService.Buckets(_visibleGames);
        var grid = new Grid();
        for (var i = 0; i < BacklogBoardService.Columns.Length; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (var i = 0; i < BacklogBoardService.Columns.Length; i++)
        {
            var column = BacklogBoardService.Columns[i];
            var games = buckets[column];

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var count = new TextBlock
            {
                Text = games.Count.ToString(),
                FontSize = 11,
                Foreground = (Brush)FindResource("Text.Muted"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(count, Dock.Right);
            header.Children.Add(count);
            header.Children.Add(new TextBlock
            {
                Text = column,
                FontFamily = (FontFamily)FindResource("Font.Display"),
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Text.Primary"),
            });

            var stack = new StackPanel();
            stack.Children.Add(header);
            if (games.Count == 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "Drop a game here, or use the game menu.",
                    FontSize = 11,
                    Foreground = (Brush)FindResource("Text.Muted"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 8),
                });
            }
            foreach (var game in games) stack.Children.Add(BuildBoardCard(game));

            var cell = new Border
            {
                Background = (Brush)FindResource("Surface.Card"),
                BorderBrush = (Brush)FindResource("Border.Card"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 10, 10, 8),
                Margin = new Thickness(0, 0, i == BacklogBoardService.Columns.Length - 1 ? 0 : 10, 0),
                Child = stack,
                AllowDrop = true,
                Tag = column,
            };

            var wanted = column;
            cell.DragOver += (_, e) =>
            {
                e.Effects = e.Data.GetDataPresent("DoudiGame") ? DragDropEffects.Move : DragDropEffects.None;
                e.Handled = true;
            };
            cell.Drop += (_, e) =>
            {
                if (e.Data.GetData("DoudiGame") is not string id) return;
                var game = _visibleGames.FirstOrDefault(g => g.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                if (game is not null) SetBoardColumn(game, wanted);
                e.Handled = true;
            };

            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }

        BoardHost.Children.Add(grid);
        BoardHost.Children.Add(new TextBlock
        {
            Text = "Drag a card to another column, or right-click a game and pick Board column. Double-click a card to play.",
            FontSize = 11,
            Foreground = (Brush)FindResource("Text.Muted"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 10, 0, 0),
        });
    }

    private Border BuildBoardCard(GameEntry game)
    {
        var bulkPicked = _bulkSelected.Contains(game);
        var selected = ReferenceEquals(game, _game) || bulkPicked;
        Point start = default;

        var cover = new Border
        {
            Width = 42,
            Height = 56,
            CornerRadius = new CornerRadius(7),
            Background = (Brush)FindResource("Surface.Elevated"),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new Image { Source = GameArt.SmallImage(game), Stretch = Stretch.UniformToFill },
        };
        RenderOptions.SetBitmapScalingMode((Image)cover.Child, BitmapScalingMode.HighQuality);
        cover.Clip = new RectangleGeometry(new Rect(0, 0, 42, 56), 7, 7);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0) };
        text.Children.Add(new TextBlock
        {
            Text = (game.IsRunning ? "▶  " : "") + (game.Favorite ? "★  " : "") + game.Name,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Text.Primary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        text.Children.Add(new TextBlock
        {
            Text = game.CompletionStatus + (game.PlaytimeSeconds > 0 ? "  ·  " + DisplayText.Playtime(game.PlaytimeSeconds) : ""),
            FontSize = 10,
            Foreground = (Brush)FindResource("Text.Muted"),
            Margin = new Thickness(0, 3, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(cover, 0);
        Grid.SetColumn(text, 1);
        grid.Children.Add(cover);
        grid.Children.Add(text);

        var card = new Border
        {
            Background = (Brush)FindResource(selected ? "Surface.CardHover" : "Surface.Elevated"),
            BorderBrush = (Brush)FindResource(selected ? "Accent.Hero" : "Border.Card"),
            BorderThickness = new Thickness(selected ? 2 : 1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 7, 8, 7),
            Margin = new Thickness(0, 0, 0, 7),
            Cursor = Cursors.Hand,
            Tag = game,
            ContextMenu = BuildGameMenu(game),
            Child = grid,
            ToolTip = game.Name + "  ·  Drag to another column, or right-click for Board column.",
        };

        card.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(this);
        card.MouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            var now = e.GetPosition(this);
            if (Math.Abs(now.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(now.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            DragDrop.DoDragDrop(card, new DataObject("DoudiGame", game.Id), DragDropEffects.Move);
        };
        card.MouseLeftButtonUp += (_, _) => HandleGameSelection(game);
        card.MouseLeftButtonDown += async (_, e) =>
        {
            if (e.ClickCount != 2) return;
            SelectGame(game);
            await PlayGameAsync(game);
        };

        return card;
    }

    private void SetBoardColumn(GameEntry game, string column)
    {
        if (!BacklogBoardService.Move(game, column)) return;
        Store.SaveGames(Games);
        RefreshUi();
        ShowSnackbar(game.Name + " moved to " + BacklogBoardService.ColumnFor(game) + ".");
    }

    private void HandleGameSelection(GameEntry game)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        if (ctrl)
        {
            ToggleBulkSelection(game);
            return;
        }

        SelectGame(game);
    }

    private void ToggleBulkSelection(GameEntry game)
    {
        if (!_bulkSelected.Remove(game)) _bulkSelected.Add(game);
        RefreshUi();
    }

    private void UpdateSelectionBar()
    {
        if (SelectionBar is null || SelectionText is null) return;
        var count = _bulkSelected.Count;
        SelectionBar.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (count == 0) return;
        var names = string.Join(", ", _bulkSelected.Take(3).Select(g => g.Name));
        if (count > 3) names += " and " + (count - 3) + " more";
        SelectionText.Text = count + (count == 1 ? " game" : " games") + " selected for bulk edit: " + names +
                             ". Hold Ctrl and click more cards in Grid, List or Board.";
    }

    private void BulkEdit_Click(object sender, RoutedEventArgs e) => OpenBulkEditForSelection();

    private void ClearBulkSelection_Click(object sender, RoutedEventArgs e)
    {
        _bulkSelected.Clear();
        RefreshUi();
    }

    private void OpenBulkEditForSelection()
    {
        List<GameEntry> targets;
        if (_bulkSelected.Count > 0) targets = _bulkSelected.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
        else if (_game is not null) targets = new List<GameEntry> { _game };
        else
        {
            ShowSnackbar("Pick games first: hold Ctrl and click cards in Grid, List or Board.");
            return;
        }

        var dialog = new BulkEditWindow(targets) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        var result = dialog.Result;
        if (result.Changed == 0 && result.Backups == 0)
        {
            ShowSnackbar("No changes were made.");
            return;
        }

        Store.SaveGames(Games);
        _bulkSelected.Clear();
        ReadFilterFromControls();
        BuildFilterOptions();
        ApplyFilters();
        var parts = new List<string>();
        if (result.Changed > 0) parts.Add(result.Changed + (result.Changed == 1 ? " game updated" : " games updated"));
        if (result.Backups > 0) parts.Add(result.Backups + (result.Backups == 1 ? " save backup" : " save backups"));
        if (result.Skipped > 0) parts.Add(result.Skipped + " without a save folder skipped");
        ShowSnackbar(string.Join("  ·  ", parts) + ".");
    }

    // ---------------------------------------------------------------- screenshots, journal, cleanup, steam data

    private void CaptureScreenshotForActive()
    {
        var target = _gameRuns.Keys.FirstOrDefault() ?? _game;
        if (target is null)
        {
            ShowSnackbar("Pick a game first, then press F12 to capture a screenshot.");
            return;
        }

        CaptureScreenshot(target);
    }

    private void CaptureScreenshot(GameEntry game)
    {
        var info = ScreenshotService.Capture(game);
        if (info is null)
        {
            ShowSnackbar("The screenshot could not be saved. Details are in app.log.");
            return;
        }

        ShowSnackbar("Screenshot saved for " + game.Name + ": " + info.Name);
        if (ReferenceEquals(game, _game) && _viewMode == "Details") BuildDetails();
    }

    private void CaptureShot_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not null) CaptureScreenshot(_game);
    }

    private void OpenShotsFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_game is null) return;
        var folder = ScreenshotService.DirFor(_game.Id);
        Directory.CreateDirectory(folder);
        SystemTools.OpenFolder(folder);
    }

    private static ImageSource? LoadShotImage(string path)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.DecodePixelWidth = 264;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void BuildScreenshotGallery(GameEntry game)
    {
        if (DetailsShotsPanel is null || DetailsShotsList is null) return;
        DetailsShotsList.Children.Clear();
        var shots = ScreenshotService.List(game.Id);
        DetailsShotsPanel.Visibility = shots.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (shots.Count == 0) return;

        if (DetailsShotsTitle is not null)
            DetailsShotsTitle.Text = "Screenshots (" + shots.Count + ")";

        foreach (var shot in shots.Take(8))
        {
            var image = LoadShotImage(shot.Path);
            if (image is null) continue;

            var thumb = new Border
            {
                Width = 132,
                Height = 76,
                CornerRadius = new CornerRadius(8),
                Background = (Brush)FindResource("Surface.Elevated"),
                ClipToBounds = true,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 8, 8),
                Child = new Image { Source = image, Stretch = Stretch.UniformToFill },
                ToolTip = shot.When.ToString("d MMM yyyy HH:mm") + "  ·  click to open",
            };
            thumb.Clip = new RectangleGeometry(new Rect(0, 0, 132, 76), 8, 8);

            var current = shot;
            var menu = new ContextMenu();
            menu.Items.Add(Menu("Open", () => OpenFile(current.Path)));
            menu.Items.Add(Menu("Show in folder", () =>
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + current.Path + "\"") { UseShellExecute = true }); }
                catch (Exception ex) { App.Log(ex, "screenshots: show in folder"); }
            }));
            menu.Items.Add(DangerMenu("Delete screenshot", () =>
            {
                if (ScreenshotService.Delete(current.Path) && ReferenceEquals(game, _game))
                {
                    BuildDetails();
                    ShowSnackbar("Screenshot deleted.");
                }
            }));
            thumb.ContextMenu = menu;
            thumb.MouseLeftButtonUp += (_, _) => OpenFile(current.Path);
            DetailsShotsList.Children.Add(thumb);
        }
    }

    private static void OpenFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { App.Log(ex, "open file failed"); }
    }

    private void OpenJournal(GameEntry game)
    {
        var dialog = new JournalWindow(game, () =>
        {
            Store.SaveGames(Games);
            RefreshUi();
        }) { Owner = this };
        dialog.ShowDialog();
        RefreshUi();
    }

    private void OpenDiskCleanup()
    {
        var dialog = new DiskCleanupWindow(Games) { Owner = this };
        dialog.ShowDialog();
        if (!dialog.Changed) return;
        Store.SaveGames(Games);
        RefreshUi();
        ShowSnackbar("Disk cleanup changes saved.");
    }

    private void OpenSteamImport()
    {
        var dialog = new SteamImportWindow(Games) { Owner = this };
        dialog.ShowDialog();
        if (dialog.Updated.Count == 0) return;

        Store.SaveGames(Games);
        _ = GameArt.WarmUpAsync(dialog.Updated);
        RefreshUi();
        ShowSnackbar("Steam local data imported for " + dialog.Updated.Count + (dialog.Updated.Count == 1 ? " game." : " games."));
    }

    /// <summary>Shows both copies of each sync conflict. Called from the sync worker or the UI thread.</summary>
    private IReadOnlyDictionary<string, bool>? ResolveSyncConflicts(IReadOnlyList<SyncConflict> conflicts)
    {
        if (conflicts.Count == 0) return new Dictionary<string, bool>();
        if (Dispatcher.HasShutdownStarted || _exiting) return null;

        try
        {
            return Dispatcher.Invoke(() =>
            {
                var dialog = new SyncConflictWindow(conflicts) { Owner = IsVisible ? this : null };
                return dialog.ShowDialog() == true
                    ? (IReadOnlyDictionary<string, bool>?)dialog.Choices
                    : null;
            });
        }
        catch (Exception ex)
        {
            App.Log(ex, "sync: conflict dialog failed");
            return null;
        }
    }

    // ---------------------------------------------------------------- first-run setup guide

    private void ShowFirstRunGuide()
    {
        if (_firstRunShown || _exiting) return;
        _firstRunShown = true;
        if (_settings.FirstRunDone || File.Exists(AppPaths.GamesPath) || Games.Count > 0)
        {
            if (!_settings.FirstRunDone)
            {
                _settings.FirstRunDone = true;
                try { Store.SaveSettings(_settings); } catch (Exception ex) { App.Log(ex, "first run: save settings"); }
            }
            return;
        }

        _ = ShowFirstRunGuide(force: false);
    }

    private async Task<bool> ShowFirstRunGuide(bool force)
    {
        if (_firstRunShown && !force) return false;
        _firstRunShown = true;
        if (force && _settings.FirstRunDone && File.Exists(AppPaths.GamesPath))
        {
            // An explicit request to see the guide again works even with a library.
        }

        var wasDark = _settings.Theme;
        var dialog = new FirstRunWindow(_settings, Games) { Owner = IsVisible ? this : null };
        var finished = dialog.ShowDialog() == true;
        _settings.FirstRunDone = true;

        if (!_settings.Theme.Equals(wasDark, StringComparison.OrdinalIgnoreCase))
            ThemeService.Apply(_settings.Theme);
        try { Store.SaveSettings(_settings); } catch (Exception ex) { App.Log(ex, "first run: save settings"); }

        if (finished && dialog.Added.Count > 0)
        {
            foreach (var game in dialog.Added) Games.Add(game);
            Store.SaveGames(Games);
            _ = GameArt.WarmUpAsync(dialog.Added);
            ClearFilterControls();
            ReadFilterFromControls();
            BuildFilterOptions();
            LoadPresetList();
            ApplySettingsControls();
            _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
            if (_game is null && _visibleGames.Count > 0) SetSelectedGame(_visibleGames[0]);
            RefreshUi();
            await Task.Yield();
            ShowSnackbar("Added " + dialog.Added.Count + (dialog.Added.Count == 1 ? " game" : " games") + " from your stores.");
            return true;
        }

        RefreshUi();
        return false;
    }

    // ---------------------------------------------------------------- sync, updates, play next, bulk tools

    private async Task SyncNowAsync()
    {
        var folder = _settings.SyncFolder;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            ShowSnackbar("Pick an existing sync folder in Settings first.");
            return;
        }

        ShowSnackbar("Syncing the library with the sync folder...");
        try
        {
            var outcome = await Task.Run(() => SyncService.SyncWithFolder(folder));
            if (outcome.ChangedLocal && !AnyRunActive)
            {
                ReloadLibraryFromDisk();
                ShowSnackbar(outcome.Summary);
            }
            else
            {
                ShowSnackbar(outcome.Summary + (outcome.ChangedLocal ? " Close running games, then press F5 to reload." : ""));
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "sync now");
            ShowSnackbar("Sync failed: " + ex.Message);
        }
    }

    // ---------------------------------------------------------------- cloud sync

    private bool CloudSignedIn =>
        _settings is not null &&
        _settings.CloudRefreshToken.Trim().Length > 0 && _settings.CloudUid.Trim().Length > 0 &&
        _settings.CloudProjectId.Trim().Length > 0 && _settings.CloudApiKey.Trim().Length > 0;

    private void OnCloudSyncRequested()
    {
        if (Dispatcher.HasShutdownStarted) return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(OnCloudSyncRequested));
            return;
        }

        if (_settings is null || !_settings.CloudAutoSync || !CloudSignedIn || _cloudDebounce is null) return;
        _cloudDebounce.Stop();
        _cloudDebounce.Start();
    }

    /// <summary>
    /// Sends local changes to the cloud and brings back changes from other devices.
    /// Automatic runs skip while a game runs, so they never slow a game. Manual runs say why.
    /// </summary>
    private async Task RunCloudSyncAsync(bool manual)
    {
        if (_cloudSyncing)
        {
            if (manual) ShowSnackbar("A cloud sync is already running.");
            return;
        }
        if (_settings is null || !CloudSignedIn)
        {
            if (manual) ShowSnackbar("Sign in to cloud sync in Settings first.");
            return;
        }
        if (!manual && !_settings.CloudAutoSync) return;
        if (AnyRunActive)
        {
            if (manual) ShowSnackbar("Close the running games first, then sync.");
            return;
        }

        _cloudSyncing = true;
        if (manual) ShowSnackbar("Syncing with the cloud...");

        try
        {
            var snapshot = Games.ToList();
            var result = await Task.Run(() => CloudSyncService.SyncAsync(_settings, snapshot));

            if (result.ChangedLocal && !AnyRunActive && !Dispatcher.HasShutdownStarted)
            {
                var selectedId = _game?.Id ?? "";
                Games.Clear();
                foreach (var game in result.MergedGames) Games.Add(game);

                _loadingFilters = true;
                ReadFilterFromControls();
                BuildFilterOptions();
                BuildSortAndGroup();
                _loadingFilters = false;

                var selected = Games.FirstOrDefault(g =>
                                   string.Equals(g.Id, selectedId, StringComparison.OrdinalIgnoreCase))
                               ?? Games.FirstOrDefault();
                SetSelectedGame(selected);
                _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
                RefreshUi();
                _ = GameArt.WarmUpAsync(Games);
                ShowSnackbar(result.Summary);
            }
            else if (manual)
            {
                ShowSnackbar(result.Summary);
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "cloud sync");
            if (manual) ShowSnackbar("Cloud sync failed: " + ex.Message);
        }
        finally
        {
            _cloudSyncing = false;
        }
    }

    private async Task CheckForUpdatesAsync(bool silent)
    {
        try
        {
            var info = await UpdateService.CheckAsync();
            if (info is null || !info.IsNewer || info.Tag.Equals(_settings.IgnoredUpdateVersion, StringComparison.OrdinalIgnoreCase))
            {
                if (UpdateBadge is not null) UpdateBadge.Visibility = Visibility.Collapsed;
                _availableUpdate = null;
                if (!silent) ShowSnackbar("You have the latest version.");
                return;
            }

            _availableUpdate = info;
            if (UpdateBadgeText is not null) UpdateBadgeText.Text = "Update " + info.Tag + " available";
            if (UpdateBadge is not null) UpdateBadge.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            App.Log(ex, "update check");
            if (!silent) ShowSnackbar("Could not check for updates. Check your internet connection and try again.");
        }
    }

    private void UpdateBadge_Click(object sender, MouseButtonEventArgs e) => _ = OpenUpdatesAsync();

    private async Task OpenUpdatesAsync()
    {
        if (_updateDialogOpen) return;
        _updateDialogOpen = true;
        try
        {
            var dialog = new UpdateWindow { Owner = this };
            var newer = dialog.ShowDialog() == true;
            if (!newer)
            {
                // Refresh the badge: it may be gone already, or the user chose not to download.
                await CheckForUpdatesAsync(silent: true);
            }
        }
        finally
        {
            _updateDialogOpen = false;
        }
    }

    private async void OpenPlayNext()
    {
        var dialog = new PlayNextWindow(Games, DateTime.Today) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        var game = dialog.ChosenGame ?? dialog.ShowGame;
        if (game is null) return;

        if (!_visibleGames.Contains(game))
        {
            ClearFilterControls();
            _visibleGames = GameFiltering.Apply(Games, _settings, _filter);
        }

        SelectGame(game);
        if (dialog.ChosenGame is not null) await PlayGameAsync(game);
    }

    private void OpenBulkMetadata()
    {
        var dialog = new BulkMetadataWindow(Games, _settings) { Owner = this };
        dialog.ShowDialog();
        if (dialog.Updated.Count == 0) return;

        Store.SaveGames(Games);
        _ = GameArt.WarmUpAsync(dialog.Updated);
        ReadFilterFromControls();
        BuildFilterOptions();
        ApplyFilters();
        ShowSnackbar("Metadata updated for " + dialog.Updated.Count + (dialog.Updated.Count == 1 ? " game." : " games."));
    }

    private void OpenMovedLibrary()
    {
        var dialog = new MovedLibraryWindow(Games) { Owner = this };
        dialog.ShowDialog();
        if (!dialog.Repaired) return;

        Store.SaveGames(Games);
        RefreshUi();
        ShowSnackbar("Game folders repaired. Check the games that still need attention.");
    }

    // ---------------------------------------------------------------- keyboard

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;

        if (ctrl && e.Key == Key.K)
        {
            OpenCommandPalette();
            e.Handled = true;
            return;
        }
        else if (ctrl && e.Key == Key.F)
        {
            FilterPanel.Visibility = Visibility.Visible;
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.F11)
        {
            OpenFullscreen();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.R && Keyboard.FocusedElement is not TextBoxBase)
        {
            _ = PickRandomAsync();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.E && Keyboard.FocusedElement is not TextBoxBase)
        {
            if (_game is not null) OpenEditGame(_game);
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.N && Keyboard.FocusedElement is not TextBoxBase)
        {
            OpenAddGameDialog();
            e.Handled = true;
        }
        else if (ctrl && (e.Key == Key.D1 || e.Key == Key.NumPad1))
        {
            SetViewMode("Details");
            e.Handled = true;
        }
        else if (ctrl && (e.Key == Key.D2 || e.Key == Key.NumPad2))
        {
            SetViewMode("Grid");
            e.Handled = true;
        }
        else if (ctrl && (e.Key == Key.D3 || e.Key == Key.NumPad3))
        {
            SetViewMode("List");
            e.Handled = true;
        }
        else if (ctrl && (e.Key == Key.D4 || e.Key == Key.NumPad4))
        {
            SetViewMode("Board");
            e.Handled = true;
        }
        else if (e.Key == Key.F12)
        {
            CaptureScreenshotForActive();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.OemComma)
        {
            OpenSettings();
            e.Handled = true;
        }
        else if (e.Key == Key.F5)
        {
            ReloadLibraryFromDisk();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.Text.Length > 0 && SearchBox.IsKeyboardFocusWithin)
        {
            SearchBox.Text = "";
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && FilterPanel.Visibility == Visibility.Visible)
        {
            FilterPanel.Visibility = Visibility.Collapsed;
            UpdateFiltersButtonState();
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.None &&
                 e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End &&
                 Keyboard.FocusedElement is not TextBoxBase &&
                 Keyboard.FocusedElement is not ComboBox &&
                 Keyboard.FocusedElement is not ComboBoxItem &&
                 _visibleGames.Count > 0)
        {
            MoveSelection(e.Key);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter &&
                 Keyboard.Modifiers == ModifierKeys.None &&
                 _game is not null &&
                 !_game.HidePlay &&
                 !_gameRuns.ContainsKey(_game) &&
                 Keyboard.FocusedElement is not ButtonBase &&
                 Keyboard.FocusedElement is not TextBoxBase &&
                 Keyboard.FocusedElement is not ComboBox &&
                 Keyboard.FocusedElement is not ComboBoxItem)
        {
            _ = PlayGameAsync(_game);
            e.Handled = true;
        }
    }

    /// <summary>Moves the selected game with the arrow keys, Page Up/Down, Home and End.</summary>
    private void MoveSelection(Key key)
    {
        var index = _game is null ? -1 : _visibleGames.IndexOf(_game);
        var last = _visibleGames.Count - 1;
        var next = index;

        switch (key)
        {
            case Key.Home:
                next = 0;
                break;
            case Key.End:
                next = last;
                break;
            case Key.Up:
                next = index <= 0 ? 0 : index - 1;
                break;
            case Key.Down:
                next = index < 0 ? 0 : Math.Min(last, index + 1);
                break;
            case Key.PageUp:
                next = index < 0 ? 0 : Math.Max(0, index - 10);
                break;
            case Key.PageDown:
                next = index < 0 ? 0 : Math.Min(last, index + 10);
                break;
        }

        if (next < 0 || next > last) return;
        if (next != index) SelectGame(_visibleGames[next]);
        if (next < GameList.Children.Count && GameList.Children[next] is FrameworkElement row) row.BringIntoView();
    }

    // ---------------------------------------------------------------- ports

    private void AddPort_Click(object sender, RoutedEventArgs e)
    {
        if (_game is null) return;

        var dialog = new AddPortWindow(Ports, _game.Folder) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        if (dialog.Added is { } added)
        {
            // A new port takes a picture that no other port of this game shows.
            added.ArtIndex = GameArt.FreeIndex(_game, Ports.Select(p => p.ArtIndex));
            _game.Ports.Add(added);
            Ports.Add(added);
            Store.SaveGames(Games);
            SelectPort(added);
        }
        else if (dialog.DescriptionUpdated is not null)
        {
            Store.SaveGames(Games);
            NotifyHero();
        }

        RefreshUi();
    }

    private void RemovePort_Click(object sender, RoutedEventArgs e)
    {
        var port = PortFrom(sender);
        if (port is null || _game is null) return;

        if (_portRuns.ContainsKey(port))
        {
            ShowSnackbar("Close the port first to remove it from the list.");
            return;
        }

        var dialog = new HoldConfirmWindow(
            "Remove port",
            "Remove " + port.Name + " from the list?\n\nThe files stay on disk.",
            "Hold to remove") { Owner = this };

        if (dialog.ShowDialog() != true) return;

        var wasSelected = ReferenceEquals(port, _port);

        _game.Ports.Remove(port);
        Ports.Remove(port);
        Store.SaveGames(Games);

        if (wasSelected) SelectPort(null);

        RefreshUi();
    }

    private void PortMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu) Motion.OpenMenuFromPointer(menu);
    }

    /// <summary>The port of the right-click menu: its Tag, or the card it was opened on.</summary>
    private static PortEntry? PortFrom(object sender)
    {
        if (sender is FrameworkElement { Tag: PortEntry tagged }) return tagged;

        if (sender is MenuItem menu && menu.Parent is ContextMenu context &&
            context.PlacementTarget is FrameworkElement card && card.DataContext is PortEntry port)
        {
            return port;
        }

        return null;
    }

    private void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not PortEntry port) return;

        if (_portRuns.ContainsKey(port))
        {
            StopPort(port);
            return;
        }

        SelectPort(port);
        StartPort(port, port.HasRuntime ? port.Runtime : port.Launcher);
    }

    private void LaunchLauncher_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not PortEntry port) return;
        SelectPort(port);
        StartPort(port, port.Launcher);
    }

    private void StartPort(PortEntry port, string relativeExe)
    {
        if (string.IsNullOrWhiteSpace(relativeExe)) return;
        if (_portRuns.ContainsKey(port)) return;

        var exe = port.ResolvePath(relativeExe);

        if (!File.Exists(exe))
        {
            MessageBox.Show(this,
                "The port file is missing:\n\n" + exe + "\n\nRestore the port files, or remove the port and add it again.",
                port.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // The game path comes from the port's own settings, never from this launcher.
        var gameExe = PortConfig.ReadGameExe(port.Folder);

        if (port.NeedsGame && !File.Exists(gameExe))
        {
            MessageBox.Show(this,
                "This port has no game path in its own settings.\n\nOpen Launch launcher once and set the game there. Then use Launch again.",
                port.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var arguments = port.BuildArguments(gameExe);

        try
        {
            var process = LaunchService.Start(port, exe, arguments);
            var state = new RunState
            {
                Process = process,
                StartLocal = DateTime.Now,
                LastTickUtc = DateTime.UtcNow,
            };

            _portRuns[port] = state;
            EnsureTickTimer();
            port.IsRunning = true;
            port.Status = "Running...";
            port.LastPlayed = DateTime.Now;

            process.Exited += (_, _) =>
            {
                if (Dispatcher.HasShutdownStarted) return;
                Dispatcher.BeginInvoke(new Action(() => OnPortExited(port, state)));
            };

            if (process.HasExited) OnPortExited(port, state);
        }
        catch (Exception ex)
        {
            port.IsRunning = false;
            port.Status = "Failed to start.";
            MessageBox.Show(this,
                "The port did not start.\n\n" + ex.Message + "\n\nCheck that the port files still exist, then try Launch again.",
                port.Name, MessageBoxButton.OK, MessageBoxImage.Error);
        }

        NotifyHero();
        UpdatePerformanceMode();
    }

    /// <summary>Stop closes the port. Its exit puts the button back to Launch.</summary>
    private void StopPort(PortEntry port)
    {
        if (!_portRuns.TryGetValue(port, out var state)) return;

        if (state.Process is null)
        {
            OnPortExited(port, state);
            return;
        }

        var process = state.Process;

        // Close the process off the window thread, so the window never freezes.
        Task.Run(() =>
        {
            var exited = false;
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
                exited = process.HasExited;
            }
            catch (Exception ex)
            {
                App.Log(ex, "port stop: " + port.Name);
                try { exited = process.HasExited; } catch (Exception) { exited = false; }
            }

            if (Dispatcher.HasShutdownStarted) return;
            if (exited)
            {
                Dispatcher.BeginInvoke(new Action(() => OnPortExited(port, state)));
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_portRuns.ContainsKey(port)) ShowSnackbar("Could not close " + port.Name + ". Close it from Task Manager, then try again.");
                }));
            }
        });
    }

    private void OnPortExited(PortEntry port, RunState state)
    {
        if (!_portRuns.TryGetValue(port, out var current) || !ReferenceEquals(current, state))
            return;

        var added = CreditSeconds(state);
        port.PlaytimeSeconds += added;

        string code;
        try
        {
            code = state.Process?.ExitCode.ToString() ?? "?";
        }
        catch (Exception)
        {
            code = "?";
        }

        _portRuns.Remove(port);
        UpdatePerformanceMode();
        EnsureTickTimer();

        try
        {
            state.Process?.Dispose();
        }
        catch (Exception)
        {
            // The process handle is already gone.
        }

        port.IsRunning = false;
        port.PlayCount++;
        port.Status = "Stopped. Exit code " + code + ".";

        try
        {
            Store.SaveGames(Games);
        }
        catch (Exception ex)
        {
            App.Log(ex, "port exit: could not save the game list");
        }

        if (ReferenceEquals(port, _port)) NotifyHero();
        RefreshUi();
        UpdateTrayStatus();
        ResumeDeferredStartupWork();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
