using System.IO;
using Microsoft.Win32;

namespace DoudiLauncher.Services;

/// <summary>Small system helpers: start with Windows, open folders and links.</summary>
public static class SystemTools
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "DoudiLauncher";

    public static bool StartsWithWindows()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunName) is string value && value.Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void SetStartWithWindows(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on)
            {
                var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DoudiLauncher.exe");
                key.SetValue(RunName, "\"" + exe + "\"");
            }
            else
            {
                key.DeleteValue(RunName, throwOnMissingValue: false);
            }
        }
        catch (Exception ex)
        {
            App.Log(ex, "startup: could not change the Windows start entry");
        }
    }

    public static void OpenFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception)
        {
            // Nothing to do: the folder is only a shortcut.
        }
    }

    public static void OpenUrl(string url)
    {
        try
        {
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception)
        {
            // Nothing to do: the link is only a shortcut.
        }
    }
}
