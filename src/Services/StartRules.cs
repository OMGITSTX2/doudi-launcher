using System.IO;

namespace DoudiLauncher.Services;

/// <summary>
/// Start arguments for the ports we know. The port CLIs are undocumented, so the values live here in one place.
/// {gameExe} is replaced with the game path. An unknown port gets no arguments.
/// </summary>
public static class StartRules
{
    public static string ArgumentsFor(string? runtimeRelative)
    {
        if (string.IsNullOrWhiteSpace(runtimeRelative)) return "";

        return Path.GetFileName(runtimeRelative).ToLowerInvariant() switch
        {
            "vodka.exe" => "run \"{gameExe}\" --execute --console series-x",
            "minixs.exe" => "play \"{gameExe}\" --series-s --dlss quality",
            "shadder-v10-engine.exe" => "run \"{gameExe}\" --execute -- -skipToIIS",
            _ => "",
        };
    }
}
