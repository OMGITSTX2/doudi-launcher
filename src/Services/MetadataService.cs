using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>
/// Looks up game information and pictures. Steam's public store API needs no key. IGDB needs
/// a client id and secret, set by the user in Settings. The app ships no metadata and no pictures.
/// </summary>
public static class MetadataService
{
    private static readonly HttpClient Http = Net.Create(TimeSpan.FromSeconds(45));
    private static string _igdbToken = "";
    private static DateTime _igdbTokenExpires = DateTime.MinValue;
    private static string _igdbTokenKey = "";

    public static async Task<List<MetadataResult>> SearchAsync(string provider, string query,
        AppSettings settings, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return new List<MetadataResult>();

        if (provider.Equals("IGDB", StringComparison.OrdinalIgnoreCase))
            return await SearchIgdbAsync(query, settings, token);

        return await SearchSteamAsync(query, token);
    }

    public static async Task<MetadataResult?> GetDetailsAsync(string provider, MetadataResult result,
        AppSettings settings, CancellationToken token = default)
    {
        if (provider.Equals("IGDB", StringComparison.OrdinalIgnoreCase)) return result;
        return await GetSteamDetailsAsync(result.Id, token);
    }

    // ---------------------------------------------------------------- Steam

    private static async Task<List<MetadataResult>> SearchSteamAsync(string query, CancellationToken token)
    {
        var url = "https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(query) +
                  "&l=english&cc=us";

        using var response = await Net.SendAsync(Http, url, HttpCompletionOption.ResponseContentRead, token);
        response.EnsureSuccessStatusCode();

        return ParseSteamSearch(await response.Content.ReadAsStringAsync(token));
    }

    /// <summary>Reads the JSON of the Steam store search into results. Kept pure for the console test.</summary>
    public static List<MetadataResult> ParseSteamSearch(string json)
    {
        var results = new List<MetadataResult>();

        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            return results;

        foreach (var item in items.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var idValue) && idValue.TryGetInt64(out var number)
                ? number.ToString()
                : "";
            var name = item.TryGetProperty("name", out var nameValue) ? nameValue.GetString() ?? "" : "";
            if (id.Length == 0 || name.Length == 0) continue;

            var tiny = item.TryGetProperty("tiny_image", out var image) ? image.GetString() ?? "" : "";

            results.Add(new MetadataResult
            {
                Source = "Steam Store",
                Id = id,
                Name = name,
                CoverUrl = tiny,
            });
        }

