using System.IO;

namespace DoudiLauncher.Services;

/// <summary>Measures the size of a game folder without following links or stopping on one locked file.</summary>
public static class FolderSizeService
{
    public static Task<long?> MeasureAsync(string folder, CancellationToken token = default) =>
        Task.Run(() => Measure(folder, token), token);

    /// <summary>Returns the total bytes in the folder, or null when the folder does not exist.</summary>
    public static long? Measure(string folder, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return null;

        long total = 0;
        var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var stack = new Stack<string>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            var dir = stack.Pop();

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(dir);
            }
            catch (Exception)
            {
                files = Array.Empty<string>();
            }

            foreach (var file in files)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch (Exception)
                {
                    // A file that vanished or is locked is skipped.
                }
            }

            IEnumerable<string> subs;
            try
            {
                subs = Directory.EnumerateDirectories(dir);
            }
            catch (Exception)
            {
                subs = Array.Empty<string>();
            }

            foreach (var sub in subs)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var info = new DirectoryInfo(sub);
                    if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;

                    // The launcher's own folder can live inside a game folder in the default layout.
                    if (dir.Equals(root, StringComparison.OrdinalIgnoreCase) &&
                        info.Name.Equals("Launcher", StringComparison.OrdinalIgnoreCase)) continue;

                    stack.Push(sub);
                }
                catch (Exception)
                {
                    // An unreadable folder is skipped.
                }
            }
        }

        return total;
    }
}
