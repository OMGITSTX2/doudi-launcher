using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace DoudiLauncher.Models;

/// <summary>One game in the launcher, saved in Launcher\data\games.json.</summary>
public sealed class GameEntry : INotifyPropertyChanged
{
    private bool _isSelected;
    private bool _isRunning;
    private string _status = "";

    /// <summary>Stable id. It also names the folder of its own artwork.</summary>
    public string Id { get; set; } = "";

    /// <summary>Name shown in the sidebar, grid and details.</summary>
    public string Name { get; set; } = "";

    /// <summary>Name used for sorting when the user wants a different order than Name.</summary>
    public string SortingName { get; set; } = "";

    /// <summary>Folder of the game. A port of this game is installed here.</summary>
    public string Folder { get; set; } = "";

    /// <summary>Full path of the game exe, or empty when it is not picked yet.</summary>
    public string Exe { get; set; } = "";

    /// <summary>Optional URI that starts the game through a store client, for example steam://rungameid/123.</summary>
    public string LaunchUri { get; set; } = "";

    /// <summary>Arguments passed to the game exe (or to the emulator). Placeholders: {GamePath}, {GameFolder}, {ImagePath}.</summary>
    public string Arguments { get; set; } = "";

    /// <summary>Working folder for the game. Empty means the folder of the exe.</summary>
    public string WorkingDirectory { get; set; } = "";

    /// <summary>True starts the game with the administrator token.</summary>
    public bool RunAsAdmin { get; set; }

    /// <summary>Installer path, when the game has one. Shown as Install in the game menu.</summary>
    public string InstallerPath { get; set; } = "";

    /// <summary>Uninstaller path, when the game has one. Shown as Uninstall in the game menu.</summary>
    public string UninstallerPath { get; set; } = "";

    /// <summary>A picture the user picked for this game's banner. Empty means: use the art folder, or the plain colour.</summary>
    public string ArtPath { get; set; } = "";

    /// <summary>A cover picture for the grid and list views. Empty means: use the banner picture, or a plain cover.</summary>
    public string CoverPath { get; set; } = "";

    /// <summary>A small icon picture for the list view.</summary>
    public string IconPath { get; set; } = "";

    /// <summary>True hides the banner Play button. Use it when a port always starts the game.</summary>
    public bool HidePlay { get; set; }

    /// <summary>The ports of this game.</summary>
    public List<PortEntry> Ports { get; set; } = new();

    // ---------------------------------------------------------------- library fields

    /// <summary>Short description from the user or from a metadata lookup.</summary>
    public string Description { get; set; } = "";

    /// <summary>Personal notes about the game.</summary>
    public string Notes { get; set; } = "";

