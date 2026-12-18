using System.Drawing;
using System.Windows.Forms;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>The icon in the Windows notification area. It keeps the app one click away when the window is hidden.</summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Icon? _loadedIcon;
    private readonly ContextMenuStrip _menu;
    private readonly Action _show;
    private readonly Action _exit;
    private readonly Action _randomGame;
    private readonly Action _fullscreen;
    private readonly Action _settings;
    private bool _disposed;
    private IReadOnlyList<(string Label, Action Play)> _quickGames = Array.Empty<(string, Action)>();
    private Action? _playNext;

    public TrayService(Action show, Action exit, Action randomGame, Action fullscreen, Action settings)
    {
        _show = show;
        _exit = exit;
        _randomGame = randomGame;
        _fullscreen = fullscreen;
        _settings = settings;
        _menu = new ContextMenuStrip();

        var icon = LoadIcon();
        _loadedIcon = icon is null || ReferenceEquals(icon, SystemIcons.Application) ? null : icon;
        _icon = new NotifyIcon
        {
            Icon = icon,
            Text = "Doudi Launcher",
            Visible = true,
            ContextMenuStrip = _menu,
        };

        _icon.DoubleClick += (_, _) => show();
        RebuildMenu();
    }

    /// <summary>The games that were played last, newest first. Hidden games are left out.</summary>
    public static List<GameEntry> RecentGames(IEnumerable<GameEntry> games, int max = 5) =>
        (games ?? Enumerable.Empty<GameEntry>())
            .Where(g => g is not null && !g.Hidden && g.LastPlayed is not null)
            .OrderByDescending(g => g.LastPlayed)
            .Take(Math.Max(1, max))
            .ToList();

    /// <summary>
    /// Rebuilds the tray menu with a "Recent games" group at the top, then "Play next".
    /// Call it again when the library changes.
    /// </summary>
    public void SetQuickGames(IReadOnlyList<(string Label, Action Play)>? quickGames, Action? playNext = null)
    {
        if (_disposed) return;
        _quickGames = quickGames ?? Array.Empty<(string, Action)>();
        _playNext = playNext;
        RebuildMenu();
    }

    private void RebuildMenu()
    {
        _menu.Items.Clear();

        if (_quickGames.Count > 0)
        {
            var header = new ToolStripMenuItem("Recent games") { Enabled = false };
            _menu.Items.Add(header);
            foreach (var (label, play) in _quickGames)
            {
                var text = string.IsNullOrWhiteSpace(label) ? "Game" : label.Trim();
                if (text.Length > 48) text = text[..47] + "…";
                _menu.Items.Add(text, null, (_, _) => play());
            }
        }

        if (_playNext is not null)
        {
            if (_quickGames.Count > 0) _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Play next...", null, (_, _) => _playNext());
        }

        if (_quickGames.Count > 0 || _playNext is not null) _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Open Doudi Launcher", null, (_, _) => _show());
        _menu.Items.Add("Pick a random game", null, (_, _) => _randomGame());
        _menu.Items.Add("Fullscreen", null, (_, _) => _fullscreen());
        _menu.Items.Add("Settings...", null, (_, _) => _settings());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => _exit());
    }

    private static Icon LoadIcon()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe))
            {
                var icon = Icon.ExtractAssociatedIcon(exe);
                if (icon is not null) return icon;
            }
        }
        catch (Exception)
        {
            // Fall back to the default icon.
        }

        return SystemIcons.Application;
    }

    /// <summary>The tooltip of the tray icon, for example with the number of running games.</summary>
    public void SetStatus(string text)
    {
        try
        {
            if (_disposed) return;
            _icon.Text = text.Length > 63 ? text[..63] : text;
        }
        catch (Exception)
        {
            // The tooltip is nice to have.
        }
    }

    public void ShowMessage(string title, string text)
    {
        try
        {
            if (_disposed) return;
            _icon.BalloonTipTitle = title;
            _icon.BalloonTipText = text;
            _icon.ShowBalloonTip(3500);
        }
        catch (Exception)
        {
            // Notifications are optional.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();
        _loadedIcon?.Dispose();
        _menu.Dispose();
    }
}
