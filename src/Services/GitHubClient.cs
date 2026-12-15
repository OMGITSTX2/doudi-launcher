using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace DoudiLauncher.Services;

/// <summary>Talks to the public GitHub API. No sign-in is needed for these reads.</summary>
public static class GitHubClient
{
    private static readonly HttpClient Http = Create();

    private static HttpClient Create() => Net.Create(TimeSpan.FromMinutes(5));

    public static async Task<RepoInfo> GetRepoAsync(RepoLink link, CancellationToken token = default)
    {
        using var response = await Net.SendAsync(Http, $"https://api.github.com/repos/{link.Slug}",
            HttpCompletionOption.ResponseContentRead, token);

        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new InvalidOperationException("GitHub says this repo does not exist: " + link.Slug);

        if (response.StatusCode == HttpStatusCode.Forbidden)
            throw new InvalidOperationException("GitHub blocked the request. Try again later.");

        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var root = document.RootElement;

        var name = root.TryGetProperty("name", out var nameValue) ? nameValue.GetString() ?? link.Repo : link.Repo;
        var description = root.TryGetProperty("description", out var desc) && desc.ValueKind == JsonValueKind.String
            ? desc.GetString() ?? ""
            : "";

        var topics = Array.Empty<string>();
        if (root.TryGetProperty("topics", out var topicList) && topicList.ValueKind == JsonValueKind.Array)
        {
            topics = topicList.EnumerateArray()
                .Select(x => x.GetString() ?? "")
                .Where(x => x.Length > 0)
                .ToArray();
        }

        var html = root.TryGetProperty("html_url", out var htmlValue) ? htmlValue.GetString() ?? link.HtmlUrl : link.HtmlUrl;

        return new RepoInfo(name, description, topics, html);
    }

    /// <summary>The newest release, or null when the repo has none.</summary>
    public static async Task<ReleaseInfo?> GetLatestReleaseAsync(RepoLink link, CancellationToken token = default)
    {
        using var response = await Net.SendAsync(Http, $"https://api.github.com/repos/{link.Slug}/releases/latest",
            HttpCompletionOption.ResponseContentRead, token);

        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (response.StatusCode == HttpStatusCode.Forbidden) return null;

        if (!response.IsSuccessStatusCode) return null;

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var root = document.RootElement;

        var tag = root.TryGetProperty("tag_name", out var tagValue) ? tagValue.GetString() ?? "" : "";
        var name = root.TryGetProperty("name", out var nameValue) ? nameValue.GetString() ?? "" : "";
        var body = root.TryGetProperty("body", out var bodyValue) && bodyValue.ValueKind == JsonValueKind.String
            ? bodyValue.GetString() ?? ""
            : "";

        DateTimeOffset? published = null;
        if (root.TryGetProperty("published_at", out var pub) && pub.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(pub.GetString(), out var parsed))
        {
            published = parsed;
        }

        var assets = new List<ReleaseAsset>();
        if (root.TryGetProperty("assets", out var assetList) && assetList.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetList.EnumerateArray())
            {
                var assetName = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                var assetUrl = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
                var size = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var bytes) ? bytes : 0;

                if (assetName.Length > 0 && assetUrl.Length > 0)
                    assets.Add(new ReleaseAsset(assetName, assetUrl, size));
            }
        }

        return new ReleaseInfo(tag, name, body, published, assets);
    }

    /// <summary>The text of the repo README, or null when it has none.</summary>
    public static async Task<string?> GetReadmeAsync(RepoLink link, CancellationToken token = default)
    {
        using var response = await Net.SendAsync(Http, $"https://api.github.com/repos/{link.Slug}/readme",
            HttpCompletionOption.ResponseContentRead, token);

        if (!response.IsSuccessStatusCode) return null;

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var root = document.RootElement;

        if (!root.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.String)
            return null;

        var encoding = root.TryGetProperty("encoding", out var enc) ? enc.GetString() ?? "" : "";
        var raw = content.GetString() ?? "";

        if (!encoding.Equals("base64", StringComparison.OrdinalIgnoreCase)) return raw;

        try
        {
            return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(raw));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>The Windows zip of a release: a .zip file, Windows in the name when possible, the biggest one.</summary>
    public static ReleaseAsset? PickZip(ReleaseInfo release)
    {
        var zips = release.Assets
            .Where(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .Where(a => !a.Name.Contains("source", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (zips.Count == 0) return null;

        var windows = zips
            .Where(a => a.Name.Contains("win", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (windows.Count > 0) zips = windows;

        return zips.OrderByDescending(a => a.Size).First();
    }

    /// <summary>
    /// The file to install: the Windows zip when the release has one, else the biggest single exe.
    /// Checksum and text files are skipped.
    /// </summary>
    public static ReleaseAsset? PickDownload(ReleaseInfo release)
    {
        var zip = PickZip(release);
        if (zip is not null) return zip;

        var exes = release.Assets
            .Where(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            .Where(a => !a.Name.Contains("unins", StringComparison.OrdinalIgnoreCase))
            .ToList();

        return exes.Count == 0 ? null : exes.OrderByDescending(a => a.Size).First();
    }

    public static async Task DownloadAsync(ReleaseAsset asset, string path, IProgress<string> progress,
        CancellationToken token = default)
    {
        using var response = await Net.SendAsync(Http, asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? asset.Size;

        await using var source = await response.Content.ReadAsStreamAsync(token);
        await using var target = File.Create(path);

        var buffer = new byte[81920];
        long done = 0;
        var lastPercent = -5;

        int read;
        while ((read = await source.ReadAsync(buffer, token)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read), token);
            done += read;

            if (total <= 0) continue;

            var percent = (int)(done * 100 / total);
            if (percent >= lastPercent + 5)
            {
                lastPercent = percent;
                progress.Report($"Downloading {asset.Name}: {percent}% of {Megabytes(total)} MB");
            }
        }

        progress.Report($"Downloaded {asset.Name}: {Megabytes(done)} MB");
    }

    private static string Megabytes(long bytes) => (bytes / 1048576.0).ToString("0.0");
}
