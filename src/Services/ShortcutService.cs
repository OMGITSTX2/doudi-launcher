using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>Creates a Windows desktop shortcut (.lnk) for a game.</summary>
public static class ShortcutService
{
    public static string ShortcutFileName(GameEntry game)
    {
        var name = string.IsNullOrWhiteSpace(game.Name) ? "Game" : game.Name.Trim();
        foreach (var invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
        name = name.Trim().TrimEnd('.');
        if (name.Length == 0) name = "Game";
        if (name.Length > 80) name = name[..80].Trim();
        return name + ".lnk";
    }

    public static string DesktopShortcutPath(GameEntry game) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutFileName(game));

    public static string CreateDesktopShortcut(GameEntry game) =>
        CreateShortcut(game, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutFileName(game));

    public static string CreateShortcut(GameEntry game, string folder, string fileName)
    {
        if (string.IsNullOrWhiteSpace(game.Exe) || !File.Exists(game.Exe))
            throw new InvalidOperationException("Pick the game exe first.");

        if (string.IsNullOrWhiteSpace(fileName)) fileName = ShortcutFileName(game);
        if (!fileName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) fileName += ".lnk";
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, fileName);

        var working = !string.IsNullOrWhiteSpace(game.WorkingDirectory) && Directory.Exists(game.WorkingDirectory)
            ? game.WorkingDirectory
            : Path.GetDirectoryName(game.Exe) ?? game.Folder;

        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("Windows shortcut support is not available.");
        var shell = Activator.CreateInstance(shellType)
            ?? throw new InvalidOperationException("Windows shortcut support is not available.");

        try
        {
            var link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path })
                ?? throw new InvalidOperationException("The shortcut could not be created.");
            var linkType = link.GetType();

            void Set(string property, string value) =>
                linkType.InvokeMember(property, BindingFlags.SetProperty, null, link, new object[] { value });

            Set("TargetPath", game.Exe);
            Set("Arguments", Expand(game.Arguments, game));
            Set("WorkingDirectory", working);
            Set("Description", string.IsNullOrWhiteSpace(game.Description) ? game.Name : game.Description);
            Set("IconLocation", game.Exe + ",0");
            linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }
        finally
        {
            if (Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }

        return path;
    }

    private static string Expand(string? text, GameEntry game)
    {
        if (string.IsNullOrEmpty(text)) return "";

        return text
            .Replace("{ImagePath}", game.ImagePath, StringComparison.OrdinalIgnoreCase)
            .Replace("{GamePath}", game.Exe, StringComparison.OrdinalIgnoreCase)
            .Replace("{GameFolder}", game.Folder, StringComparison.OrdinalIgnoreCase)
            .Replace("{GameName}", game.Name, StringComparison.OrdinalIgnoreCase)
            .Replace("{Name}", game.Name, StringComparison.OrdinalIgnoreCase);
    }
}
