using System.Diagnostics;
using System.IO;
using System.Text;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Runs game scripts and custom actions. Placeholders: {GamePath}, {GameFolder}, {ImagePath}, {Name}.</summary>
public static class ScriptRunner
{
    public static string Expand(string? text, GameEntry game)
    {
        if (string.IsNullOrEmpty(text)) return "";

        return text
            .Replace("{GamePath}", game.Exe, StringComparison.OrdinalIgnoreCase)
            .Replace("{Exe}", game.Exe, StringComparison.OrdinalIgnoreCase)
            .Replace("{GameFolder}", game.Folder, StringComparison.OrdinalIgnoreCase)
            .Replace("{ImagePath}", game.ImagePath, StringComparison.OrdinalIgnoreCase)
            .Replace("{Name}", game.Name, StringComparison.OrdinalIgnoreCase)
            .Replace("{GameName}", game.Name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Runs a pre-launch or post-exit script. Wait is used for pre-launch scripts.</summary>
    public static bool RunGameScript(string? script, GameEntry game, bool wait)
    {
        if (string.IsNullOrWhiteSpace(script)) return true;

        var text = Expand(script, game).Trim();

        // A path to a script file can be given instead of script text.
        if (!text.Contains('\n') && File.Exists(text)) return RunFile(text, "", game, wait, admin: false);

        var temp = Path.Combine(Path.GetTempPath(), "doudi-script-" + Guid.NewGuid().ToString("N") + ".ps1");

        try
        {
            File.WriteAllText(temp, BuildHeader(game) + Environment.NewLine + text, Encoding.UTF8);
            return RunFile(temp, "", game, wait, admin: false, deleteAfter: true);
        }
        catch (Exception ex)
        {
            App.Log(ex, "script: could not run pre/post script");
            TryDelete(temp);
            return false;
        }
    }

    public static bool RunAction(GameActionEntry action, GameEntry game)
    {
        var type = (action.Type ?? "Program").Trim();
        var path = Expand(action.Path, game).Trim();
        var args = Expand(action.Arguments, game).Trim();
        var working = Expand(action.WorkingDirectory, game).Trim();

        if (path.Length == 0) return false;

        try
        {
            if (type.Equals("URL", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
                return true;
            }

            if (type.Equals("Script", StringComparison.OrdinalIgnoreCase) && !File.Exists(path))
            {
                var temp = Path.Combine(Path.GetTempPath(), "doudi-action-" + Guid.NewGuid().ToString("N") + ".ps1");
                File.WriteAllText(temp, BuildHeader(game) + Environment.NewLine + path, Encoding.UTF8);
                return RunFile(temp, args, game, wait: false, action.RunAsAdmin, deleteAfter: true);
            }

            return RunFile(path, args, game, wait: false, action.RunAsAdmin, workingDir: working);
        }
        catch (Exception ex)
        {
            App.Log(ex, "action: " + action.Name);
            return false;
        }
    }

    public static bool RunFile(string path, string arguments, GameEntry game, bool wait, bool admin,
        string workingDir = "", bool deleteAfter = false)
    {
        if (!File.Exists(path)) return false;

        var extension = Path.GetExtension(path).ToLowerInvariant();
        string fileName;
        string argumentLine;

        if (extension == ".ps1")
        {
            fileName = "powershell.exe";
            argumentLine = "-NoProfile -ExecutionPolicy Bypass -File \"" + path + "\"" +
                           (arguments.Length > 0 ? " " + arguments : "");
        }
        else if (extension is ".bat" or ".cmd")
        {
            fileName = "cmd.exe";
            argumentLine = "/c \"" + path + "\"" + (arguments.Length > 0 ? " " + arguments : "");
        }
        else if (extension == ".exe")
        {
            fileName = path;
            argumentLine = arguments;
        }
        else
        {
            fileName = path;
            argumentLine = arguments;
        }

        var folder = !string.IsNullOrWhiteSpace(workingDir) && Directory.Exists(workingDir)
            ? workingDir
            : !string.IsNullOrWhiteSpace(game.Folder) && Directory.Exists(game.Folder)
                ? game.Folder
                : Path.GetDirectoryName(path) ?? "";

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = argumentLine,
            WorkingDirectory = folder,
            UseShellExecute = admin,
            CreateNoWindow = !admin,
            WindowStyle = admin ? ProcessWindowStyle.Normal : ProcessWindowStyle.Hidden,
        };

        if (admin) psi.Verb = "runas";

        psi.Environment["DOUDI_GAME_NAME"] = game.Name;
        psi.Environment["DOUDI_GAME_ID"] = game.Id;
        psi.Environment["DOUDI_GAME_PATH"] = game.Exe;
        psi.Environment["DOUDI_GAME_FOLDER"] = game.Folder;
        psi.Environment["DOUDI_GAME_IMAGE"] = game.ImagePath;

        var process = Process.Start(psi);
        if (process is null) return false;

        if (wait)
        {
            try
            {
                process.WaitForExit(30000);
            }
            catch (Exception)
            {
                // A script that hangs is left to the system.
            }
        }

        if (deleteAfter)
        {
            try
            {
                process.EnableRaisingEvents = true;
                process.Exited += (_, _) => TryDelete(path);
                if (process.HasExited) TryDelete(path);
            }
            catch (Exception)
            {
                // A leftover temp script does no harm.
            }
        }

        return true;
    }

    private static string BuildHeader(GameEntry game)
    {
        var name = game.Name.Replace("'", "''");
        var folder = game.Folder.Replace("'", "''");
        var exe = game.Exe.Replace("'", "''");
        var image = game.ImagePath.Replace("'", "''");

        return "$env:DOUDI_GAME_NAME = '" + name + "'" + Environment.NewLine +
               "$env:DOUDI_GAME_ID = '" + game.Id + "'" + Environment.NewLine +
               "$env:DOUDI_GAME_FOLDER = '" + folder + "'" + Environment.NewLine +
               "$env:DOUDI_GAME_PATH = '" + exe + "'" + Environment.NewLine +
               "$env:DOUDI_GAME_IMAGE = '" + image + "'";
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception)
        {
            // Temp file: not important.
        }
    }
}
