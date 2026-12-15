using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace DoudiLauncher;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private GameEntry? _game;
    private PortEntry? _port;

    // The games and ports that this launcher started and that are still open.
    private readonly Dictionary<GameEntry, Process> _gameProcesses = new();
    private readonly Dictionary<PortEntry, Process> _portProcesses = new();

    public ObservableCollection<GameEntry> Games { get; } = new();

    /// <summary>The ports of the selected game, shown as cards.</summary>
    public ObservableCollection<PortEntry> Ports { get; } = new();

    public bool HasGames => Games.Count > 0;

    /// <summary>The picture of the banner: the port's picture, or the game's.</summary>
    public ImageSource? HeroImage => _game is null ? null : GameArt.Artwork(_game, _port?.ArtIndex ?? -1);

    public string HeroLabel => _port is null ? "GAME" : "SELECTED PORT";

    public string HeroTitle => _port?.Name ?? _game?.Name ?? "";

    public string HeroStatus => _port?.Status ?? _game?.Status ?? "";

    public string HeroDescription => _port is not null ? _port.Description : _game?.Summary ?? "";

    public bool CanPlay => _game?.CanPlay == true;

    public bool IsGameRunning => _game is not null && _gameProcesses.ContainsKey(_game);

    /// <summary>False for a game that a port starts. Then the banner has no Play button over the artwork.</summary>
    public bool ShowPlayButton => _game is not null && !_game.HidePlay;

    public string PlayLabel => IsGameRunning ? "■   Stop" : "▶   Play";

    /// <summary>The version of this build, for example v2.1.1. It comes from the project file.</summary>
    public string AppVersion => FormatVersion();

    private static string FormatVersion()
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
        Loaded += OnLoaded;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.Log("window: loaded");

        // No game is made for the user: the list starts empty until a game folder is added.
        var games = Store.LoadGames() ?? new List<GameEntry>();

        foreach (var game in games) Games.Add(game);

        SelectGame(Games.FirstOrDefault());
        RefreshUi();

        // Decode the pictures off the window thread, so a click never waits.
        _ = GameArt.WarmUpAsync(Games);

        App.Log("window: ready with " + Games.Count + " game(s)");
    }

    private void SelectGame(GameEntry? game)
    {
        if (_game is not null) _game.IsSelected = false;

        _game = game;
        if (_game is not null) _game.IsSelected = true;

        _port = null;

        Ports.Clear();
        if (_game is not null)
            foreach (var port in _game.Ports) Ports.Add(port);

        NotifyHero();
        RefreshUi();
    }

    private void SelectPort(PortEntry? port)
    {
        _port = port;
        NotifyHero();
    }

    private void NotifyHero()
    {
        OnPropertyChanged(nameof(HasGames));
        OnPropertyChanged(nameof(HeroImage));
        OnPropertyChanged(nameof(HeroLabel));
        OnPropertyChanged(nameof(HeroTitle));
        OnPropertyChanged(nameof(HeroStatus));
        OnPropertyChanged(nameof(HeroDescription));
        OnPropertyChanged(nameof(CanPlay));
        OnPropertyChanged(nameof(IsGameRunning));
        OnPropertyChanged(nameof(ShowPlayButton));
        OnPropertyChanged(nameof(PlayLabel));
        UpdatePlayButton();
    }

    /// <summary>Red Stop button while the selected game runs, blue Play button when it is closed.</summary>
    private void UpdatePlayButton()
    {
        if (PlayButton is null) return;

        PlayButton.Style = (Style)FindResource(IsGameRunning ? "StopButton" : "HeroButton");
    }

    private void RefreshUi()
    {
        BuildGameList();
        BuildCards();

        PortsCount.Text = Ports.Count == 1 ? "1 port" : Ports.Count + " ports";
        EmptyText.Visibility = Ports.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PortsSection.Visibility = _game is null ? Visibility.Collapsed : Visibility.Visible;

        Hero.Visibility = Games.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoGamesText.Visibility = Games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>One row per game, then the Add game row.</summary>
    private void BuildGameList()
    {
        GameList.Children.Clear();

        var rowStyle = (Style)FindResource("GameRow");
        var accent = (Brush)FindResource("Accent.Hero");
        var textBrush = (Brush)FindResource("Text.Primary");

        foreach (var game in Games)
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

            var name = new TextBlock
            {
                Text = game.Name,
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

            var row = new Border
            {
                Style = rowStyle,
                Child = panel,
                Tag = game,
                Margin = new Thickness(0, 0, 0, 6),
                ContextMenu = BuildGameMenu(game),
            };

            row.MouseLeftButtonUp += (_, _) => SelectGame(game);
            GameList.Children.Add(row);
        }
    }

    private ContextMenu BuildGameMenu(GameEntry game)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Menu("Choose exe...", () => PickExe(game)));
        menu.Items.Add(Menu("Choose artwork...", () => ChooseArtwork(game)));
        menu.Items.Add(Menu("Open folder", () => OpenFolder(game)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Menu("Remove game", () => RemoveGame(game)));

        return menu;
    }

    private static MenuItem Menu(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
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

    // ---------------------------------------------------------------- games

    private void AddGame_Click(object sender, MouseButtonEventArgs e)
    {
        var dialog = new AddGameWindow(Games) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Added.Count == 0) return;

        foreach (var game in dialog.Added) Games.Add(game);

        Store.SaveGames(Games);
        SelectGame(dialog.Added[0]);
        _ = GameArt.WarmUpAsync(dialog.Added);
    }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_game is null) return;

        if (_gameProcesses.ContainsKey(_game))
        {
            StopGame(_game);
            return;
        }

        if (!_game.CanPlay)
        {
            // The first Play asks for the exe. The browser opens in the game folder.
            var file = PickExeFile(_game);
            if (file is null) return;

            _game.Exe = file;
            Store.SaveGames(Games);
        }

        StartGame(_game);
    }

    private void StartGame(GameEntry game)
    {
        try
        {
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = game.Exe,
                WorkingDirectory = Path.GetDirectoryName(game.Exe) ?? game.Folder,
                UseShellExecute = true,
            });

            if (process is null)
            {
                game.Status = "Did not start.";
            }
            else
            {
                _gameProcesses[game] = process;
                game.Status = "Running...";

                process.EnableRaisingEvents = true;
                process.Exited += (_, _) =>
                {
                    if (Dispatcher.HasShutdownStarted) return;
                    Dispatcher.BeginInvoke(() => OnGameExited(game, process));
                };

                if (process.HasExited) OnGameExited(game, process);
            }
        }
        catch (Exception ex)
        {
            game.Status = "Did not start.";
            MessageBox.Show(this, "The game did not start.\n\n" + ex.Message,
                game.Name, MessageBoxButton.OK, MessageBoxImage.Error);
        }

        NotifyHero();
        RefreshUi();
    }

    /// <summary>Stop closes the game. Its exit puts the button back to Play.</summary>
    private void StopGame(GameEntry game)
    {
        if (!_gameProcesses.TryGetValue(game, out var process)) return;

        // Close the process off the window thread, so the window never freezes.
        Task.Run(() =>
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
            catch (Exception)
            {
                // The game closed by itself.
            }

            if (Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke(() => OnGameExited(game, process));
        });
    }

    private void OnGameExited(GameEntry game, Process process)
    {
        if (!_gameProcesses.TryGetValue(game, out var current) || !ReferenceEquals(current, process))
            return;

        _gameProcesses.Remove(game);
        process.Dispose();

        game.Status = "Stopped.";
        NotifyHero();
        RefreshUi();
    }

    private void PickExe(GameEntry game)
    {
        var file = PickExeFile(game);
        if (file is null) return;

        game.Exe = file;
        game.Status = "Ready";

        Store.SaveGames(Games);
        NotifyHero();
        RefreshUi();
    }

    /// <summary>The file browser for the game exe. It opens in the game folder.</summary>
    private string? PickExeFile(GameEntry game)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick the exe of " + game.Name,
            Filter = "Programs (*.exe)|*.exe|All files (*.*)|*.*",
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

            Store.SaveGames(Games);
            NotifyHero();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "The picture could not be saved.\n\n" + ex.Message,
                game.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenFolder(GameEntry game)
    {
        try
        {
            if (Directory.Exists(game.Folder))
                Process.Start(new ProcessStartInfo { FileName = game.Folder, UseShellExecute = true });
        }
        catch (Exception)
        {
            // Nothing to do: the folder is only a shortcut.
        }
    }

    private void RemoveGame(GameEntry game)
    {
        var answer = MessageBox.Show(this,
            "Remove " + game.Name + " from the list?\n\nThe files stay on disk.",
            "Remove game", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes) return;

        Games.Remove(game);
        Store.SaveGames(Games);

        SelectGame(Games.FirstOrDefault());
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

        var answer = MessageBox.Show(this,
            "Remove " + port.Name + " from the list?\n\nThe files stay on disk.",
            "Remove port", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes) return;

        var wasSelected = ReferenceEquals(port, _port);

        _game.Ports.Remove(port);
        Ports.Remove(port);
        Store.SaveGames(Games);

        if (wasSelected) SelectPort(null);

        RefreshUi();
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

        if (_portProcesses.ContainsKey(port))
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
        if (_portProcesses.ContainsKey(port)) return;

        var exe = port.ResolvePath(relativeExe);

        if (!File.Exists(exe))
        {
            MessageBox.Show(this, "This file is missing:\n\n" + exe,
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

            _portProcesses[port] = process;
            port.IsRunning = true;
            port.Status = "Running...";

            process.Exited += (_, _) =>
            {
                if (Dispatcher.HasShutdownStarted) return;
                Dispatcher.BeginInvoke(() => OnPortExited(port, process));
            };

            if (process.HasExited) OnPortExited(port, process);
        }
        catch (Exception ex)
        {
            port.IsRunning = false;
            port.Status = "Failed to start.";
            MessageBox.Show(this, "The port did not start.\n\n" + ex.Message,
                port.Name, MessageBoxButton.OK, MessageBoxImage.Error);
        }

        NotifyHero();
    }

    /// <summary>Stop closes the port. Its exit puts the button back to Launch.</summary>
    private void StopPort(PortEntry port)
    {
        if (!_portProcesses.TryGetValue(port, out var process)) return;

        // Close the process off the window thread, so the window never freezes.
        Task.Run(() =>
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
            catch (Exception)
            {
                // The port closed by itself.
            }

            if (Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke(() => OnPortExited(port, process));
        });
    }

    private void OnPortExited(PortEntry port, Process process)
    {
        if (!_portProcesses.TryGetValue(port, out var current) || !ReferenceEquals(current, process))
            return;

        string code;
        try
        {
            code = process.ExitCode.ToString();
        }
        catch (Exception)
        {
            code = "?";
        }

        _portProcesses.Remove(port);
        process.Dispose();

        port.IsRunning = false;
        port.Status = "Stopped. Exit code " + code + ".";

        if (ReferenceEquals(port, _port)) NotifyHero();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
