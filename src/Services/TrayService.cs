using System.Drawing;
using System.Windows.Forms;

namespace DoudiLauncher.Services;

/// <summary>The icon in the Windows notification area. It keeps the app one click away when the window is hidden.</summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Icon? _loadedIcon;
    private readonly ContextMenuStrip _menu;
    private bool _disposed;

    public TrayService(Action show, Action exit, Action randomGame, Action fullscreen, Action settings)
    {
        _menu = new ContextMenuStrip();
        _menu.Items.Add("Open Doudi Launcher", null, (_, _) => show());
        _menu.Items.Add("Pick a random game", null, (_, _) => randomGame());
        _menu.Items.Add("Fullscreen", null, (_, _) => fullscreen());
        _menu.Items.Add("Settings...", null, (_, _) => settings());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => exit());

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
