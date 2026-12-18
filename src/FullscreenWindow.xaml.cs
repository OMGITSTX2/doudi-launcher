using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DoudiLauncher.Models;
using DoudiLauncher.Services;

namespace DoudiLauncher;

/// <summary>A full screen library view for a TV or controller. Arrows and Xbox controller move, A or Enter plays.</summary>
public partial class FullscreenWindow : Window
{
    private readonly List<GameEntry> _pool;
    private List<GameEntry> _games;
    private readonly Dictionary<GameEntry, Border> _cards = new();
    private readonly DispatcherTimer _timer;
    private GameEntry? _selected;
    private bool _useController;
    private readonly ControllerInput _controller = new();
    private int _lastSecond = -1;

    /// <summary>The game the user chose to play.</summary>
    public GameEntry? SelectedGame { get; private set; }

    /// <summary>True when a favorite was changed inside the fullscreen view.</summary>
    public bool LibraryChanged { get; private set; }

    public FullscreenWindow(IEnumerable<GameEntry> games, GameEntry? selected, bool useController)
    {
        InitializeComponent();

        TopVersionText.Text = MainWindow.FormatVersion();
        _pool = games.ToList();
        _games = _pool;
        _useController = useController;
        _selected = selected is not null && _games.Contains(selected) ? selected : _games.FirstOrDefault();

        BuildStrip();
        UpdateDetails();
        SearchBox.TextChanged += (_, _) => SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += Timer_Tick;

        Loaded += (_, _) =>
        {
            _timer.Start();
            Activate();
            Focus();
        };

        Closed += (_, _) => _timer.Stop();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    /// <summary>Filters the strip by name, genre, tag or source. Clears the selection when no game matches.</summary>
    private void ApplyFilter()
    {
        if (!IsLoaded) return;

        var text = SearchBox.Text.Trim();
        if (text.Length == 0)
        {
            _games = _pool;
        }
        else
        {
            var terms = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            _games = _pool.Where(game =>
            {
                var haystack = (game.Name + " " + game.SourceDisplay + " " + string.Join(" ", game.Genres) + " " +
                                string.Join(" ", game.Tags) + " " + string.Join(" ", game.Collections)).ToLowerInvariant();
                return terms.All(term => haystack.Contains(term.ToLowerInvariant()));
            }).ToList();
        }

        if (_selected is not null && !_games.Contains(_selected)) _selected = _games.FirstOrDefault();
        if (_selected is null && _games.Count > 0) _selected = _games[0];
        BuildStrip();
        UpdateDetails();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchHint is not null) SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ApplyFilter();
    }

    private void BuildStrip()
    {
        StripPanel.Children.Clear();
        _cards.Clear();

        StripTitle.Text = SearchBox.Text.Trim().Length > 0
            ? "SEARCH  ·  " + _games.Count + (_games.Count == 1 ? " game" : " games")
            : "LIBRARY  ·  " + _games.Count + (_games.Count == 1 ? " game" : " games");

        if (_games.Count == 0)
        {
            StripPanel.Children.Add(new TextBlock
            {
                Text = "No games match \"" + SearchBox.Text.Trim() + "\". Press Esc to clear the search.",
                FontSize = 14,
                Foreground = (Brush)FindResource("Text.Muted"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 70, 0, 0),
            });
            return;
        }

        foreach (var game in _games)
        {
            var image = new Image
            {
                Source = GameArt.Cover(game),
                Stretch = Stretch.UniformToFill,
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            var cover = new Border
            {
                Width = 124,
                Height = 172,
                CornerRadius = new CornerRadius(10),
                Background = (Brush)FindResource("Surface.Card"),
                BorderThickness = new Thickness(2),
                BorderBrush = Brushes.Transparent,
                ClipToBounds = true,
                Child = image,
            };
            cover.Clip = new RectangleGeometry(new Rect(0, 0, 124, 172), 10, 10);

            var name = new TextBlock
            {
                Text = game.Name,
                Width = 128,
                FontSize = 12,
                Foreground = (Brush)FindResource("Text.Secondary"),
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 6, 0, 0),
            };

            var card = new StackPanel
            {
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = Cursors.Hand,
                ToolTip = game.Name,
                Tag = game,
            };
            card.Children.Add(cover);
            card.Children.Add(name);
            card.MouseLeftButtonUp += (_, _) => Select(game);

            _cards[game] = cover;
            StripPanel.Children.Add(card);
        }
    }

    private void Select(GameEntry game)
    {
        if (!_games.Contains(game)) return;
        _selected = game;
        UpdateDetails();
    }

    private void Move(int delta)
    {
        if (_games.Count == 0) return;
        var index = _selected is null ? 0 : _games.IndexOf(_selected);
        index = ((index + delta) % _games.Count + _games.Count) % _games.Count;
        _selected = _games[index];
        UpdateDetails();
    }

