namespace DoudiLauncher.Services;

/// <summary>
/// Makes the short text about a port. It uses both sources: the GitHub repo and PortWatch VI.
/// No AI is used: every sentence comes from those two public places.
/// </summary>
public static class PortDescription
{
    public static string Build(RepoInfo repo, ReleaseInfo? release, PortWatchInfo? watch, string? readme = null)
    {
        var parts = new List<string>();

        var fromWatch = watch is null ? "" : Clean(watch.Summary);

        // The GitHub side: the repo description, then the first plain words of its README.
        var github = new List<string>();
        if (Clean(repo.Description).Length > 0) github.Add(Clean(repo.Description));

        var fromReadme = ReadmeSummary(readme);
        if (fromReadme.Length > 0 && !SameText(string.Join(' ', github), fromReadme) &&
            !SameText(fromWatch, fromReadme))
        {
            github.Add(fromReadme);
        }

        var fromGitHub = string.Join(' ', github);

        // PortWatch first: it talks about the port itself.
        if (fromWatch.Length > 0) parts.Add(EndsSentence(Capitalize(Shorten(fromWatch, 170))));

        // Then the repo text, when it says something new. It gets more room when PortWatch has no summary.
        if (fromGitHub.Length > 0 && !SameText(fromWatch, fromGitHub))
            parts.Add(EndsSentence(Capitalize(Shorten(fromGitHub, fromWatch.Length > 0 ? 120 : 260))));

        if (watch is not null)
        {
            var head = watch.Approach.Length > 0 ? watch.Approach : "Game port";
            if (watch.Target.Length > 0) head += " (" + watch.Target + ")";
            if (watch.Gpu.Length > 0) head += " for " + string.Join(" and ", watch.Gpu);
            parts.Add(EndsSentence(head));

            var progress = new List<string>();
            if (watch.Milestones.Length > 0) progress.Add(watch.Milestones);
            if (watch.Fps is { } fps) progress.Add("about " + fps.ToString("0.#") + " fps");
            if (progress.Count > 0) parts.Add(EndsSentence("PortWatch lists " + string.Join(", ", progress)));
        }

        // The latest release comes from the repo.
        if (release is not null)
        {
            var tag = release.Tag.Length > 0 ? release.Tag : release.Name;
            var date = release.PublishedAt is { } when ? " (" + when.ToString("MMM yyyy") + ")" : "";
            if (tag.Length > 0) parts.Add(EndsSentence("Latest release " + tag + date));
        }

        return string.Join(" ", parts);
    }

    /// <summary>
    /// The first plain sentences of a README. Markdown marks, badges, headings, links and
    /// code are left out, so the text reads like normal words.
    /// </summary>
    private static string ReadmeSummary(string? readme)
    {
        if (string.IsNullOrWhiteSpace(readme)) return "";

        var lines = readme.Replace("\r", "").Split('\n');
        var text = new List<string>();

        foreach (var line in lines)
        {
            var value = line.Trim();

            if (value.Length == 0) continue;
            if (value.StartsWith('#') || value.StartsWith('!') || value.StartsWith('<') ||
                value.StartsWith("```") || value.StartsWith("---") || value.StartsWith("===") ||
                value.StartsWith("|") || value.StartsWith(">") || value.StartsWith("[!") ||
                value.StartsWith("<img") || value.StartsWith("<a ") || value.StartsWith("<p"))
            {
                continue;
            }

            value = RemoveMarkdown(value);
            if (value.Length < 20) continue;

            text.Add(value);
            if (string.Join(' ', text).Length >= 240) break;
        }

        if (text.Count == 0) return "";

        var joined = Clean(string.Join(' ', text));

        // Stop after whole sentences.
        var cut = 0;
        for (var i = 0; i < joined.Length; i++)
        {
            if (joined[i] is '.' or '!' or '?')
            {
                cut = i + 1;
                if (cut >= 120 || cut >= joined.Length) break;
            }
        }

        return cut == 0 ? joined : joined[..cut];
    }

    /// <summary>Removes links, images, stars, code marks and list marks from a line.</summary>
    private static string RemoveMarkdown(string line)
    {
        var value = line.TrimStart('-', '*', '+', ' ', '\t');

        // [text](url) -> text, and ![alt](url) is dropped by the checks above.
        value = System.Text.RegularExpressions.Regex.Replace(value, @"\[([^\]]*)\]\([^)]*\)", "$1");
        value = System.Text.RegularExpressions.Regex.Replace(value, @"<[^>]+>", "");
        value = value.Replace("**", "").Replace("__", "").Replace("`", "").Replace("~~", "");

        return Clean(value);
    }

    /// <summary>Cuts a long text at a word, so the banner stays short.</summary>
    private static string Shorten(string text, int max)
    {
        if (text.Length <= max) return text;

        var cut = text.LastIndexOf(' ', Math.Min(max, text.Length - 1));
        if (cut < max / 2) cut = max;

        // Drop a word that cannot end a sentence, such as "and" or "with".
        var words = text[..cut].TrimEnd(' ', ',', ';', ':', '.', '-').Split(' ').ToList();
        var weak = new[] { "and", "or", "but", "with", "for", "in", "on", "to", "of", "the", "a", "an", "by", "&", "plus" };

        while (words.Count > 3 && weak.Contains(words[^1].TrimEnd(',', ';', ':')))
            words.RemoveAt(words.Count - 1);

        return string.Join(' ', words).TrimEnd(' ', ',', ';', ':', '.', '-') + ".";
    }

    /// <summary>True when one text already covers the other, so the second one adds nothing.</summary>
    private static bool SameText(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return false;

        var first = a.ToLowerInvariant();
        var second = b.ToLowerInvariant();

        if (first.Contains(second) || second.Contains(first)) return true;

        // Compare the words that carry meaning.
        var small = new HashSet<string>
        {
            "the", "a", "an", "and", "or", "for", "of", "to", "in", "on", "with", "is", "it",
            "this", "that", "its", "as", "by", "from", "at", "be", "are",
        };

        var wordsA = Words(first).Where(w => !small.Contains(w)).ToHashSet();
        var wordsB = Words(second).Where(w => !small.Contains(w)).ToHashSet();

        if (wordsA.Count == 0 || wordsB.Count == 0) return false;

        var shared = wordsA.Intersect(wordsB).Count();
        return shared / (double)Math.Min(wordsA.Count, wordsB.Count) >= 0.7;
    }

    private static IEnumerable<string> Words(string text) =>
        text.Split(new[] { ' ', ',', '.', ';', ':', '(', ')', '/', '-', '!', '?' }, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Collapses line breaks and spaces into single spaces.</summary>
    private static string Clean(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim();

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string EndsSentence(string text) =>
        text.Length == 0 || text[^1] is '.' or '!' or '?' ? text : text + ".";
}
