using System.Diagnostics;
using System.IO;

namespace DoudiLauncher.Services;

/// <summary>
/// Sets the folder variables the ports expect. Values come from the port's own folder layout,
/// so the launcher never edits port settings.
/// </summary>
public static class PortEnvironment
{
    public static void Apply(ProcessStartInfo psi, string portFolder)
    {
        SetIfExists(psi, "LARP_DATA_DIR", Path.Combine(portFolder, "data"));
        SetIfExists(psi, "LARP_CACHE_DIR", Path.Combine(portFolder, "cache"));

        var engine = Path.Combine(portFolder, "engine");
        var root = Directory.Exists(engine) ? engine : portFolder;

        SetIfExists(psi, "LARP_SHADER_REPLACE", Path.Combine(root, "shader-replace"));
        SetIfExists(psi, "LARP_DLSS_PATH", Path.Combine(root, "dlss"));
        SetIfExists(psi, "LARP_FSR_PATH", Path.Combine(root, "fsr"));
        SetIfExists(psi, "LARP_XESS_PATH", Path.Combine(root, "xess"));
        SetIfExists(psi, "LARP_STREAMLINE_DIR", Path.Combine(root, "streamline"));
    }

    private static void SetIfExists(ProcessStartInfo psi, string name, string path)
    {
        if (Directory.Exists(path)) psi.Environment[name] = path;
    }
}
