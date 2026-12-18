using System.Reflection;

namespace DoudiLauncher.Services;

/// <summary>What the update check found.</summary>
public sealed record UpdateInfo(
    string Tag,
    string Name,
    string Notes,
    Version? Version,
    string ReleaseUrl,
    ReleaseAsset? Asset,
    bool IsNewer,
    DateTimeOffset? PublishedAt);

/// <summary>Checks the public GitHub releases for a newer Doudi Launcher.</summary>
public static class UpdateService
{
    public static readonly RepoLink Repo = new("OMGITSTX2", "doudi-launcher");

    /// <summary>The version of this build, for example 4.1.0.</summary>
    public static Version CurrentVersion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
        return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
    }

    /// <summary>Reads a tag such as v4.1.0 into a version. Null when the tag has no number.</summary>
    public static Version? ParseVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;

        var text = tag.Trim().TrimStart('v', 'V');
        var end = 0;
        while (end < text.Length && (char.IsDigit(text[end]) || text[end] == '.')) end++;
        text = text[..end].TrimEnd('.');

        if (Version.TryParse(text, out var parsed))
            return new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build), Math.Max(0, parsed.Revision));

        return null;
    }

    /// <summary>True when the release tag is a newer version than the current build.</summary>
    public static bool IsNewer(string? tag, Version? current = null)
    {
        var latest = ParseVersion(tag);
        if (latest is null) return false;
        var now = current ?? CurrentVersion();
        return latest > now;
    }

    /// <summary>Checks the latest public release. Returns null when GitHub cannot be reached.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken token = default)
    {
        var release = await GitHubClient.GetLatestReleaseAsync(Repo, token);
        if (release is null) return null;

        var asset = GitHubClient.PickDownload(release);
        return new UpdateInfo(
            release.Tag,
            string.IsNullOrWhiteSpace(release.Name) ? release.Tag : release.Name,
            release.Body,
            ParseVersion(release.Tag),
            Repo.HtmlUrl + "/releases/latest",
            asset,
            IsNewer(release.Tag),
            release.PublishedAt);
    }
}
