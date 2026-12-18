using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class GameEditWindow : Window
{
    private readonly GameEntry _game;
    private readonly List<EmulatorEntry> _emulators;
    private readonly List<EmulatorEntry?> _emulatorChoices = new();
    private readonly List<GameActionEntry> _actions;
    private readonly List<LaunchProfileEntry> _profiles;
    private string _artPath;
    private string _coverPath;
    private long _installSizeBytes;
    private bool _resetPlaytime;
    private bool _scanningSize;

    /// <summary>True when the user saved changes.</summary>
    public bool Saved { get; private set; }

    public GameEditWindow(GameEntry game, IEnumerable<EmulatorEntry> emulators)
    {
        InitializeComponent();

        _game = game;
        _emulators = emulators.ToList();
        _actions = game.Actions.Select(CloneAction).ToList();
        _profiles = game.LaunchProfiles.Select(CloneProfile).ToList();
        _artPath = game.ArtPath;
        _coverPath = game.CoverPath;
        _installSizeBytes = game.InstallSizeBytes;

        Title = "Edit " + game.Name;
        TitleText.Text = "Edit " + game.Name;
        NameBox.Text = game.Name;
        SortBox.Text = game.SortingName;
        FolderBox.Text = game.Folder;
        ExeBox.Text = game.Exe;
        UriBox.Text = game.LaunchUri;
        ImageBox.Text = game.ImagePath;
        ArgsBox.Text = game.Arguments;
        WorkBox.Text = game.WorkingDirectory;
        InstallerBox.Text = game.InstallerPath;
        UninstallerBox.Text = game.UninstallerPath;
        SaveFolderBox.Text = game.SaveFolder;
        GoalDateBox.Text = game.GoalFinishBy?.ToString("yyyy-MM-dd") ?? "";
        WeeklyGoalBox.Text = game.WeeklyGoalMinutes > 0 ? game.WeeklyGoalMinutes.ToString() : "";

        AdminBox.IsChecked = game.RunAsAdmin;
        HidePlayBox.IsChecked = game.HidePlay;
        FavoriteBox.IsChecked = game.Favorite;
        HiddenBox.IsChecked = game.Hidden;

        DescriptionBox.Text = game.Description;
        NotesBox.Text = game.Notes;
        GenresBox.Text = DisplayText.CommaList(game.Genres);
        DevelopersBox.Text = DisplayText.CommaList(game.Developers);
        PublishersBox.Text = DisplayText.CommaList(game.Publishers);
        PlatformsBox.Text = DisplayText.CommaList(game.Platforms);
        SeriesBox.Text = DisplayText.CommaList(game.Series);
        TagsBox.Text = DisplayText.CommaList(game.Tags);
        CategoriesBox.Text = DisplayText.CommaList(game.Categories);
        FeaturesBox.Text = DisplayText.CommaList(game.Features);
        CollectionsBox.Text = DisplayText.CommaList(game.Collections);
        RegionsBox.Text = DisplayText.CommaList(game.Regions);
        AgeBox.Text = DisplayText.CommaList(game.AgeRatings);
        ReleaseBox.Text = game.ReleaseDate;
        VersionBox.Text = game.Version;
        SourceBox.Text = game.Source;
        UserScoreBox.Text = game.UserScore?.ToString() ?? "";
        CriticScoreBox.Text = game.CriticScore?.ToString() ?? "";
        CommunityScoreBox.Text = game.CommunityScore?.ToString() ?? "";
        PreScriptBox.Text = game.PreScript;
        PostScriptBox.Text = game.PostScript;

        LinksBox.Text = string.Join(Environment.NewLine,
            game.Links.Select(l => l.Name + " | " + l.Url));

        CompletionBox.ItemsSource = GameFiltering.CompletionStatuses;
        CompletionBox.SelectedItem = GameFiltering.CompletionStatuses
            .FirstOrDefault(s => s.Equals(game.CompletionStatus, StringComparison.OrdinalIgnoreCase)) ?? "Not Played";

        BuildEmulatorList();
        ActionsList.ItemsSource = _actions;
        UpdateActionButtons();
        ProfilesList.ItemsSource = _profiles;
        UpdateProfileButtons();
        UpdateSaveFolderHint();
        UpdatePictureText();
        UpdateHistoryText();
        UpdateSizeText();

        UpdateSaveState();
        Loaded += (_, _) => NameBox.Focus();
    }

    private void Basics_TextChanged(object sender, TextChangedEventArgs e) => UpdateSaveState();

    /// <summary>Save waits for a name and a folder, and a visible hint says what is missing.</summary>
    private void UpdateSaveState()
    {
        if (SaveButton is null || SaveHintText is null || NameBox is null || FolderBox is null) return;
        var ready = NameBox.Text.Trim().Length > 0 && FolderBox.Text.Trim().Length > 0;
        SaveButton.IsEnabled = ready;
        SaveButton.ToolTip = ready ? "Save changes to this game." : "Type a name and pick a folder first.";
        SaveHintText.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void BuildEmulatorList()
    {
        _emulatorChoices.Clear();
        _emulatorChoices.Add(null);
        EmulatorBox.Items.Clear();
        EmulatorBox.Items.Add("No emulator - start the exe directly");

        foreach (var emulator in _emulators)
        {
            _emulatorChoices.Add(emulator);
            EmulatorBox.Items.Add(emulator.Name + (string.IsNullOrWhiteSpace(emulator.Platforms) ? "" : "  -  " + emulator.Platforms));
        }

        var index = _emulators.FindIndex(e => e.Id.Equals(_game.EmulatorId, StringComparison.OrdinalIgnoreCase));
        EmulatorBox.SelectedIndex = index >= 0 ? index + 1 : 0;
    }

    private static GameActionEntry CloneAction(GameActionEntry a) => new()
    {
        Id = a.Id,
        Type = a.Type,
        Name = a.Name,
        Path = a.Path,
        Arguments = a.Arguments,
        WorkingDirectory = a.WorkingDirectory,
        RunAsAdmin = a.RunAsAdmin,
    };

    private void UpdateHistoryText()
    {
        if (_resetPlaytime)
        {
            HistoryText.Text = "Play time will be reset when you save.";
            return;
        }

        var text = _game.PlaytimeDisplay + "  ·  " + _game.LastPlayedDisplay;
        if (_game.PlayCount > 0) text += "  ·  " + _game.PlayCount + ( _game.PlayCount == 1 ? " launch" : " launches");
        if (_game.Sessions.Count > 0) text += "  ·  " + _game.Sessions.Count + " session(s) saved";
        HistoryText.Text = text;
    }

    private void UpdateSizeText()
    {
        if (_installSizeBytes > 0)
            SizeText.Text = "Size on disk: " + DisplayText.Size(_installSizeBytes);
        else
            SizeText.Text = "Size on disk: not set";
    }

    private void UpdatePictureText()
    {
        var banner = string.IsNullOrWhiteSpace(_artPath) ? "default colour or art folder" : Path.GetFileName(_artPath);
        var cover = string.IsNullOrWhiteSpace(_coverPath) ? "banner or placeholder" : Path.GetFileName(_coverPath);
        PicturesText.Text = "Banner: " + banner + "   ·   Cover: " + cover;

        if (ClearBannerButton is not null)
        {
            ClearBannerButton.IsEnabled = !string.IsNullOrWhiteSpace(_artPath);
            ClearBannerButton.ToolTip = ClearBannerButton.IsEnabled
                ? "Remove the chosen banner picture."
                : "Pick a banner first, then Clear banner.";
        }

        if (ClearCoverButton is not null)
        {
            ClearCoverButton.IsEnabled = !string.IsNullOrWhiteSpace(_coverPath);
            ClearCoverButton.ToolTip = ClearCoverButton.IsEnabled
                ? "Remove the chosen cover picture."
                : "Pick a cover first, then Clear cover.";
        }
    }

    // ---------------------------------------------------------------- browse buttons

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the game folder" };
        if (Directory.Exists(FolderBox.Text)) dialog.InitialDirectory = FolderBox.Text;
        if (dialog.ShowDialog(this) == true) FolderBox.Text = dialog.FolderName;
    }

    private void BrowseExe_Click(object sender, RoutedEventArgs e) => PickFile(ExeBox, "Pick the game exe",
        "Programs (*.exe;*.bat;*.cmd;*.lnk)|*.exe;*.bat;*.cmd;*.lnk|All files (*.*)|*.*", FolderBox.Text);

    private void ClearExe_Click(object sender, RoutedEventArgs e) => ExeBox.Text = "";

    private void BrowseImage_Click(object sender, RoutedEventArgs e) => PickFile(ImageBox, "Pick the game image",
        "Game images (*.iso;*.img;*.bin;*.cue;*.rom;*.zip;*.7z;*.rvz;*.wbfs;*.nsp;*.xci)|*.iso;*.img;*.bin;*.cue;*.rom;*.zip;*.7z;*.rvz;*.wbfs;*.nsp;*.xci|All files (*.*)|*.*",
        FolderBox.Text);

    private void BrowseWork_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the working folder" };
        if (dialog.ShowDialog(this) == true) WorkBox.Text = dialog.FolderName;
    }

    private void BrowseInstaller_Click(object sender, RoutedEventArgs e) => PickFile(InstallerBox, "Pick the installer",
        "Programs (*.exe;*.msi;*.bat;*.cmd)|*.exe;*.msi;*.bat;*.cmd|All files (*.*)|*.*", FolderBox.Text);

    private void BrowseUninstaller_Click(object sender, RoutedEventArgs e) => PickFile(UninstallerBox, "Pick the uninstaller",
        "Programs (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|All files (*.*)|*.*", FolderBox.Text);

    private void PickFile(TextBox box, string title, string filter, string startFolder)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter };
        if (Directory.Exists(startFolder)) dialog.InitialDirectory = Path.GetFullPath(startFolder);
        if (dialog.ShowDialog(this) == true) box.Text = dialog.FileName;
    }

    // ---------------------------------------------------------------- pictures

    private void ChooseBanner_Click(object sender, RoutedEventArgs e) => PickPicture(isCover: false);
    private void ChooseCover_Click(object sender, RoutedEventArgs e) => PickPicture(isCover: true);

    private void PickPicture(bool isCover)
    {
        var dialog = new OpenFileDialog
        {
            Title = isCover ? "Pick a cover picture" : "Pick a banner picture",
            Filter = "Pictures (*.jpg;*.jpeg;*.png;*.webp;*.bmp)|*.jpg;*.jpeg;*.png;*.webp;*.bmp|All files (*.*)|*.*",
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var folder = AppPaths.ArtDirFor(_game.Id);
            Directory.CreateDirectory(folder);
            var extension = Path.GetExtension(dialog.FileName);
            var target = Path.Combine(folder, (isCover ? "cover-chosen" : "banner-chosen") + extension);
            File.Copy(dialog.FileName, target, overwrite: true);

            if (isCover) _coverPath = target;
            else _artPath = target;

            UpdatePictureText();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "The picture could not be saved.\n\n" + ex.Message + "\n\nCheck that the data folder is writable and that the file is a supported image, then try again.",
                "Picture", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ClearBanner_Click(object sender, RoutedEventArgs e)
    {
        _artPath = "";
        UpdatePictureText();
    }

    private void ClearCover_Click(object sender, RoutedEventArgs e)
    {
        _coverPath = "";
        UpdatePictureText();
    }

    // ---------------------------------------------------------------- save folder and profiles

    private void SaveFolderBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateSaveFolderHint();

    /// <summary>Tells the user which save folder will be used, picked or found automatically.</summary>
    private void UpdateSaveFolderHint()
    {
        if (SaveFolderHint is null || SaveFolderBox is null) return;

        var picked = SaveFolderBox.Text.Trim();
        if (picked.Length > 0)
        {
            SaveFolderHint.Text = Directory.Exists(picked)
                ? "Saves are backed up from: " + picked
                : "This save folder does not exist yet.";
            return;
        }

        var auto = SaveGameService.Detect(_game);
        SaveFolderHint.Text = auto.Length > 0 ? "Found automatically: " + auto : "No save folder found automatically. Pick one with Browse... so saves can be backed up.";
    }

    private void BrowseSave_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the save folder of " + _game.Name };
        var start = SaveFolderBox.Text.Trim();
        if (!Directory.Exists(start)) start = SaveGameService.Detect(_game);
        if (Directory.Exists(start)) dialog.InitialDirectory = start;
        if (dialog.ShowDialog(this) == true) SaveFolderBox.Text = dialog.FolderName;
    }

    private void ClearSave_Click(object sender, RoutedEventArgs e) => SaveFolderBox.Text = "";

    private static LaunchProfileEntry CloneProfile(LaunchProfileEntry p) => new()
    {
        Id = string.IsNullOrWhiteSpace(p.Id) ? Guid.NewGuid().ToString("N") : p.Id,
        Name = p.Name,
        Arguments = p.Arguments,
        WorkingDirectory = p.WorkingDirectory,
        RunAsAdmin = p.RunAsAdmin,
    };

    private void AddProfile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ProfileEditWindow { Owner = this };
        if (dialog.ShowDialog() != true) return;

        _profiles.Add(dialog.Result);
        ProfilesList.Items.Refresh();
        ProfilesList.SelectedItem = dialog.Result;
        UpdateProfileButtons();
    }

    private void EditProfile_Click(object sender, RoutedEventArgs e) => EditSelectedProfile();

    private void ProfilesList_DoubleClick(object sender, MouseButtonEventArgs e) => EditSelectedProfile();

    private void EditSelectedProfile()
    {
        if (ProfilesList.SelectedItem is not LaunchProfileEntry selected) return;

        var dialog = new ProfileEditWindow(selected) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        var index = _profiles.IndexOf(selected);
        if (index >= 0) _profiles[index] = dialog.Result;
        ProfilesList.Items.Refresh();
        ProfilesList.SelectedIndex = index;
        UpdateProfileButtons();
    }

    private void RemoveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (ProfilesList.SelectedItem is not LaunchProfileEntry selected) return;
        _profiles.Remove(selected);
        ProfilesList.Items.Refresh();
        UpdateProfileButtons();
    }

    private void ProfilesList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateProfileButtons();

    private void UpdateProfileButtons()
    {
        if (ProfileEditButton is null || ProfileRemoveButton is null || ProfilesList is null) return;
        var has = ProfilesList.SelectedItem is LaunchProfileEntry;
        ProfileEditButton.IsEnabled = has;
        ProfileEditButton.ToolTip = has ? "Edit the selected profile." : "Pick a profile first, then Edit.";
        ProfileRemoveButton.IsEnabled = has;
        ProfileRemoveButton.ToolTip = has ? "Remove the selected profile. Press Save changes to keep it." : "Pick a profile first, then Remove.";
    }

    // ---------------------------------------------------------------- actions

    private void AddAction_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ActionEditWindow { Owner = this };
        if (dialog.ShowDialog() != true) return;

        _actions.Add(dialog.Result);
        ActionsList.Items.Refresh();
        ActionsList.SelectedItem = dialog.Result;
        UpdateActionButtons();
    }

    private void EditAction_Click(object sender, RoutedEventArgs e) => EditSelectedAction();

    private void ActionsList_DoubleClick(object sender, MouseButtonEventArgs e) => EditSelectedAction();

    private void EditSelectedAction()
    {
        if (ActionsList.SelectedItem is not GameActionEntry selected) return;

        var dialog = new ActionEditWindow(selected) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        var index = _actions.IndexOf(selected);
        if (index >= 0) _actions[index] = dialog.Result;
        ActionsList.Items.Refresh();
        ActionsList.SelectedIndex = index;
        UpdateActionButtons();
    }

    private void RemoveAction_Click(object sender, RoutedEventArgs e)
    {
        if (ActionsList.SelectedItem is not GameActionEntry selected) return;
        _actions.Remove(selected);
        ActionsList.Items.Refresh();
        UpdateActionButtons();
    }

    private void ActionsList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateActionButtons();

    /// <summary>Edit and Remove need a picked action, and their tooltips say so while disabled.</summary>
    private void UpdateActionButtons()
    {
        if (ActionEditButton is null || ActionRemoveButton is null || ActionsList is null) return;
        var has = ActionsList.SelectedItem is GameActionEntry;
        ActionEditButton.IsEnabled = has;
        ActionEditButton.ToolTip = has ? "Edit the selected action." : "Pick an action first, then Edit.";
        ActionRemoveButton.IsEnabled = has;
        ActionRemoveButton.ToolTip = has ? "Remove the selected action from the game. Press Save changes to keep it." : "Pick an action first, then Remove.";
    }

    // ---------------------------------------------------------------- history and size

    private void ResetPlaytime_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new HoldConfirmWindow(
            "Reset play time",
            "Reset the play time, launch count and saved sessions for this game?",
            "Hold to reset") { Owner = this };
        if (dialog.ShowDialog() != true) return;

        _resetPlaytime = true;
        UpdateHistoryText();
    }

    private async void ScanSize_Click(object sender, RoutedEventArgs e)
    {
        if (_scanningSize) return;
        var folder = FolderBox.Text.Trim();
        if (!Directory.Exists(folder))
        {
            SizeText.Text = "The folder does not exist.";
            return;
        }

        _scanningSize = true;
        SizeText.Text = "Scanning folder size...";
        try
        {
            var size = await FolderSizeService.MeasureAsync(folder);
            if (!size.HasValue || !IsLoaded) return;
            _installSizeBytes = size.Value;
            SizeText.Text = size.Value > 0 ? "Size on disk: " + DisplayText.Size(size.Value) : "The folder is empty.";
        }
        catch (OperationCanceledException)
        {
            // The window closed while the scan was running.
        }
        finally
        {
            _scanningSize = false;
        }
    }

    // ---------------------------------------------------------------- save

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "Type a game name, then press Save.", "Edit game", MessageBoxButton.OK, MessageBoxImage.Information);
            NameBox.Focus();
            return;
        }

        var folder = FolderBox.Text.Trim();
        if (folder.Length == 0)
        {
            MessageBox.Show(this, "Pick a game folder with Browse..., then press Save.", "Edit game", MessageBoxButton.OK, MessageBoxImage.Information);
            FolderBox.Focus();
            return;
        }

        if (!Directory.Exists(folder))
        {
            var answer = MessageBox.Show(this, "This folder does not exist:\n\n" + folder + "\n\nPick an existing folder, or choose Yes if the folder is on a drive that is not connected now. Save anyway?",
                "Edit game", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
        }

        if (!TryScore(UserScoreBox, out var userScore, out var scoreError) ||
            !TryScore(CriticScoreBox, out var criticScore, out scoreError) ||
            !TryScore(CommunityScoreBox, out var communityScore, out scoreError))
        {
            MessageBox.Show(this, "Scores must be a number from 0 to 100, or empty.\n\n" + scoreError + "\n\nEnter a whole number from 0 to 100, or leave the box empty.",
                "Edit game", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DateTime? goalDate = null;
        var goalText = GoalDateBox.Text.Trim();
        if (goalText.Length > 0)
        {
            if (!DateTime.TryParse(goalText, out var parsedGoal))
            {
                MessageBox.Show(this, "The goal date is not a date.\n\nType a date like 2027-01-31, or leave the box empty.",
                    "Edit game", MessageBoxButton.OK, MessageBoxImage.Information);
                GoalDateBox.Focus();
                return;
            }
            goalDate = parsedGoal.Date;
        }

        var weeklyText = WeeklyGoalBox.Text.Trim();
        var weeklyMinutes = 0;
        if (weeklyText.Length > 0 && (!int.TryParse(weeklyText, out weeklyMinutes) || weeklyMinutes < 0 || weeklyMinutes > 10080))
        {
            MessageBox.Show(this, "The weekly goal must be a number of minutes from 0 to 10080, or empty.\n\nExample: 180 for 3 hours a week.",
                "Edit game", MessageBoxButton.OK, MessageBoxImage.Information);
            WeeklyGoalBox.Focus();
            return;
        }

        var links = new List<LinkEntry>();
        foreach (var raw in LinksBox.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;

            var parts = line.Split('|', 2);
            var linkName = parts.Length == 2 ? parts[0].Trim() : "Link";
            var url = parts.Length == 2 ? parts[1].Trim() : line;

            if (url.Length == 0) continue;
            if (!url.Contains("://", StringComparison.Ordinal) &&
                !url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                url = "https://" + url;

            links.Add(new LinkEntry { Name = linkName.Length == 0 ? "Link" : linkName, Url = url });
        }

        _game.Name = name;
        _game.SortingName = SortBox.Text.Trim();
        _game.Folder = folder;
        _game.Exe = ExeBox.Text.Trim();
        _game.LaunchUri = UriBox.Text.Trim();
        _game.ImagePath = ImageBox.Text.Trim();
        _game.Arguments = ArgsBox.Text.Trim();
        _game.WorkingDirectory = WorkBox.Text.Trim();
        _game.InstallerPath = InstallerBox.Text.Trim();
        _game.UninstallerPath = UninstallerBox.Text.Trim();

        var emulatorIndex = EmulatorBox.SelectedIndex;
        _game.EmulatorId = emulatorIndex > 0 && emulatorIndex - 1 < _emulatorChoices.Count
            ? _emulatorChoices[emulatorIndex]?.Id ?? ""
            : "";

        _game.RunAsAdmin = AdminBox.IsChecked == true;
        _game.HidePlay = HidePlayBox.IsChecked == true;
        _game.Favorite = FavoriteBox.IsChecked == true;
        _game.Hidden = HiddenBox.IsChecked == true;
        _game.SaveFolder = SaveFolderBox.Text.Trim();
        _game.GoalFinishBy = goalDate;
        _game.WeeklyGoalMinutes = weeklyMinutes;
        _game.LaunchProfiles = _profiles.Select(CloneProfile).ToList();
        if (!_game.LaunchProfiles.Any(p => p.Id.Equals(_game.ActiveProfileId, StringComparison.OrdinalIgnoreCase)))
            _game.ActiveProfileId = "";

        _game.ArtPath = _artPath;
        _game.CoverPath = _coverPath;
        _game.InstallSizeBytes = _installSizeBytes;

        _game.Description = DescriptionBox.Text.Trim();
        _game.Notes = NotesBox.Text.Trim();
        _game.Genres = DisplayText.SplitList(GenresBox.Text);
        _game.Developers = DisplayText.SplitList(DevelopersBox.Text);
        _game.Publishers = DisplayText.SplitList(PublishersBox.Text);
        _game.Platforms = DisplayText.SplitList(PlatformsBox.Text);
        _game.Series = DisplayText.SplitList(SeriesBox.Text);
        _game.Tags = DisplayText.SplitList(TagsBox.Text);
        _game.Categories = DisplayText.SplitList(CategoriesBox.Text);
        _game.Features = DisplayText.SplitList(FeaturesBox.Text);
        _game.Collections = DisplayText.SplitList(CollectionsBox.Text);
        _game.Regions = DisplayText.SplitList(RegionsBox.Text);
        _game.AgeRatings = DisplayText.SplitList(AgeBox.Text);
        _game.ReleaseDate = ReleaseBox.Text.Trim();
        _game.Version = VersionBox.Text.Trim();
        _game.Source = SourceBox.Text.Trim();
        _game.CompletionStatus = CompletionBox.SelectedItem as string ?? "Not Played";
        _game.UserScore = userScore;
        _game.CriticScore = criticScore;
        _game.CommunityScore = communityScore;
        _game.PreScript = PreScriptBox.Text.Trim();
        _game.PostScript = PostScriptBox.Text.Trim();
        _game.Links = links;
        _game.Actions = _actions.Select(CloneAction).ToList();

        if (_resetPlaytime)
        {
            _game.PlaytimeSeconds = 0;
            _game.PlayCount = 0;
            _game.LastPlayed = null;
            _game.Sessions.Clear();
        }

        _game.Modified = DateTime.Now;
        _game.NotifyLibraryChanged();
        Saved = true;
        DialogResult = true;
    }

    private static bool TryScore(TextBox box, out int? score, out string error)
    {
        score = null;
        error = "";
        var text = box.Text.Trim();
        if (text.Length == 0) return true;

        if (!int.TryParse(text, out var value) || value < 0 || value > 100)
        {
            error = box.Text + " is not a number from 0 to 100.";
            return false;
        }

        score = value;
        return true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
