using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DoudiLauncher.Services;

/// <summary>Lowers the launcher's own resource use while a game or port runs.</summary>
public static class PerformanceService
{
    /// <summary>True when the launcher should run in low-impact game mode.</summary>
    public static bool ShouldUseGameMode(bool enabled, int runningGames, int runningPorts) =>
        enabled && (runningGames > 0 || runningPorts > 0);

    /// <summary>Below normal priority lets the running game keep the CPU.</summary>
    public static ProcessPriorityClass PriorityFor(bool gameMode) =>
        gameMode ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal;

    /// <summary>Zero stops the tick timer. Five seconds when hidden or inactive, one second when visible and active.</summary>
    public static TimeSpan TickInterval(bool windowActive, bool running)
    {
        if (!running) return TimeSpan.Zero;
        return windowActive ? TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(5);
    }

    public static void SetGameMode(bool gameMode)
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            process.PriorityClass = PriorityFor(gameMode);
        }
        catch (Exception ex)
        {
            App.Log(ex, "performance: could not change priority");
        }

        if (gameMode) TrimWorkingSet();
    }

    /// <summary>Frees unused pages of the launcher so the game has more RAM.</summary>
    public static void TrimWorkingSet()
    {
        try
        {
            EmptyWorkingSet(GetCurrentProcess());
        }
        catch (Exception)
        {
            // Memory trimming is optional. The game still runs fine without it.
        }
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr process);
}