    private void UpdateDetails()
    {
        if (_selected is null)
        {
            NameText.Text = _pool.Count == 0 ? "No games in the library" : "No games match the search";
            DescriptionText.Text = "";
            InfoText.Text = "";
            MetaText.Text = "";
            CoverImage.Source = null;
            PlayButton.IsEnabled = false;
            FavButton.IsEnabled = false;
            PlayButton.ToolTip = "No game to play. Add a game in the main window.";
            FavButton.ToolTip = "No game selected.";
            HintText.Text = "No game to start. Add a game in the main window, then open fullscreen again.";
            return;
        }

        var game = _selected;
        CoverImage.Source = GameArt.Cover(game);
        NameText.Text = game.Name;

        var meta = new List<string>();
        if (!string.IsNullOrWhiteSpace(game.PrimaryMeta)) meta.Add(game.PrimaryMeta);
        meta.Add(game.SourceDisplay);
        if (!string.IsNullOrWhiteSpace(game.CompletionStatus)) meta.Add(game.CompletionStatus);
        MetaText.Text = string.Join("  ·  ", meta);

        var description = !string.IsNullOrWhiteSpace(game.Description) ? game.Description :
            !string.IsNullOrWhiteSpace(game.Notes) ? game.Notes : "No description yet. Use Download metadata or Edit game to add one.";
        DescriptionText.Text = description.Length > 700 ? description[..700] + "..." : description;

        var info = new List<string> { game.PlaytimeDisplay, game.LastPlayedDisplay };
        if (game.UserScore is not null) info.Add("Your score " + game.UserScore + "/100");
        if (game.ReleaseDate.Length > 0) info.Add(game.ReleaseDate);
        if (game.Genres.Count > 0) info.Add(string.Join(", ", game.Genres.Take(2)));
        if (game.Favorite) info.Add("★ Favorite");
        InfoText.Text = string.Join("  ·  ", info);

        PlayButton.Content = "▶  Play";
        FavButton.Content = game.Favorite ? "★  Favorite" : "☆  Favorite";
        PlayButton.ToolTip = game.HasEmulator && !game.HasImage
            ? "Pick the game image first. Close fullscreen and press Play to choose it."
            : !game.CanPlay
                ? "This game has no exe yet. Close fullscreen and press Play to pick it, or use Edit game."
                : "Start this game.";
        FavButton.ToolTip = "Toggle favorite for this game.";

        foreach (var pair in _cards)
        {
            pair.Value.BorderBrush = ReferenceEquals(pair.Key, game)
                ? (Brush)FindResource("Accent.Hero")
                : Brushes.Transparent;
            pair.Value.Opacity = ReferenceEquals(pair.Key, game) ? 1.0 : 0.72;
        }

        if (_cards.TryGetValue(game, out var selectedCover) && selectedCover.Parent is FrameworkElement parent)
            parent.BringIntoView();

        HintText.Text = "Tip: press F or the controller Y button to change Favorite.";
    }

    private void ToggleFavorite()
    {
        if (_selected is null) return;
        _selected.Favorite = !_selected.Favorite;
        _selected.NotifyLibraryChanged();
        LibraryChanged = true;
        UpdateDetails();
    }

    private void Launch()
    {
        if (_selected is null) return;
        if (!_selected.CanPlay && !_selected.HasEmulator)
        {
            HintText.Text = "This game has no exe yet. Close fullscreen and press Play once to pick its exe, or use Edit game.";
            return;
        }

        SelectedGame = _selected;
        DialogResult = true;
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        var now = DateTime.Now;
        if (now.Second != _lastSecond)
        {
            _lastSecond = now.Second;
            ClockText.Text = now.ToString("HH:mm");
        }

        if (_useController) PollController();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        // Typing in the search box keeps the normal text keys; Enter, Esc and the arrows still work.
        if (SearchBox.IsKeyboardFocusWithin)
        {
            if (e.Key == Key.Escape)
            {
                if (SearchBox.Text.Length > 0) SearchBox.Text = "";
                else DialogResult = false;
                e.Handled = true;
                return;
            }

            if (e.Key is not (Key.Enter or Key.Down or Key.Up)) return;
        }

        if (e.Key == Key.Oem2 || e.Key == Key.Divide)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Left:
            case Key.Up:
                Move(-1);
                e.Handled = true;
                break;
            case Key.Right:
            case Key.Down:
                Move(1);
                e.Handled = true;
                break;
            case Key.Enter:
            case Key.Space:
                Launch();
                e.Handled = true;
                break;
            case Key.Escape:
            case Key.Back:
                DialogResult = false;
                e.Handled = true;
                break;
            case Key.F:
                ToggleFavorite();
                e.Handled = true;
                break;
        }
    }

    private void Play_Click(object sender, RoutedEventArgs e) => Launch();
    private void Fav_Click(object sender, RoutedEventArgs e) => ToggleFavorite();
    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void StripScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        StripScroll.ScrollToHorizontalOffset(StripScroll.HorizontalOffset - e.Delta * 0.7);
        e.Handled = true;
    }

    // ---------------------------------------------------------------- controller

        private void PollController()
    {
        XINPUT_STATE state;
        uint result;
        try
        {
            result = XInputGetState(0, out state);
        }
        catch (Exception)
        {
            _useController = false;
            return;
        }

        if (result != 0)
        {
            // No controller is connected. Forget held buttons so a reconnect starts clean.
            _controller.Reset();
            return;
        }

        var pad = state.Gamepad;
        var frame = _controller.Read(pad.wButtons, pad.sThumbLX, pad.sThumbLY, DateTime.UtcNow);

        if (frame.MoveLeft) Move(-1);
        else if (frame.MoveRight) Move(1);
        if (frame.Launch) Launch();
        if (frame.Back) DialogResult = false;
        if (frame.Favorite) ToggleFavorite();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XINPUT_GAMEPAD
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XINPUT_STATE
    {
        public uint dwPacketNumber;
        public XINPUT_GAMEPAD Gamepad;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);
}
