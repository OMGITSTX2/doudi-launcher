using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace DoudiLauncher.Models;

/// <summary>One game in the launcher, saved in Launcher\data\games.json.</summary>
public sealed class GameEntry : INotifyPropertyChanged
{
    private bool _isSelected;
    private string _status = "";

    /// <summary>Stable id. It also names the folder of its own artwork.</summary>
    public string Id { get; set; } = "";

    /// <summary>Name shown in the sidebar.</summary>
    public string Name { get; set; } = "";

    /// <summary>Folder of the game. A port of this game is installed here.</summary>
    public string Folder { get; set; } = "";

    /// <summary>Full path of the game exe, or empty when it is not picked yet.</summary>
    public string Exe { get; set; } = "";

    /// <summary>A picture the user picked for this game. Empty means: use the art folder, or the plain colour.</summary>
    public string ArtPath { get; set; } = "";

    /// <summary>True hides the banner Play button. Use it when a port always starts the game.</summary>
    public bool HidePlay { get; set; }

    /// <summary>The ports of this game.</summary>
    public List<PortEntry> Ports { get; set; } = new();

    [JsonIgnore]
    public bool HasExe => !string.IsNullOrWhiteSpace(Exe);

    [JsonIgnore]
    public bool CanPlay => HasExe && File.Exists(Exe);

    [JsonIgnore]
    public string ExeName => Path.GetFileName(Exe);

    /// <summary>Short line under the name: where the game lives.</summary>
    [JsonIgnore]
    public string Summary => Folder;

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

    /// <summary>"Ready", or the last thing that happened.</summary>
    [JsonIgnore]
    public string Status
    {
        get => _status.Length > 0 ? _status : (CanPlay ? "Ready" : "No exe picked yet.");
        set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
