using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>One screenshot file of a game.</summary>
public sealed record ScreenshotInfo(string Path, string Name, DateTime When, long Bytes);

/// <summary>Captures the screen to a per-game folder: data\screenshots\<game id>\shot-*.png.</summary>
public static class ScreenshotService
{
    private static readonly object Gate = new();

    public static string DirFor(string gameId) => AppPaths.ScreenshotsDirFor(gameId);

    /// <summary>Screenshots of a game, newest first.</summary>
    public static List<ScreenshotInfo> List(string gameId)
    {
        var folder = DirFor(gameId);
        var list = new List<ScreenshotInfo>();
        try
        {
            if (!Directory.Exists(folder)) return list;

            foreach (var file in Directory.GetFiles(folder, "shot-*.png"))
            {
                try
                {
                    var info = new FileInfo(file);
                    list.Add(new ScreenshotInfo(file, info.Name, info.LastWriteTime, info.Length));
                }
                catch (Exception)
                {
                    // A file that vanished is skipped.
                }
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "screenshots: list failed");
        }

        return list.OrderByDescending(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Saves the whole desktop, or the given screen area, as a PNG for the game.</summary>
    public static ScreenshotInfo? Capture(GameEntry game, Rectangle? area = null)
    {
        try
        {
            var bounds = area ?? SystemInformation.VirtualScreen;
            if (bounds.Width <= 0 || bounds.Height <= 0) return null;

            lock (Gate)
            {
                var folder = DirFor(game.Id);
                Directory.CreateDirectory(folder);

                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                var path = Path.Combine(folder, "shot-" + stamp + ".png");
                var counter = 2;
                while (File.Exists(path))
                    path = Path.Combine(folder, "shot-" + stamp + "-" + counter++ + ".png");

                using var bitmap = new Bitmap(bounds.Width, bounds.Height);
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);
                }

                bitmap.Save(path, ImageFormat.Png);
                var info = new FileInfo(path);
                return new ScreenshotInfo(path, info.Name, info.LastWriteTime, info.Length);
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "screenshots: capture failed for " + game.Name);
            return null;
        }
    }

    /// <summary>Deletes one screenshot. Only files inside the screenshots folder can be removed.</summary>
    public static bool Delete(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;

            var root = Path.GetFullPath(AppPaths.ScreenshotsDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(path);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;

            File.Delete(full);
            return true;
        }
        catch (Exception ex)
        {
            App.Log(ex, "screenshots: delete failed");
            return false;
        }
    }
}
