using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace DoudiLauncher.Models;

/// <summary>One installed port. Saved with its game in Launcher\data\games.json.</summary>
public sealed class PortEntry : INotifyPropertyChanged
{
    private string _status = "Ready";
    private bool _isSelected;
    private bool _isRunning;
    private string _description = "";

    /// <summary>Stable id, also the log file name.</summary>
    public string Id { get; set; } = "";

    /// <summary>Name shown on the card.</summary>
    public string Name { get; set; } = "";

    /// <summary>Absolute folder that holds the port.</summary>
    public string Folder { get; set; } = "";

    /// <summary>Exe of the port itself, relative to <see cref="Folder"/>. Empty when the port has none.</summary>
    public string Runtime { get; set; } = "";

    /// <summary>Exe of the port's own launcher (GUI), relative to <see cref="Folder"/>.</summary>
    public string Launcher { get; set; } = "";

    /// <summary>Start arguments for the port. {gameExe} is replaced with the game path.</summary>
    public string Arguments { get; set; } = "";

    /// <summary>GitHub page of the port, when the port was added from a link.</summary>
    public string SourceUrl { get; set; } = "";

    /// <summary>Release tag of the installed files.</summary>
    public string Version { get; set; } = "";

    /// <summary>Which banner picture this port uses. -1 means not picked yet.</summary>
    public int ArtIndex { get; set; } = -1;

    /// <summary>Play time of the port in seconds, tracked by the launcher.</summary>
    public long PlaytimeSeconds { get; set; }

    public int PlayCount { get; set; }

    public DateTime? LastPlayed { get; set; }

    /// <summary>Short text about the port, built from GitHub and PortWatch.</summary>
    public string Description
    {
        get => _description;
        set
        {
            if (_description == value) return;
            _description = value;
            OnPropertyChanged();
        }
    }

    [JsonIgnore]
    public bool HasRuntime => PortFileExists(Runtime);

    [JsonIgnore]
    public bool HasGui => PortFileExists(Launcher);

    /// <summary>Launch works when the port has any exe: its own, or only its launcher.</summary>
    [JsonIgnore]
    public bool CanLaunch => HasRuntime || HasGui;

    /// <summary>The second button shows only when the port has both exes and is not running.</summary>
    [JsonIgnore]
    public bool ShowLauncherButton => HasRuntime && HasGui && !IsRunning;

    /// <summary>The main button text. A port with only a launcher says Launch launcher.</summary>
    [JsonIgnore]
    public string MainLabel => HasRuntime || !HasGui ? "Launch" : "Launch launcher";

    /// <summary>The tooltip of the main button: what it starts, or why it is disabled.</summary>
    [JsonIgnore]
    public string MainToolTip => IsRunning ? "Close the port." :
        !CanLaunch ? "This port has no port file in its folder. Open the port folder to check its files." :
        HasRuntime ? "Start the port." : "Start the port's own launcher window.";

    [JsonIgnore]
    public string PlaytimeDisplay => PlaytimeSeconds <= 0
        ? ""
        : "Played " + Services.DisplayText.Playtime(PlaytimeSeconds);

    /// <summary>True while the launcher started this port and it is still open.</summary>
    [JsonIgnore]
    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (_isRunning == value) return;
            _isRunning = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowLauncherButton));
            OnPropertyChanged(nameof(MainLabel));
            OnPropertyChanged(nameof(MainToolTip));
        }
    }

    [JsonIgnore]
    public bool NeedsGame => Arguments.Contains("{gameExe}", StringComparison.OrdinalIgnoreCase);

    /// <summary>True for the port shown in the banner.</summary>
    [JsonIgnore]
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    [JsonIgnore]
    public string Status
    {
        get => _status;
        set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged();
        }
    }

    public string BuildArguments(string gameExe) =>
        Arguments.Replace("{gameExe}", gameExe, StringComparison.OrdinalIgnoreCase);

    public string ResolvePath(string relative)
    {
        var root = Path.GetFullPath(Folder);
        var full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            !full.Equals(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The port path is outside its folder.");
        return full;
    }

    private bool PortFileExists(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative)) return false;
        try
        {
            return File.Exists(ResolvePath(relative));
        }
        catch (Exception)
        {
            return false;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
