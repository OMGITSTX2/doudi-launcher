using System.IO;
using System.Windows;
using System.Windows.Controls;
using DoudiLauncher.Models;
using DoudiLauncher.Services;
using Microsoft.Win32;

namespace DoudiLauncher;

public partial class AddGameWindow : Window
{
    private readonly List<GameEntry> _existing;
    private string _artPath = "";
    private string _autoName = "";

    /// <summary>The games the dialog made.</summary>
    public List<GameEntry> Added { get; } = new();

    public AddGameWindow(IEnumerable<GameEntry> existing)
    {
        InitializeComponent();
        _existing = existing.ToList();
        UpdateAddState();
        Loaded += (_, _) => FolderBox.Focus();
    }

    private void FolderBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        AutoFillName();
        UpdateAddState();
    }

    /// <summary>Fills the name from the folder path while the name is empty or still the auto-filled one.</summary>
    private void AutoFillName()
    {
        if (FolderBox is null || NameBox is null) return;
        var folder = FolderBox.Text.Trim().TrimEnd('\\', '/');
        if (folder.Length == 0) return;
        var name = Path.GetFileName(folder);
        if (name.Length == 0) return;
        if (NameBox.Text.Trim().Length > 0 && NameBox.Text != _autoName) return;
        _autoName = name;
        NameBox.Text = name;
    }

    private void UpdateAddState()
    {
        if (AddButton is null || AddHintText is null || FolderBox is null) return;
        var hasFolder = FolderBox.Text.Trim().Length > 0;
        AddButton.IsEnabled = hasFolder;
        AddButton.ToolTip = hasFolder ? "Add this game folder to the library." : "Pick a game folder first.";
        AddHintText.Visibility = hasFolder ? Visibility.Collapsed : Visibility.Visible;

        if (ArtClearButton is not null)
        {
            ArtClearButton.IsEnabled = _artPath.Length > 0;
            ArtClearButton.ToolTip = ArtClearButton.IsEnabled
                ? "Remove the chosen picture. The game gets a plain colour."
                : "Pick a picture first, then Clear.";
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }

    private void Status(string text) => StatusText.Text = text;

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the game folder" };
        if (dialog.ShowDialog(this) != true) return;

        UseFolder(dialog.FolderName);
    }

    private void UseFolder(string folder)
    {
        folder = DisplayText.NormalizeFolder(folder);
        FolderBox.Text = folder;

        var name = Path.GetFileName(folder);
        if (NameBox.Text.Trim().Length == 0 || NameBox.Text == _autoName)
        {
            _autoName = name;
            NameBox.Text = name;
        }

        Status("Folder picked. You pick the game exe the first time you press Play. The ports already in this folder show after you add the game.");
    }

    private void ChooseArt_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick a picture for this game",
            Filter = "Pictures (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp|All files (*.*)|*.*",
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var id = MakeId(NameBox.Text.Trim().Length > 0 ? NameBox.Text : Path.GetFileName(FolderBox.Text));
            Directory.CreateDirectory(AppPaths.ArtDir);

            var extension = Path.GetExtension(dialog.FileName);
            var target = Path.Combine(AppPaths.ArtDir,
                id + "-chosen-" + Guid.NewGuid().ToString("N")[..6] + extension);

            File.Copy(dialog.FileName, target, overwrite: true);
            _artPath = target;
            UpdateAddState();

            Status("Picture saved in the launcher data folder: " + Path.GetFileName(target));
        }
        catch (Exception ex)
        {
            Status("The picture could not be saved. " + ex.Message + " Check that the data folder is writable and that the file is a supported image, then try again.");
        }
    }

    private void ClearArt_Click(object sender, RoutedEventArgs e)
    {
        _artPath = "";
        UpdateAddState();
        Status("Picture cleared. The game gets a plain colour.");
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var folder = DisplayText.NormalizeFolder(FolderBox.Text);
        FolderBox.Text = folder;

        if (!Directory.Exists(folder))
        {
            Status("Choose a game folder first (for example C:\\Games\\MyGame), then press Add game.");
            return;
        }

        var name = NameBox.Text.Trim();
        if (name.Length == 0) name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar));
        if (name.Length == 0) name = "Game";

        if (_existing.Any(g => string.Equals(DisplayText.NormalizeFolder(g.Folder), folder, StringComparison.OrdinalIgnoreCase)))
        {
            Status("This folder is already in the library. Pick a different folder, or close this window and select the game in the sidebar.");
            return;
        }

        Added.Add(new GameEntry
        {
            Id = UniqueId(name),
            Name = name,
            Folder = folder,
            ArtPath = _artPath,
            Added = DateTime.Now,
            CompletionStatus = "Not Played",
            // The exe stays empty: the user picks it on the first Play.
            // The ports that are already in this folder show as cards after the disk scan.
            Ports = PortScanner.SeedFromRoot(folder),
        });

        DialogResult = true;
    }

    private void AddFolderOfGames_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pick the folder that holds the games" };
        if (dialog.ShowDialog(this) != true) return;

        System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        List<(string Folder, string Name)> found;
        try
        {
            found = GameScanner.ScanFolder(dialog.FolderName);
        }
        finally
        {
            System.Windows.Input.Mouse.OverrideCursor = null;
        }

        if (found.Count == 0)
        {
            Status("No game folder was found there. Pick a folder that holds game folders (each with an exe), or close this window and use + Add game for one game.");
            return;
        }

        var skipped = 0;

        foreach (var (foundFolder, name) in found)
        {
            var folder = DisplayText.NormalizeFolder(foundFolder);

            if (_existing.Any(g => string.Equals(DisplayText.NormalizeFolder(g.Folder), folder, StringComparison.OrdinalIgnoreCase)) ||
                Added.Any(g => string.Equals(g.Folder, folder, StringComparison.OrdinalIgnoreCase)))
            {
                skipped++;
                continue;
            }

            Added.Add(new GameEntry
            {
                Id = UniqueId(name),
                Name = name,
                Folder = folder,
                Added = DateTime.Now,
                CompletionStatus = "Not Played",
                Ports = PortScanner.SeedFromRoot(folder),
            });
        }

        if (Added.Count == 0)
        {
            Status("Every game in that folder is already in the library. Pick another folder.");
            return;
        }

        Status("Added " + Added.Count + " game(s)." + (skipped > 0 ? " " + skipped + " were already in the list." : ""));
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private string UniqueId(string name)
    {
        var baseId = MakeId(name);
        var id = baseId;
        var number = 2;

        while (_existing.Any(g => g.Id == id) || Added.Any(g => g.Id == id))
        {
            id = baseId + "-" + number;
            number++;
        }

        return id;
    }

    private static string MakeId(string name)
    {
        var id = PortScanner.MakeId(name);
        return id.Length == 0 ? "game" : id;
    }
}