    public List<string> Genres { get; set; } = new();
    public List<string> Developers { get; set; } = new();
    public List<string> Publishers { get; set; } = new();
    public List<string> Platforms { get; set; } = new();
    public List<string> Tags { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public List<string> Features { get; set; } = new();

    /// <summary>Your own lists for this game, for example Co-op, Backlog or Weekend.</summary>
    public List<string> Collections { get; set; } = new();
    public List<string> Series { get; set; } = new();
    public List<string> Regions { get; set; } = new();
    public List<string> AgeRatings { get; set; } = new();

    /// <summary>Release date text, for example 2013-09-17 or September 2013.</summary>
    public string ReleaseDate { get; set; } = "";

    /// <summary>Where the game came from: Local, Steam, Epic Games, GOG, EA, Ubisoft Connect, Battle.net, Xbox, ...</summary>
    public string Source { get; set; } = "";

    /// <summary>Id of the game in its store, when it came from a store.</summary>
    public string StoreId { get; set; } = "";

    /// <summary>Version text of the game.</summary>
    public string Version { get; set; } = "";

    /// <summary>Not Played, Playing, Played, Completed, Abandoned, On Hold or Plan to Play.</summary>
    public string CompletionStatus { get; set; } = "Not Played";

    /// <summary>Scores from 0 to 100.</summary>
    public int? UserScore { get; set; }
    public int? CriticScore { get; set; }
    public int? CommunityScore { get; set; }

    public bool Favorite { get; set; }
    public bool Hidden { get; set; }

    /// <summary>Total play time in seconds.</summary>
    public long PlaytimeSeconds { get; set; }

    public int PlayCount { get; set; }

    public DateTime? LastPlayed { get; set; }

    public DateTime? Added { get; set; }

    public DateTime? Modified { get; set; }

    /// <summary>Size on disk in bytes, when known.</summary>
    public long InstallSizeBytes { get; set; }

    /// <summary>Web links shown on the details page.</summary>
    public List<LinkEntry> Links { get; set; } = new();

    /// <summary>Extra actions shown in the game menu.</summary>
    public List<GameActionEntry> Actions { get; set; } = new();

    /// <summary>Short play sessions, newest last. Kept to the last 100.</summary>
    public List<PlaySession> Sessions { get; set; } = new();

    /// <summary>Id of the emulator profile used to start this game. Empty means start the exe directly.</summary>
    public string EmulatorId { get; set; } = "";

    /// <summary>Game image (ISO, ROM, ...) for an emulated game.</summary>
    public string ImagePath { get; set; } = "";

    /// <summary>Optional script run before the game starts.</summary>
    public string PreScript { get; set; } = "";

    /// <summary>Optional script run after the game closes.</summary>
    public string PostScript { get; set; } = "";

    /// <summary>Folder where the game keeps its save files. Empty means: find it automatically.</summary>
    public string SaveFolder { get; set; } = "";

    /// <summary>Id of the launch profile that Play uses. Empty means the default arguments.</summary>
    public string ActiveProfileId { get; set; } = "";

    /// <summary>Named start settings for this game, for example Windowed 1080p or Modded.</summary>
    public List<LaunchProfileEntry> LaunchProfiles { get; set; } = new();

    /// <summary>How many times the game ended with an error exit code.</summary>
    public int CrashCount { get; set; }

    /// <summary>Exit code of the last game that ended with an error.</summary>
    public int? LastExitCode { get; set; }

    /// <summary>Goal date to finish the game, when set.</summary>
    public DateTime? GoalFinishBy { get; set; }

    /// <summary>Weekly play goal in minutes. 0 means no goal.</summary>
    public int WeeklyGoalMinutes { get; set; }

    /// <summary>Backlog board column: Now, Next, Later or Done. Empty means Later.</summary>
    public string BacklogColumn { get; set; } = "";

    /// <summary>Dated notes for this game, newest first. A spoiler note stays hidden until you show it.</summary>
    public List<JournalEntry> Journal { get; set; } = new();

    /// <summary>Unlocked achievements imported from local Steam files.</summary>
    public int AchievementsUnlocked { get; set; }

    /// <summary>Total achievements imported from local Steam files.</summary>
    public int AchievementsTotal { get; set; }

    // ---------------------------------------------------------------- computed fields

    [JsonIgnore]
    public bool HasExe => !string.IsNullOrWhiteSpace(Exe);

    [JsonIgnore]
    public bool HasLaunchUri => !string.IsNullOrWhiteSpace(LaunchUri);

    [JsonIgnore]
    public bool HasEmulator => !string.IsNullOrWhiteSpace(EmulatorId);

    [JsonIgnore]
    public bool HasImage => !string.IsNullOrWhiteSpace(ImagePath) && File.Exists(ImagePath);

    [JsonIgnore]
    public bool CanPlay => (HasExe && File.Exists(Exe)) || HasLaunchUri || (HasEmulator && HasImage);

    /// <summary>True when an emulator is picked for the game, but no game image exists yet.</summary>
    [JsonIgnore]
    public bool IsMissingImage => HasEmulator && !HasImage;

    /// <summary>True when the exe path is set, but the file is gone and no other start method works.</summary>
    [JsonIgnore]
    public bool IsMissingExe => HasExe && !File.Exists(Exe) && !HasLaunchUri && !(HasEmulator && HasImage);

    /// <summary>True when the game folder was moved or removed and no launch URL is set.</summary>
    [JsonIgnore]
    public bool IsMissingFolder => !string.IsNullOrWhiteSpace(Folder) && !Directory.Exists(Folder) && !HasLaunchUri;

    /// <summary>True when the game needs a new exe, game image or folder path.</summary>
    [JsonIgnore]
    public bool NeedsAttention => IsMissingExe || IsMissingFolder || IsMissingImage;

    [JsonIgnore]
    public string ExeName => HasExe ? Path.GetFileName(Exe) : "";

    [JsonIgnore]
    public string SourceDisplay => string.IsNullOrWhiteSpace(Source) ? "Local" : Source;

    [JsonIgnore]
    public string SortingKey => string.IsNullOrWhiteSpace(SortingName) ? Name : SortingName;

    /// <summary>Short line under the name: where the game lives.</summary>
    [JsonIgnore]
    public string Summary => Folder;

    [JsonIgnore]
    public string PrimaryMeta
    {
        get
        {
            var parts = new List<string>();
            if (Genres.Count > 0) parts.Add(Genres[0]);
            if (Developers.Count > 0) parts.Add(Developers[0]);
            if (!string.IsNullOrWhiteSpace(ReleaseDate)) parts.Add(ReleaseDate.Length >= 4 ? ReleaseDate[..4] : ReleaseDate);
            return string.Join("  ·  ", parts);
        }
    }

    [JsonIgnore]
    public string PlaytimeDisplay => PlaytimeSeconds <= 0 ? "Not played yet" : "Played for " + Services.DisplayText.Playtime(PlaytimeSeconds);

    [JsonIgnore]
    public string LastPlayedDisplay => LastPlayed is null ? "Never played" : "Last played " + Services.DisplayText.When(LastPlayed.Value);

    [JsonIgnore]
    public string RunningInfo => PlaytimeSeconds <= 0 ? LastPlayedDisplay : PlaytimeDisplay + "  ·  " + LastPlayedDisplay;

    [JsonIgnore]
    public string FavoriteGlyph => Favorite ? "★" : "";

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

    /// <summary>True while the launcher started this game and it is still open.</summary>
    [JsonIgnore]
    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (_isRunning == value) return;
            _isRunning = value;
            OnPropertyChanged();
        }
    }

    /// <summary>"Ready", or the last thing that happened.</summary>
    [JsonIgnore]
    public string Status
    {
        get
        {
            if (_isRunning) return _status.Length > 0 ? _status : "Running...";
            if (IsMissingImage) return "No game image picked yet. Press Play to pick it.";
            if (IsMissingExe) return "Exe not found. Press Play to pick it again.";
            if (IsMissingFolder) return "Folder not found. Edit the folder or pick the exe again.";
            if (_status.Length > 0) return _status;
            return CanPlay ? "Ready" : "No exe picked yet.";
        }
        set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Saves a newly picked exe. When the game folder is empty or gone, the folder follows the exe.
    /// </summary>
    public void ApplyPickedExe(string exeFile)
    {
        if (string.IsNullOrWhiteSpace(exeFile)) return;

        Exe = exeFile.Trim();
        if (string.IsNullOrWhiteSpace(Folder) || !Directory.Exists(Folder))
        {
            var folder = Path.GetDirectoryName(Exe);
            if (!string.IsNullOrWhiteSpace(folder)) Folder = Services.DisplayText.NormalizeFolder(folder);
        }

        Status = "Ready";
        Modified = DateTime.Now;
        NotifyLibraryChanged();
    }

    /// <summary>Repairs null fields and lists after a hand edit or an old file is read.</summary>
    public void Normalize()
    {
        Id ??= "";
        Name ??= "";
        SortingName ??= "";
        Folder ??= "";
        Exe ??= "";
        LaunchUri ??= "";
        Arguments ??= "";
        WorkingDirectory ??= "";
        InstallerPath ??= "";
        UninstallerPath ??= "";
        ArtPath ??= "";
        CoverPath ??= "";
        IconPath ??= "";
        Description ??= "";
        Notes ??= "";
        ReleaseDate ??= "";
        Source ??= "";
        StoreId ??= "";
        Version ??= "";
        CompletionStatus = string.IsNullOrWhiteSpace(CompletionStatus) ? "Not Played" : CompletionStatus;
        EmulatorId ??= "";
        ImagePath ??= "";
        PreScript ??= "";
        PostScript ??= "";
        SaveFolder ??= "";
        ActiveProfileId ??= "";
        BacklogColumn ??= "";
        Journal ??= new List<JournalEntry>();
        Journal.RemoveAll(j => j is null);
        foreach (var note in Journal)
        {
            note.Text ??= "";
        }

        LaunchProfiles ??= new List<LaunchProfileEntry>();
        LaunchProfiles.RemoveAll(p => p is null);
        foreach (var profile in LaunchProfiles)
        {
            profile.Id ??= "";
            profile.Name ??= "";
            profile.Arguments ??= "";
            profile.WorkingDirectory ??= "";
        }

        Genres ??= new List<string>();
        Developers ??= new List<string>();
        Publishers ??= new List<string>();
        Platforms ??= new List<string>();
        Tags ??= new List<string>();
        Categories ??= new List<string>();
        Features ??= new List<string>();
        Collections ??= new List<string>();
        Series ??= new List<string>();
        Regions ??= new List<string>();
        AgeRatings ??= new List<string>();
        Links ??= new List<LinkEntry>();
        Actions ??= new List<GameActionEntry>();
        Sessions ??= new List<PlaySession>();
        Ports ??= new List<PortEntry>();

        Genres.RemoveAll(v => v is null);
        Developers.RemoveAll(v => v is null);
        Publishers.RemoveAll(v => v is null);
        Platforms.RemoveAll(v => v is null);
        Tags.RemoveAll(v => v is null);
        Categories.RemoveAll(v => v is null);
        Features.RemoveAll(v => v is null);
        Collections.RemoveAll(v => v is null);
        Series.RemoveAll(v => v is null);
        Regions.RemoveAll(v => v is null);
        AgeRatings.RemoveAll(v => v is null);
        Links.RemoveAll(l => l is null);
        Actions.RemoveAll(a => a is null);
        Sessions.RemoveAll(s => s is null);
        Ports.RemoveAll(p => p is null);

        foreach (var link in Links)
        {
            link.Name ??= "";
            link.Url ??= "";
        }

        foreach (var action in Actions)
        {
            action.Id ??= "";
            action.Type = string.IsNullOrWhiteSpace(action.Type) ? "Program" : action.Type;
            action.Name ??= "";
            action.Path ??= "";
            action.Arguments ??= "";
            action.WorkingDirectory ??= "";
        }

        foreach (var port in Ports)
        {
            port.Id ??= "";
            port.Name ??= "";
            port.Folder ??= "";
            port.Runtime ??= "";
            port.Launcher ??= "";
            port.Arguments ??= "";
            port.SourceUrl ??= "";
            port.Version ??= "";
            port.Description ??= "";
        }
    }

    public void NotifyLibraryChanged()
    {
        OnPropertyChanged(nameof(PlaytimeDisplay));
        OnPropertyChanged(nameof(LastPlayedDisplay));
        OnPropertyChanged(nameof(RunningInfo));
        OnPropertyChanged(nameof(PrimaryMeta));
        OnPropertyChanged(nameof(CanPlay));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(FavoriteGlyph));
        OnPropertyChanged(nameof(SourceDisplay));
        OnPropertyChanged(nameof(NeedsAttention));
        OnPropertyChanged(nameof(IsMissingExe));
        OnPropertyChanged(nameof(IsMissingFolder));
        OnPropertyChanged(nameof(IsMissingImage));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
