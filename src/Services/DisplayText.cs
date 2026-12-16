namespace DoudiLauncher.Services;

/// <summary>Small text helpers for play time, dates and sizes.</summary>
public static class DisplayText
{
    public static string Playtime(long seconds)
    {
        if (seconds < 60) return seconds <= 0 ? "0m" : seconds + "s";

        var minutes = seconds / 60;
        if (minutes < 60) return minutes + "m";

        var hours = minutes / 60;
        if (hours < 24)
        {
            var rest = minutes % 60;
            return rest == 0 ? hours + "h" : hours + "h " + rest + "m";
        }

        var days = hours / 24;
        var restHours = hours % 24;
        return restHours == 0 ? days + "d" : days + "d " + restHours + "h";
    }

    public static string Running(TimeSpan time)
    {
        if (time.TotalHours >= 1)
            return $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}";
        return $"{time.Minutes:00}:{time.Seconds:00}";
    }

    public static string When(DateTime value)
    {
        var local = value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
        var today = DateTime.Today;
        var day = local.Date;

        if (day == today) return "today at " + local.ToString("HH:mm");
        if (day == today.AddDays(-1)) return "yesterday at " + local.ToString("HH:mm");
        if (day.Year == today.Year) return local.ToString("d MMM") + " at " + local.ToString("HH:mm");
        return local.ToString("d MMM yyyy");
    }

    public static string Size(long bytes)
    {
        if (bytes <= 0) return "";
        if (bytes < 1048576) return (bytes / 1024.0).ToString("0") + " KB";
        if (bytes < 1073741824) return (bytes / 1048576.0).ToString("0.0") + " MB";
        return (bytes / 1073741824.0).ToString("0.00") + " GB";
    }

    public static string CommaList(IEnumerable<string> values) => string.Join(", ", values.Where(v => !string.IsNullOrWhiteSpace(v)));

    public static List<string> SplitList(string? text) =>
        (text ?? "")
            .Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>A full folder path without a trailing slash, so two copies of one folder compare equal.</summary>
    public static string NormalizeFolder(string? folder)
    {
        var trimmed = (folder ?? "").Trim().Trim('"');
        if (trimmed.Length == 0) return "";

        try
        {
            var full = Path.GetFullPath(trimmed);
            var withoutSlash = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return withoutSlash.EndsWith(':') ? full : withoutSlash;
        }
        catch (Exception)
        {
            return trimmed.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }
}
