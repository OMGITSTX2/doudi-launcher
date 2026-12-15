namespace DoudiLauncher.Services;

/// <summary>An owner/repo pair from a GitHub link.</summary>
public sealed record RepoLink(string Owner, string Repo)
{
    public string Slug => Owner + "/" + Repo;

    public string HtmlUrl => "https://github.com/" + Slug;

    /// <summary>Accepts https://github.com/owner/repo, owner/repo, and links with a .git ending.</summary>
    public static RepoLink? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var value = text.Trim();

        var at = value.IndexOf("github.com/", StringComparison.OrdinalIgnoreCase);
        if (at >= 0) value = value[(at + "github.com/".Length)..];

        if (value.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null;

        value = value.Trim('/');
        if (value.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) value = value[..^4];

        var parts = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;

        return new RepoLink(parts[0].Trim(), parts[1].Trim());
    }
}

/// <summary>What GitHub says about the repo.</summary>
public sealed record RepoInfo(string Name, string Description, string[] Topics, string HtmlUrl);

public sealed record ReleaseAsset(string Name, string DownloadUrl, long Size);

public sealed record ReleaseInfo(string Tag, string Name, string Body, DateTimeOffset? PublishedAt, List<ReleaseAsset> Assets);

/// <summary>What PortWatch VI says about the port, when it knows it.</summary>
public sealed record PortWatchInfo(
    string Repo,
    string Name,
    string Summary,
    string Approach,
    string Target,
    string[] Gpu,
    string Milestones,
    double? Fps);
