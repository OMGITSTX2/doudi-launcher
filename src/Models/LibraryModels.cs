using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace DoudiLauncher.Models;

/// <summary>One web link of a game.</summary>
public sealed class LinkEntry
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}

/// <summary>One extra action a game or the user can run.</summary>
public sealed class GameActionEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Program, URL or Script.</summary>
    public string Type { get; set; } = "Program";

    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
    public string WorkingDirectory { get; set; } = "";
    public bool RunAsAdmin { get; set; }

    [JsonIgnore]
    public string Summary => (string.IsNullOrWhiteSpace(Name) ? "Action" : Name) +
                             (string.IsNullOrWhiteSpace(Path) ? "" : "  ·  " + Path) +
                             (RunAsAdmin ? "  ·  admin" : "");
}

/// <summary>A named set of start settings for one game, for example Windowed 1080p or Modded.</summary>
public sealed class LaunchProfileEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Arguments { get; set; } = "";
    public string WorkingDirectory { get; set; } = "";
    public bool RunAsAdmin { get; set; }

    [JsonIgnore]
    public string Summary => (string.IsNullOrWhiteSpace(Name) ? "Profile" : Name) +
                             (string.IsNullOrWhiteSpace(Arguments) ? "  ·  default arguments" : "  ·  " + Arguments) +
                             (RunAsAdmin ? "  ·  admin" : "");
}

/// <summary>One dated journal note for a game. Spoiler notes stay hidden until you show them.</summary>
public sealed class JournalEntry
{
    public DateTime Date { get; set; } = DateTime.Now;
    public string Text { get; set; } = "";
    public bool Spoiler { get; set; }
}

/// <summary>One play session of a game.</summary>
public sealed class PlaySession
{
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public long Seconds { get; set; }
}

/// <summary>An emulator profile. Arguments can use {ImagePath} and {GamePath}.</summary>
public sealed class EmulatorEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Executable { get; set; } = "";
    public string Arguments { get; set; } = "\"{ImagePath}\"";
    public string Platforms { get; set; } = "";
    public bool BuiltIn { get; set; }
}

/// <summary>One saved filter and sort preset.</summary>
public sealed class FilterPresetEntry
{
    public string Name { get; set; } = "";
    public string Search { get; set; } = "";
    public string FilterKey { get; set; } = "All";
    public string Genre { get; set; } = "";
    public string Platform { get; set; } = "";
    public string Source { get; set; } = "";
    public string Completion { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Category { get; set; } = "";
    public string Collection { get; set; } = "";
    public string SortBy { get; set; } = "Name";
    public bool SortDescending { get; set; }
    public string GroupBy { get; set; } = "None";
}

/// <summary>App settings, saved in Launcher\data\settings.json.</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = "Dark";
    public string ViewMode { get; set; } = "Details";
    public string SortBy { get; set; } = "Name";
    public bool SortDescending { get; set; }
    public string GroupBy { get; set; } = "None";

    public bool ShowHidden { get; set; }
    public bool MinimizeToTray { get; set; }
    public bool CloseToTray { get; set; }
    public bool StartFullscreen { get; set; }
    public bool StartMinimized { get; set; }
    public bool NotifyOnExit { get; set; } = true;
    public bool ConfirmOnExit { get; set; } = true;
    public bool FullscreenController { get; set; } = true;
    public bool HideOnLaunch { get; set; }
    public bool GamePerformanceMode { get; set; } = true;
    public bool BackupSavesOnExit { get; set; } = true;
    public bool CheckUpdatesOnStart { get; set; } = true;
    public string IgnoredUpdateVersion { get; set; } = "";

    public string LastGameId { get; set; } = "";

    public string SyncFolder { get; set; } = "";
    public bool AutoSync { get; set; }
    public bool AutoBackup { get; set; } = true;

    /// <summary>False until the first-run setup guide has been shown once.</summary>
    public bool FirstRunDone { get; set; }

    // Window size and position, kept between runs.
    public bool HasWindowBounds { get; set; }
    public double WindowWidth { get; set; } = 1400;
    public double WindowHeight { get; set; } = 860;
    public double WindowLeft { get; set; }
    public double WindowTop { get; set; }
    public bool WindowMaximized { get; set; }

    public string IgdbClientId { get; set; } = "";
    public string IgdbClientSecret { get; set; } = "";

    // Cloud sync (Firebase Authentication + Cloud Firestore). The refresh token signs this PC in and stays on this PC.
    public string CloudProjectId { get; set; } = "";
    public string CloudApiKey { get; set; } = "";
    public string CloudEmail { get; set; } = "";
    public string CloudUid { get; set; } = "";
    public string CloudRefreshToken { get; set; } = "";
    public bool CloudAutoSync { get; set; } = true;

    public List<FilterPresetEntry> Presets { get; set; } = new();
}

/// <summary>A game found in an installed store, before the user imports it.</summary>
public sealed class StoreGameCandidate : INotifyPropertyChanged
{
    private bool _isSelected;

    public string Name { get; set; } = "";
    public string Folder { get; set; } = "";
    public string Exe { get; set; } = "";
    public string Source { get; set; } = "";
    public string StoreId { get; set; } = "";
    public string LaunchUri { get; set; } = "";
    public string Description { get; set; } = "";
    public long InstallSizeBytes { get; set; }
    public string Version { get; set; } = "";

    [JsonIgnore]
    public string TargetDisplay => !string.IsNullOrWhiteSpace(Exe)
        ? System.IO.Path.GetFileName(Exe)
        : !string.IsNullOrWhiteSpace(LaunchUri) ? "Opens through " + Source : "Exe not set yet";

    [JsonIgnore]
    public string Info => Source + "  ·  " + Folder + "  ·  " + TargetDisplay;

    [JsonIgnore]
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>One result from a metadata lookup.</summary>
public sealed class MetadataResult
{
    public string Source { get; set; } = "";
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Genres { get; set; } = new();
    public List<string> Developers { get; set; } = new();
    public List<string> Publishers { get; set; } = new();
    public List<string> Platforms { get; set; } = new();
    public List<string> Tags { get; set; } = new();
    public string ReleaseDate { get; set; } = "";
    public string CoverUrl { get; set; } = "";
    public string BackgroundUrl { get; set; } = "";
    public string Website { get; set; } = "";
    public int? CriticScore { get; set; }
    public int? CommunityScore { get; set; }

    [JsonIgnore]
    public string Subtitle
    {
        get
        {
            var parts = new List<string> { Source };
            if (!string.IsNullOrWhiteSpace(ReleaseDate)) parts.Add(ReleaseDate);
            if (Developers.Count > 0) parts.Add(Developers[0]);
            return string.Join("  ·  ", parts);
        }
    }
}