        return results;
    }

    private static async Task<MetadataResult?> GetSteamDetailsAsync(string appId, CancellationToken token)
    {
        var url = "https://store.steampowered.com/api/appdetails?appids=" + Uri.EscapeDataString(appId) +
                  "&l=english&cc=us";

        using var response = await Net.SendAsync(Http, url, HttpCompletionOption.ResponseContentRead, token);
        response.EnsureSuccessStatusCode();

        return ParseSteamDetails(appId, await response.Content.ReadAsStringAsync(token));
    }

    /// <summary>Reads the JSON of one Steam app into the game details. Kept pure for the console test.</summary>
    public static MetadataResult? ParseSteamDetails(string appId, string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty(appId, out var app)) return null;
        if (!app.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.True) return null;
        if (!app.TryGetProperty("data", out var data)) return null;

        var result = new MetadataResult
        {
            Source = "Steam Store",
            Id = appId,
            Name = Str(data, "name"),
            Description = CleanHtml(Str(data, "detailed_description").Length > 0
                ? Str(data, "detailed_description")
                : Str(data, "short_description")),
            ReleaseDate = data.TryGetProperty("release_date", out var release) ? Str(release, "date") : "",
            Website = Str(data, "website"),
            BackgroundUrl = Str(data, "background_raw").Length > 0
                ? Str(data, "background_raw")
                : Str(data, "background"),
            CoverUrl = Str(data, "capsule_imagev5").Length > 0
                ? Str(data, "capsule_imagev5")
                : Str(data, "capsule_image").Length > 0
                    ? Str(data, "capsule_image")
                    : Str(data, "header_image"),
        };

        if (data.TryGetProperty("header_image", out var header) && result.BackgroundUrl.Length == 0)
            result.BackgroundUrl = header.GetString() ?? "";

        if (data.TryGetProperty("genres", out var genres) && genres.ValueKind == JsonValueKind.Array)
            result.Genres = genres.EnumerateArray().Select(g => Str(g, "description")).Where(s => s.Length > 0).Distinct().ToList();

        if (data.TryGetProperty("developers", out var developers) && developers.ValueKind == JsonValueKind.Array)
            result.Developers = developers.EnumerateArray().Select(x => x.GetString() ?? "").Where(s => s.Length > 0).ToList();

        if (data.TryGetProperty("publishers", out var publishers) && publishers.ValueKind == JsonValueKind.Array)
            result.Publishers = publishers.EnumerateArray().Select(x => x.GetString() ?? "").Where(s => s.Length > 0).ToList();

        if (data.TryGetProperty("platforms", out var platforms) && platforms.ValueKind == JsonValueKind.Object)
        {
            if (platforms.TryGetProperty("windows", out var win) && win.ValueKind == JsonValueKind.True) result.Platforms.Add("PC (Windows)");
            if (platforms.TryGetProperty("mac", out var mac) && mac.ValueKind == JsonValueKind.True) result.Platforms.Add("macOS");
            if (platforms.TryGetProperty("linux", out var linux) && linux.ValueKind == JsonValueKind.True) result.Platforms.Add("Linux");
        }

        if (data.TryGetProperty("categories", out var categories) && categories.ValueKind == JsonValueKind.Array)
        {
            result.Tags = categories.EnumerateArray()
                .Select(c => Str(c, "description"))
                .Where(s => s.Length > 0 && s != "Single-player" && s != "Steam Achievements" && s != "Steam Cloud")
                .Distinct()
                .Take(12)
                .ToList();
        }

        if (data.TryGetProperty("metacritic", out var metacritic) && metacritic.ValueKind == JsonValueKind.Object &&
            metacritic.TryGetProperty("score", out var score) && score.TryGetInt32(out var critic))
        {
            result.CriticScore = critic;
        }

        return result;
    }

    // ---------------------------------------------------------------- IGDB

    private static async Task<List<MetadataResult>> SearchIgdbAsync(string query, AppSettings settings,
        CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(settings.IgdbClientId) || string.IsNullOrWhiteSpace(settings.IgdbClientSecret))
            throw new InvalidOperationException("Add the IGDB client id and secret in Settings first. Steam Store needs no key.");

        var accessToken = await GetIgdbTokenAsync(settings, token);

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.igdb.com/v4/games");
        request.Headers.Add("Client-ID", settings.IgdbClientId.Trim());
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var safeQuery = query.Replace("\"", "").Replace("\n", " ");
        var body = "search \"" + safeQuery + "\"; " +
                   "fields name,summary,storyline,first_release_date,genres.name,developers.name," +
                   "publishers.name,platforms.name,cover.url,artworks.url,websites.url,websites.category," +
                   "aggregated_rating,rating,tags.name; limit 12;";
        request.Content = new StringContent(body, Encoding.UTF8, "text/plain");

        using var response = await SendWithRetryAsync(request, token);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new InvalidOperationException("IGDB refused the client id or secret. Check them in Settings.");
        response.EnsureSuccessStatusCode();

        return ParseIgdb(await response.Content.ReadAsStringAsync(token));
    }

    /// <summary>Reads the JSON array from an IGDB games query. Kept pure for the console test.</summary>
    public static List<MetadataResult> ParseIgdb(string json)
    {
        var results = new List<MetadataResult>();

        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) return results;

        foreach (var item in document.RootElement.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var idValue) && idValue.TryGetInt32(out var number) ? number.ToString() : "";
            var name = Str(item, "name");
            if (name.Length == 0) continue;

            var result = new MetadataResult
            {
                Source = "IGDB",
                Id = id,
                Name = name,
                Description = CleanHtml(Str(item, "summary").Length > 0 ? Str(item, "summary") : Str(item, "storyline")),
            };

            if (item.TryGetProperty("first_release_date", out var release) && release.TryGetInt64(out var unix))
            {
                try
                {
                    result.ReleaseDate = DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime.ToString("yyyy-MM-dd");
                }
                catch (Exception)
                {
                    // A bad date value is skipped.
                }
            }

            result.Genres = Names(item, "genres");
            result.Developers = Names(item, "developers");
            result.Publishers = Names(item, "publishers");
            result.Platforms = Names(item, "platforms");
            result.Tags = Names(item, "tags");

            if (item.TryGetProperty("cover", out var cover) && cover.ValueKind == JsonValueKind.Object)
                result.CoverUrl = IgdbImage(Str(cover, "url"), "t_cover_big");

            if (item.TryGetProperty("artworks", out var artworks) && artworks.ValueKind == JsonValueKind.Array)
            {
                var first = artworks.EnumerateArray().FirstOrDefault(a => a.ValueKind == JsonValueKind.Object);
                if (first.ValueKind == JsonValueKind.Object)
                    result.BackgroundUrl = IgdbImage(Str(first, "url"), "t_1080p");
            }

            if (result.BackgroundUrl.Length == 0 && item.TryGetProperty("screenshots", out var screenshots) &&
                screenshots.ValueKind == JsonValueKind.Array)
            {
                var first = screenshots.EnumerateArray().FirstOrDefault(s => s.ValueKind == JsonValueKind.Object);
                if (first.ValueKind == JsonValueKind.Object)
                    result.BackgroundUrl = IgdbImage(Str(first, "url"), "t_1080p");
            }

            if (item.TryGetProperty("websites", out var websites) && websites.ValueKind == JsonValueKind.Array)
            {
                string? fallback = null;
                foreach (var site in websites.EnumerateArray())
                {
                    var url = Str(site, "url");
                    if (url.Length == 0) continue;
                    var category = site.TryGetProperty("category", out var cat) && cat.TryGetInt32(out var c) ? c : 0;
                    if (category == 1) { result.Website = url; break; }
                    fallback ??= url;
                }

                if (result.Website.Length == 0 && fallback is not null) result.Website = fallback;
            }

            if (item.TryGetProperty("aggregated_rating", out var critic) && critic.TryGetDouble(out var criticScore))
                result.CriticScore = (int)Math.Round(Math.Clamp(criticScore, 0, 100));

            if (item.TryGetProperty("rating", out var rating) && rating.TryGetDouble(out var communityScore))
                result.CommunityScore = (int)Math.Round(Math.Clamp(communityScore, 0, 100));

            results.Add(result);
        }

        return results;
    }

    private static async Task<string> GetIgdbTokenAsync(AppSettings settings, CancellationToken token)
    {
        var id = settings.IgdbClientId.Trim();
        var secret = settings.IgdbClientSecret.Trim();
        var key = id + "|" + secret;

        if (_igdbToken.Length > 0 && _igdbTokenKey == key && _igdbTokenExpires > DateTime.UtcNow.AddMinutes(2))
            return _igdbToken;

        var url = "https://id.twitch.tv/oauth2/token?client_id=" + Uri.EscapeDataString(id) +
                  "&client_secret=" + Uri.EscapeDataString(secret) + "&grant_type=client_credentials";

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        using var response = await SendWithRetryAsync(request, token);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Could not sign in to IGDB. Check the client id and secret in Settings.");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var access = Str(document.RootElement, "access_token");
        var seconds = document.RootElement.TryGetProperty("expires_in", out var exp) && exp.TryGetInt64(out var value) ? value : 3600;
        if (access.Length == 0) throw new InvalidOperationException("IGDB did not return a token.");

        _igdbToken = access;
        _igdbTokenKey = key;
        _igdbTokenExpires = DateTime.UtcNow.AddSeconds(seconds);
        return access;
    }

    private static async Task<HttpResponseMessage> SendWithRetryAsync(HttpRequestMessage request, CancellationToken token)
    {
        // A request body can only be read once; clone it for the second try.
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(token);
        var method = request.Method;
        var uri = request.RequestUri;

        for (var attempt = 1; ; attempt++)
        {
            using var copy = new HttpRequestMessage(method, uri);
            foreach (var header in request.Headers) copy.Headers.TryAddWithoutValidation(header.Key, header.Value);
            if (request.Content is not null)
            {
                copy.Content = new StringContent(body, Encoding.UTF8, "text/plain");
            }

            try
            {
                return await Http.SendAsync(copy, HttpCompletionOption.ResponseContentRead, token);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException && attempt == 1)
            {
                await Task.Delay(500, token);
            }
        }
    }

    private static string IgdbImage(string url, string size)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        if (url.StartsWith("//")) url = "https:" + url;
        if (url.Contains("/t_thumb/")) url = url.Replace("/t_thumb/", "/" + size + "/");
        else if (url.Contains("/t_cover_small/")) url = url.Replace("/t_cover_small/", "/" + size + "/");
        return url;
    }

    private static List<string> Names(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
            return new List<string>();

        return value.EnumerateArray()
            .Select(x => x.ValueKind == JsonValueKind.Object ? Str(x, "name") : "")
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string Str(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)) return "";
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.ToString(),
            _ => "",
        };
    }

    private static string CleanHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";

        var text = Regex.Replace(html, @"<\s*br\s*/?\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</\s*(p|div|li|h[1-6])\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"<\s*li[^>]*>", "• ", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"<[^>]+>", "");
        text = WebUtility.HtmlDecode(text);
        text = Regex.Replace(text, @"[ \t]+", " ");
        text = Regex.Replace(text, @"\n{3,}", "\n\n");
        return text.Trim();
    }

    // ---------------------------------------------------------------- apply

    /// <summary>
    /// Applies a metadata result to a game and optionally downloads its pictures.
    /// When onlyEmpty is true, fields that already have a value are kept.
    /// </summary>
    public static async Task<bool> ApplyAsync(GameEntry game, MetadataResult result, bool downloadArt,
        CancellationToken token = default, bool onlyEmpty = false)
    {
        // Download the pictures first. The game is changed only at the end, so closing the
        // metadata window during a download leaves the game untouched.
        string? coverPath = null;
        string? backgroundPath = null;
        var downloaded = false;

        var hasArt = downloadArt && AppPaths.ArtDirFor(game.Id) is { } existing &&
                     Directory.Exists(existing) && Directory.GetFiles(existing).Length > 0;
        if (onlyEmpty && (hasArt || !string.IsNullOrWhiteSpace(game.ArtPath) || !string.IsNullOrWhiteSpace(game.CoverPath)))
            downloadArt = false;

        if (downloadArt)
        {
            AppPaths.EnsureDirs();
            var folder = AppPaths.ArtDirFor(game.Id);
            Directory.CreateDirectory(folder);

            if (!string.IsNullOrWhiteSpace(result.CoverUrl))
            {
                try
                {
                    coverPath = await DownloadImageAsync(result.CoverUrl, Path.Combine(folder, "metadata-cover.jpg"), token);
                    if (coverPath is not null) downloaded = true;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Log(ex, "metadata: cover download failed");
                }
            }

            if (!string.IsNullOrWhiteSpace(result.BackgroundUrl))
            {
                try
                {
                    backgroundPath = await DownloadImageAsync(result.BackgroundUrl, Path.Combine(folder, "metadata-background.jpg"), token);
                    if (backgroundPath is not null) downloaded = true;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Log(ex, "metadata: background download failed");
                }
            }
        }

        token.ThrowIfCancellationRequested();

        if (!string.IsNullOrWhiteSpace(result.Name) && (!onlyEmpty || string.IsNullOrWhiteSpace(game.Name))) game.Name = result.Name.Trim();
        if (!string.IsNullOrWhiteSpace(result.Description) && (!onlyEmpty || string.IsNullOrWhiteSpace(game.Description))) game.Description = result.Description.Trim();
        if (result.Genres.Count > 0 && (!onlyEmpty || game.Genres.Count == 0)) game.Genres = result.Genres.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (result.Developers.Count > 0 && (!onlyEmpty || game.Developers.Count == 0)) game.Developers = result.Developers.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (result.Publishers.Count > 0 && (!onlyEmpty || game.Publishers.Count == 0)) game.Publishers = result.Publishers.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (result.Platforms.Count > 0 && (!onlyEmpty || game.Platforms.Count == 0)) game.Platforms = result.Platforms.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (result.Tags.Count > 0 && (!onlyEmpty || game.Tags.Count == 0)) game.Tags = result.Tags.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (!string.IsNullOrWhiteSpace(result.ReleaseDate) && (!onlyEmpty || string.IsNullOrWhiteSpace(game.ReleaseDate))) game.ReleaseDate = result.ReleaseDate.Trim();
        if (result.CriticScore is not null && (!onlyEmpty || game.CriticScore is null)) game.CriticScore = result.CriticScore;
        if (result.CommunityScore is not null && (!onlyEmpty || game.CommunityScore is null)) game.CommunityScore = result.CommunityScore;

        if (!string.IsNullOrWhiteSpace(result.Website))
        {
            var exists = game.Links.Any(l => string.Equals(l.Url, result.Website, StringComparison.OrdinalIgnoreCase));
            if (!exists) game.Links.Add(new LinkEntry { Name = "Website", Url = result.Website });
        }

        if (coverPath is not null) game.CoverPath = coverPath;
        if (backgroundPath is not null) game.ArtPath = backgroundPath;
        game.Modified = DateTime.Now;
        return downloaded;
    }

    private static async Task<string?> DownloadImageAsync(string url, string path, CancellationToken token)
    {
        using var response = await Net.SendAsync(Http, url, HttpCompletionOption.ResponseContentRead, token);
        response.EnsureSuccessStatusCode();

        var bytes = await response.Content.ReadAsByteArrayAsync(token);
        if (bytes.Length < 100) return null;

        var mediaType = response.Content.Headers.ContentType?.MediaType ?? "";

        if (mediaType.Contains("png", StringComparison.OrdinalIgnoreCase))
        {
            path = Path.ChangeExtension(path, ".png");
        }
        else if (mediaType.Contains("webp", StringComparison.OrdinalIgnoreCase))
        {
            // WPF on Windows may not decode WebP without an extra codec. Keep the bytes with a webp name.
            path = Path.ChangeExtension(path, ".webp");
        }
        else if (mediaType.Contains("jpeg", StringComparison.OrdinalIgnoreCase) ||
                 mediaType.Contains("jpg", StringComparison.OrdinalIgnoreCase))
        {
            path = Path.ChangeExtension(path, ".jpg");
        }

        // Check that the picture can be decoded before it becomes the game's picture.
        try
        {
            using var stream = new MemoryStream(bytes);
            var bitmap = new System.Windows.Media.Imaging.BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
        }
        catch (Exception)
        {
            return null;
        }

        await File.WriteAllBytesAsync(path, bytes, token);
        return path;
    }
}
