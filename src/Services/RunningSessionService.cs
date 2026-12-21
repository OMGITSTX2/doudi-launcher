using System.Diagnostics;
using System.IO;
using System.Text.Json;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>One game that was running when the launcher last saved its state.</summary>
public sealed class RunningSession
{
    public string GameId { get; set; } = "";

    /// <summary>The game process id, or 0 when the game started through a store URI and no process is known yet.</summary>
    public int ProcessId { get; set; }

    /// <summary>UTC ticks of the process start time, so a reused process id is not taken for the game.</summary>
    public long ProcessStartUtcTicks { get; set; }

    public DateTime StartUtc { get; set; }

    /// <summary>The last moment the launcher counted this session.</summary>
    public DateTime LastSeenUtc { get; set; }

    /// <summary>Seconds counted in this session so far.</summary>
    public long SessionSeconds { get; set; }

    /// <summary>True when the game started through a store URI and no process is known yet.</summary>
    public bool External { get; set; }
}

public enum RecoveryKind
{
    /// <summary>The game still runs: watch it again and keep counting.</summary>
    Resume,

    /// <summary>The game ended while the launcher was away: close the session at the last seen moment.</summary>
    Finish,

    /// <summary>The game is no longer in the library.</summary>
    Drop,
}

public sealed record RunningRecovery(RunningSession Session, GameEntry? Game, RecoveryKind Kind);

/// <summary>
/// Saves which games are running, so play time keeps going across a launcher close,
/// restart or crash. On start the launcher resumes a game that still runs and closes
/// the session of a game that ended while the launcher was away.
/// </summary>
public static class RunningSessionService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static string StatePath => Path.Combine(AppPaths.DataDir, "running-sessions.json");

    public static List<RunningSession> Load()
    {
        try
        {
            if (!File.Exists(StatePath)) return new List<RunningSession>();
            var text = File.ReadAllText(StatePath);
            if (string.IsNullOrWhiteSpace(text)) return new List<RunningSession>();
            var list = JsonSerializer.Deserialize<List<RunningSession>>(text, Options) ?? new List<RunningSession>();
            list.RemoveAll(s => s is null || string.IsNullOrWhiteSpace(s.GameId));
            return list;
        }
        catch (Exception ex)
        {
            App.Log(ex, "running sessions: read failed");
            return new List<RunningSession>();
        }
    }

    public static void Save(IEnumerable<RunningSession> sessions)
    {
        try
        {
            AppPaths.EnsureDirs();
            var list = (sessions ?? Array.Empty<RunningSession>())
                .Where(s => s is not null && !string.IsNullOrWhiteSpace(s.GameId))
                .ToList();

            if (list.Count == 0)
            {
                if (File.Exists(StatePath)) File.Delete(StatePath);
                return;
            }

            File.WriteAllText(StatePath, JsonSerializer.Serialize(list, Options));
        }
        catch (Exception ex)
        {
            App.Log(ex, "running sessions: save failed");
        }
    }

    /// <summary>The start time of a process in UTC ticks, or 0 when it cannot be read.</summary>
    public static long StartTicks(Process? process)
    {
        try { return process?.StartTime.ToUniversalTime().Ticks ?? 0; }
        catch (Exception) { return 0; }
    }

    /// <summary>True when the saved process is still the same running process.</summary>
    public static bool IsStillRunning(RunningSession session)
    {
        if (session is null || session.External || session.ProcessId <= 0) return false;

        try
        {
            using var process = Process.GetProcessById(session.ProcessId);
            if (process.HasExited) return false;
            if (session.ProcessStartUtcTicks <= 0) return true;

            var ticks = process.StartTime.ToUniversalTime().Ticks;
            return Math.Abs(ticks - session.ProcessStartUtcTicks) < TimeSpan.TicksPerSecond;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>What to do with each saved session when the launcher starts again.</summary>
    public static List<RunningRecovery> PlanRecovery(IReadOnlyList<RunningSession> saved, IEnumerable<GameEntry> games,
        Func<RunningSession, bool> stillRunning)
    {
        var result = new List<RunningRecovery>();
        var byId = new Dictionary<string, GameEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games ?? Array.Empty<GameEntry>())
        {
            if (game is null || string.IsNullOrWhiteSpace(game.Id)) continue;
            if (!byId.ContainsKey(game.Id)) byId[game.Id] = game;
        }

        foreach (var session in saved ?? Array.Empty<RunningSession>())
        {
            if (session is null || string.IsNullOrWhiteSpace(session.GameId)) continue;

            if (!byId.TryGetValue(session.GameId, out var game))
            {
                result.Add(new RunningRecovery(session, null, RecoveryKind.Drop));
                continue;
            }

            var alive = false;
            try { alive = stillRunning is not null && stillRunning(session); }
            catch (Exception) { alive = false; }

            result.Add(new RunningRecovery(session, game, alive ? RecoveryKind.Resume : RecoveryKind.Finish));
        }

        return result;
    }

    /// <summary>
    /// The first running process whose exe is inside a folder and that started after a
    /// moment. Null when none is found. Used for store links that start a game through
    /// another program, so the game can still be watched.
    /// </summary>
    public static Process? FindProcessInFolder(string folder, DateTime notBeforeUtc, int ignorePid)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;

        string root;
        try
        {
            root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }
        catch (Exception)
        {
            return null;
        }

        foreach (var process in Process.GetProcesses())
        {
            var keep = false;
            try
            {
                if (process.Id == ignorePid || process.HasExited) continue;

                if (notBeforeUtc > DateTime.MinValue &&
                    process.StartTime.ToUniversalTime() < notBeforeUtc.AddSeconds(-2))
                    continue;

                var file = process.MainModule?.FileName ?? "";
                if (file.Length > 0 && Path.GetFullPath(file).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    keep = true;
                    return process;
                }
            }
            catch (Exception)
            {
                // System and protected processes cannot be read.
            }
            finally
            {
                if (!keep) process.Dispose();
            }
        }

        return null;
    }
}
