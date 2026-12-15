using System.IO;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Finds the installed port that a GitHub link refers to.</summary>
public static class PortMatch
{
    public static PortEntry? Find(IEnumerable<PortEntry> ports, RepoLink link)
    {
        var repoKey = Key(link.Repo);

        foreach (var port in ports)
        {
            // 1. The port was added from a link before.
            if (!string.IsNullOrWhiteSpace(port.SourceUrl))
            {
                var stored = RepoLink.Parse(port.SourceUrl);
                if (stored is not null && string.Equals(stored.Slug, link.Slug, StringComparison.OrdinalIgnoreCase))
                    return port;
            }

            // 2. The card name or the folder name is the repo name.
            var nameKey = Key(port.Name);
            var folderKey = Key(Path.GetFileName(port.Folder));

            if (nameKey.Length > 0 && (nameKey == repoKey || folderKey == repoKey)) return port;

            // 3. One name is part of the other, for names long enough to mean something.
            if (repoKey.Length >= 4 && nameKey.Length >= 4 &&
                (nameKey.Contains(repoKey) || repoKey.Contains(nameKey)))
            {
                return port;
            }
        }

        return null;
    }

    private static string Key(string text) =>
        new(text.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
}
