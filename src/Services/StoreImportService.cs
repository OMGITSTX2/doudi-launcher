using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Turns store scan results into library games, with ids and folders that are not in use yet.</summary>
public static class StoreImportService
{
    public static List<GameEntry> CreateEntries(IEnumerable<GameEntry> existing, IEnumerable<StoreGameCandidate> candidates)
    {
        var list = new List<GameEntry>();
        var usedIds = new HashSet<string>(existing.Where(g => g is not null).Select(g => g.Id ?? ""), StringComparer.OrdinalIgnoreCase);
        var usedFolders = new HashSet<string>(
            existing.Where(g => g is not null && !string.IsNullOrWhiteSpace(g.Folder)).Select(g => g.Folder.TrimEnd('\\', '/')),
            StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in candidates.Where(c => c is not null))
        {
            var folder = (candidate.Folder ?? "").Trim().TrimEnd('\\', '/');
            if (folder.Length == 0 || !usedFolders.Add(folder)) continue;

            var name = candidate.Name ?? "";
            var baseId = PortScanner.MakeId(name);
            var id = baseId;
            var number = 2;
            while (!usedIds.Add(id)) id = baseId + "-" + number++;

            list.Add(new GameEntry
            {
                Id = id,
                Name = name,
                Folder = folder,
                Exe = candidate.Exe,
                LaunchUri = candidate.LaunchUri,
                Source = candidate.Source,
                StoreId = candidate.StoreId,
                Version = candidate.Version,
                InstallSizeBytes = candidate.InstallSizeBytes,
                Description = candidate.Description,
                Added = DateTime.Now,
                CompletionStatus = "Not Played",
                Ports = PortScanner.SeedFromRoot(folder),
            });
        }

        return list;
    }
}
