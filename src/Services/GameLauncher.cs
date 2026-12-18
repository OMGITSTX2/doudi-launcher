using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>The result of a start request: a running process, or a store URI that the shell opened.</summary>
public sealed record LaunchOutcome(Process? Process, bool UsedUri, string Target);

/// <summary>Builds the start command for a game, with an emulator, arguments, admin rights or a store URI.</summary>
public static class GameLauncher
{
    public static bool IsUacCanceled(Exception ex) => ex is Win32Exception { NativeErrorCode: 1223 };

    public static LaunchOutcome Start(GameEntry game, IEnumerable<EmulatorEntry> emulators, bool forceAdmin = false,
        LaunchProfileEntry? profile = null)
    {
        var admin = forceAdmin || game.RunAsAdmin || profile?.RunAsAdmin == true;

        var emulator = EmulatorCatalog.Find(emulators, game.EmulatorId);

        if (emulator is not null)
        {
            if (string.IsNullOrWhiteSpace(emulator.Executable) || !File.Exists(emulator.Executable))
                throw new FileNotFoundException("The emulator exe is not set or does not exist. Set it in Emulators...", emulator.Executable);

            if (string.IsNullOrWhiteSpace(game.ImagePath) || !File.Exists(game.ImagePath))
                throw new FileNotFoundException("The game image file does not exist.", game.ImagePath);

            var emuArgs = Expand(emulator.Arguments, game, emulator);
            var extra = Expand(profile is not null ? profile.Arguments : game.Arguments, game, emulator);
            if (!string.IsNullOrWhiteSpace(extra))
                emuArgs = emuArgs.Length > 0 ? emuArgs + " " + extra : extra;

            var psi = new ProcessStartInfo
            {
                FileName = emulator.Executable,
                Arguments = emuArgs,
                WorkingDirectory = Path.GetDirectoryName(emulator.Executable) ?? game.Folder,
                UseShellExecute = true,
            };

            if (admin) psi.Verb = "runas";

            var process = Process.Start(psi);
            if (process is null) throw new InvalidOperationException("The emulator did not start.");
            return new LaunchOutcome(process, false, Path.GetFileName(emulator.Executable));
        }

        if (!string.IsNullOrWhiteSpace(game.Exe) && File.Exists(game.Exe))
        {
            var args = Expand(profile is not null ? profile.Arguments : game.Arguments, game, null);
            var wantedWorking = profile is not null && !string.IsNullOrWhiteSpace(profile.WorkingDirectory)
                ? profile.WorkingDirectory
                : game.WorkingDirectory;
            var working = !string.IsNullOrWhiteSpace(wantedWorking) && Directory.Exists(wantedWorking)
                ? wantedWorking
                : Path.GetDirectoryName(game.Exe) ?? game.Folder;

            var psi = new ProcessStartInfo
            {
                FileName = game.Exe,
                Arguments = args,
                WorkingDirectory = working,
                UseShellExecute = true,
            };

            if (admin) psi.Verb = "runas";

            var process = Process.Start(psi);
            if (process is null) throw new InvalidOperationException("The game did not start.");
            return new LaunchOutcome(process, false, Path.GetFileName(game.Exe));
        }

        if (!string.IsNullOrWhiteSpace(game.LaunchUri))
        {
            var psi = new ProcessStartInfo
            {
                FileName = game.LaunchUri,
                UseShellExecute = true,
            };

            Process.Start(psi);
            return new LaunchOutcome(null, true, game.SourceDisplay);
        }

        throw new FileNotFoundException("The game exe is not picked yet.", game.Exe);
    }

    public static void RunInstaller(GameEntry game, bool uninstall, bool admin = true)
    {
        var path = uninstall ? game.UninstallerPath : game.InstallerPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

        var psi = new ProcessStartInfo
        {
            FileName = path,
            WorkingDirectory = Path.GetDirectoryName(path) ?? game.Folder,
            UseShellExecute = true,
        };

        if (admin) psi.Verb = "runas";
        Process.Start(psi);
    }

    private static string Expand(string? text, GameEntry game, EmulatorEntry? emulator)
    {
        if (string.IsNullOrEmpty(text)) return "";

        return text
            .Replace("{ImagePath}", game.ImagePath, StringComparison.OrdinalIgnoreCase)
            .Replace("{GamePath}", game.Exe, StringComparison.OrdinalIgnoreCase)
            .Replace("{GameFolder}", game.Folder, StringComparison.OrdinalIgnoreCase)
            .Replace("{GameName}", game.Name, StringComparison.OrdinalIgnoreCase)
            .Replace("{EmulatorDir}", emulator is null ? "" : Path.GetDirectoryName(emulator.Executable) ?? "", StringComparison.OrdinalIgnoreCase)
            .Replace("{Name}", game.Name, StringComparison.OrdinalIgnoreCase);
    }
}
