using DoudiLauncher.Models;

namespace DoudiLauncher.Services;

/// <summary>The emulator profiles the app starts with. The user can change paths and add more.</summary>
public static class EmulatorCatalog
{
    public static List<EmulatorEntry> Defaults() => new()
    {
        New("retroarch", "RetroArch", "retroarch.exe", "\"{ImagePath}\"", "Multi-system"),
        New("dolphin", "Dolphin", "Dolphin.exe", "-b \"{ImagePath}\"", "GameCube, Wii"),
        New("pcsx2", "PCSX2", "pcsx2-qt.exe", "\"{ImagePath}\" --fullscreen", "PlayStation 2"),
        New("rpcs3", "RPCS3", "rpcs3.exe", "\"{ImagePath}\"", "PlayStation 3"),
        New("duckstation", "DuckStation", "duckstation-qt-x64-ReleaseLTCG.exe", "\"{ImagePath}\"", "PlayStation"),
        New("ppsspp", "PPSSPP", "PPSSPPWindows64.exe", "\"{ImagePath}\"", "PSP"),
        New("cemu", "Cemu", "Cemu.exe", "-g \"{ImagePath}\" -f", "Wii U"),
        New("ryujinx", "Ryujinx", "Ryujinx.exe", "\"{ImagePath}\"", "Nintendo Switch"),
        New("yuzu", "yuzu", "yuzu.exe", "\"{ImagePath}\"", "Nintendo Switch"),
        New("xemu", "xemu", "xemu.exe", "\"{ImagePath}\"", "Xbox"),
        New("xenia", "Xenia", "xenia_canary.exe", "\"{ImagePath}\"", "Xbox 360"),
        New("mame", "MAME", "mame.exe", "\"{ImagePath}\"", "Arcade"),
        New("dosbox", "DOSBox", "dosbox.exe", "\"{ImagePath}\" -fullscreen", "DOS"),
        New("scummvm", "ScummVM", "scummvm.exe", "\"{ImagePath}\"", "Adventure games"),
    };

    public static EmulatorEntry? Find(IEnumerable<EmulatorEntry> emulators, string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : emulators.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static EmulatorEntry New(string id, string name, string exe, string args, string platforms) => new()
    {
        Id = id,
        Name = name,
        Executable = exe,
        Arguments = args,
        Platforms = platforms,
        BuiltIn = true,
    };
}
