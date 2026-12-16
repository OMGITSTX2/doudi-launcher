using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>
/// Pictures of a game: banner, cover and a plain picture in the colours of the app when no
/// picture exists. The app ships no pictures: every picture comes from the user or a metadata lookup.
/// </summary>
public static class GameArt
{
    /// <summary>Width of the decoded banner picture.</summary>
    private const int DecodeWidth = 1600;

    private const int CoverDecodeWidth = 640;

    private static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".gif" };

    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();

    /// <summary>How many pictures the game has in its art folder.</summary>
    public static int Count(GameEntry game) => Files(game).Count;

    /// <summary>
    /// The banner picture of a game. Index picks one of the art folder pictures; -1 means the first.
    /// </summary>
    public static ImageSource? Artwork(GameEntry game, int index = -1)
    {
        if (!string.IsNullOrWhiteSpace(game.ArtPath) && File.Exists(game.ArtPath) && Load(game.ArtPath) is { } chosen)
            return chosen;

        var files = Files(game);
        for (var i = 0; i < files.Count; i++)
        {
            var position = (Math.Max(0, index) + i) % files.Count;
            if (Load(files[position]) is { } picture) return picture;
        }

        return Placeholder(game.Name, index < 0 ? 0 : index);
    }

    /// <summary>The cover picture for grid and list views.</summary>
    public static ImageSource? Cover(GameEntry game)
    {
        if (!string.IsNullOrWhiteSpace(game.CoverPath) && File.Exists(game.CoverPath) && Load(game.CoverPath, CoverDecodeWidth) is { } cover)
            return cover;

        if (!string.IsNullOrWhiteSpace(game.ArtPath) && File.Exists(game.ArtPath) && Load(game.ArtPath, CoverDecodeWidth) is { } chosen)
            return chosen;

        foreach (var file in Files(game))
            if (Load(file, CoverDecodeWidth) is { } picture) return picture;

        return PlaceholderCover(game.Name, game.Id);
    }

    /// <summary>A small picture for list rows: the icon, or the cover.</summary>
    public static ImageSource? SmallImage(GameEntry game)
    {
        if (!string.IsNullOrWhiteSpace(game.IconPath) && File.Exists(game.IconPath) && Load(game.IconPath, 160) is { } icon)
            return icon;

        return Cover(game);
    }

    /// <summary>A picture number that no other port of this game uses yet.</summary>
    public static int FreeIndex(GameEntry game, IEnumerable<int> used)
    {
        var count = Math.Max(1, Count(game));
        var taken = used.Where(i => i >= 0 && i < count).ToHashSet();

        for (var i = 0; i < count; i++)
            if (!taken.Contains(i)) return i;

        return taken.Count % count;
    }

    /// <summary>Decodes the pictures of the games once, so the first clicks are fast too.</summary>
    public static void WarmUp(IEnumerable<GameEntry> games)
    {
        foreach (var game in games)
        {
            if (!string.IsNullOrWhiteSpace(game.ArtPath)) Load(game.ArtPath);
            if (!string.IsNullOrWhiteSpace(game.CoverPath)) Load(game.CoverPath, CoverDecodeWidth);

            foreach (var file in Files(game)) Load(file);
        }
    }

    /// <summary>The same warm-up, off the window thread, so the window shows at once.</summary>
    public static Task WarmUpAsync(IEnumerable<GameEntry> games)
    {
        var list = games.ToList();
        return Task.Run(() => WarmUp(list));
    }

    /// <summary>The picture files of a game, in name order.</summary>
    public static List<string> Files(GameEntry game)
    {
        var folder = AppPaths.ArtDirFor(game.Id);

        try
        {
            if (!Directory.Exists(folder)) return new List<string>();

            return Directory.GetFiles(folder)
                .Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .Where(f => !Path.GetFileName(f).StartsWith("cover-", StringComparison.OrdinalIgnoreCase))
                .Where(f => !Path.GetFileName(f).StartsWith("banner-chosen", StringComparison.OrdinalIgnoreCase))
                .Where(f => !Path.GetFileName(f).StartsWith("icon-", StringComparison.OrdinalIgnoreCase))
                .Where(f => !Path.GetFileName(f).StartsWith("metadata-cover", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception)
        {
            return new List<string>();
        }
    }

    private static ImageSource? Load(string path, int decodeWidth = DecodeWidth)
    {
        string key;
        try
        {
            key = path + "|" + decodeWidth + "|" + File.GetLastWriteTimeUtc(path).Ticks;
        }
        catch (Exception)
        {
            key = path;
        }

        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
        }

        ImageSource? image;

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.DecodePixelWidth = decodeWidth;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.EndInit();
            bitmap.Freeze();
            image = bitmap;
        }
        catch (Exception)
        {
            image = null;
        }

        lock (Gate)
        {
            Cache[key] = image;
            Prune();
        }

        return image;
    }

    private static void Prune()
    {
        if (Cache.Count <= 160) return;
        var old = Cache.Keys.Take(Cache.Count - 120).ToList();
        foreach (var key in old) Cache.Remove(key);
    }

    /// <summary>A plain banner picture in the colours of the app.</summary>
    private static ImageSource Placeholder(string name, int index)
    {
        var key = "plain|" + name + "|" + index;

        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var cached) && cached is not null) return cached;
        }

        var seed = StableHash(name) + index * 37;
        var random = new Random(seed);

        var hue = 205 + random.Next(0, 45);
        var top = FromHue(hue, 0.55, 0.22);
        var bottom = FromHue(hue + 25, 0.65, 0.10);

        var visual = new DrawingVisual();

        using (var dc = visual.RenderOpen())
        {
            var area = new Rect(0, 0, 1600, 900);
            dc.DrawRectangle(new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0.7, 1)), null, area);

            for (var i = 0; i < 3; i++)
            {
                var radius = 220 + random.Next(0, 260);
                var x = random.Next(0, 1600);
                var y = random.Next(0, 900);
                var colour = FromHue(hue + random.Next(-30, 60), 0.6, 0.45);
                colour.A = 26;

                dc.DrawEllipse(new SolidColorBrush(colour), null, new Point(x, y), radius, radius);
            }

            DrawInitial(dc, name, area, 260);
        }

        var bitmap = new RenderTargetBitmap(1600, 900, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();

        lock (Gate)
        {
            Cache[key] = bitmap;
        }

        return bitmap;
    }

    /// <summary>A portrait placeholder for the grid view: gradient, shapes and the first letter.</summary>
    private static ImageSource PlaceholderCover(string name, string id)
    {
        var key = "cover|" + id + "|" + name;

        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var cached) && cached is not null) return cached;
        }

        var seed = StableHash(name) + 11;
        var random = new Random(seed);

        var hue = 205 + random.Next(0, 45);
        var top = FromHue(hue, 0.55, 0.24);
        var bottom = FromHue(hue + 30, 0.65, 0.10);

        var visual = new DrawingVisual();

        using (var dc = visual.RenderOpen())
        {
            var area = new Rect(0, 0, 600, 900);
            dc.DrawRectangle(new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0.6, 1)), null, area);

            for (var i = 0; i < 4; i++)
            {
                var radius = 120 + random.Next(0, 180);
                var x = random.Next(0, 600);
                var y = random.Next(0, 900);
                var colour = FromHue(hue + random.Next(-30, 60), 0.6, 0.45);
                colour.A = 26;
                dc.DrawEllipse(new SolidColorBrush(colour), null, new Point(x, y), radius, radius);
            }

            DrawInitial(dc, name, area, 200);
        }

        var bitmap = new RenderTargetBitmap(600, 900, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();

        lock (Gate)
        {
            Cache[key] = bitmap;
        }

        return bitmap;
    }

    private static void DrawInitial(DrawingContext dc, string name, Rect area, double fontSize)
    {
        var text = (name ?? "").Trim();
        if (text.Length == 0) return;

        try
        {
            var initial = char.ToUpperInvariant(text[0]).ToString();
            var typeface = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal,
                FontWeights.Bold, FontStretches.Normal);
            var formatted = new FormattedText(initial, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                typeface, fontSize, new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), 1.0);
            dc.DrawText(formatted, new Point((area.Width - formatted.Width) / 2, (area.Height - formatted.Height) / 2));
        }
        catch (Exception)
        {
            // A placeholder without a letter is still fine.
        }
    }

    private static int StableHash(string? value)
    {
        unchecked
        {
            var hash = 17;
            foreach (var c in value ?? "") hash = hash * 31 + char.ToLowerInvariant(c);
            return hash;
        }
    }

    private static Color FromHue(double hue, double saturation, double lightness)
    {
        var h = (hue % 360 + 360) % 360 / 360.0;
        var s = Math.Clamp(saturation, 0, 1);
        var l = Math.Clamp(lightness, 0, 1);

        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs(h * 6 % 2 - 1));
        var m = l - c / 2;

        var (r, g, b) = h switch
        {
            < 1.0 / 6 => (c, x, 0.0),
            < 2.0 / 6 => (x, c, 0.0),
            < 3.0 / 6 => (0.0, c, x),
            < 4.0 / 6 => (0.0, x, c),
            < 5.0 / 6 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };

        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }
}
